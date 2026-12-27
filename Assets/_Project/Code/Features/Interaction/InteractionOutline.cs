using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Memories.Gameplay.Interaction
{
    [RequireComponent(typeof(Camera))]
    internal sealed class InteractionOutline : MonoBehaviour
    {
        private const float FadeSeconds = .15f;
        private Camera playerCamera;
        private OutlinePass pass;

        private void Awake()
        {
            playerCamera = GetComponent<Camera>();
            Shader shader = Resources.Load<Shader>("InteractionOutline");
            if (shader != null && shader.isSupported)
                pass = new OutlinePass(shader);
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += Render;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= Render;
        private void OnDestroy() => pass?.Release();

        internal void Show(ReactionInteractable target)
        {
            pass?.Fade(target, Time.unscaledDeltaTime / FadeSeconds);
        }

        private void Render(ScriptableRenderContext context, Camera camera)
        {
            if (camera == playerCamera && pass != null && pass.Visible)
                camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        private sealed class Silhouette
        {
            public readonly Material Material;
            private readonly List<Renderer> parts = new List<Renderer>();
            public ReactionInteractable Target { get; private set; }
            public float Alpha { get; private set; }

            public Silhouette(Shader shader) => Material = CoreUtils.CreateEngineMaterial(shader);

            public void Select(ReactionInteractable target)
            {
                Target = target;
                Alpha = 0;
                Transform root = target.OutlineRoot != null ? target.OutlineRoot : target.transform;
                root.GetComponentsInChildren(true, parts);
                for (int i = parts.Count - 1; i >= 0; i--)
                {
                    Renderer part = parts[i];
                    ReactionInteractable owner = part.GetComponentInParent<ReactionInteractable>(true);
                    if (!(part is MeshRenderer || part is SkinnedMeshRenderer) ||
                        (owner != null && owner != target))
                        parts.RemoveAt(i);
                }
            }

            public void Fade(bool selected, float step)
            {
                Alpha = Mathf.MoveTowards(Alpha, selected ? 1f : 0f, step);
                Material.SetFloat("_Opacity", Alpha);
                if (Alpha > 0) return;
                Target = null;
                parts.Clear();
            }

            public void Draw(RasterCommandBuffer cmd)
            {
                foreach (Renderer part in parts)
                {
                    if (!part || !part.enabled || !part.gameObject.activeInHierarchy || part.forceRenderingOff ||
                        part.shadowCastingMode == ShadowCastingMode.ShadowsOnly) continue;
                    Mesh mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh :
                        part.GetComponent<MeshFilter>()?.sharedMesh;
                    if (!mesh) continue;
                    for (int i = 0; i < mesh.subMeshCount; i++)
                        cmd.DrawRenderer(part, Material, i, 0);
                }
            }
        }

        private sealed class OutlinePass : ScriptableRenderPass
        {
            private Silhouette current;
            private Silhouette previous;
            public bool Visible => current.Alpha > 0 || previous.Alpha > 0;

            public OutlinePass(Shader shader)
            {
                current = new Silhouette(shader);
                previous = new Silhouette(shader);
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }

            public void Fade(ReactionInteractable target, float step)
            {
                if (target != null && current.Target != target)
                {
                    (current, previous) = (previous, current);
                    if (current.Target != target) current.Select(target);
                }
                current.Fade(target != null, step);
                previous.Fade(false, step);
            }

            public void Release()
            {
                CoreUtils.Destroy(current.Material);
                CoreUtils.Destroy(previous.Material);
            }

            private sealed class DrawData
            {
                public Silhouette Current;
                public Silhouette Previous;
                public TextureHandle Mask;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                TextureDesc desc = graph.GetTextureDesc(resources.activeColorTexture);
                desc.name = "Interaction silhouette";
                desc.format = GraphicsFormat.R8_UNorm;
                desc.clearBuffer = true;
                desc.clearColor = Color.clear;
                desc.bindTextureMS = false;
                TextureHandle mask = graph.CreateTexture(desc);
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Interaction mask", out DrawData data))
                {
                    data.Current = current;
                    data.Previous = previous;
                    builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    builder.SetRenderFunc(static (DrawData draw, RasterGraphContext ctx) =>
                    {
                        draw.Previous.Draw(ctx.cmd);
                        draw.Current.Draw(ctx.cmd);
                    });
                }
                using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Interaction outline", out DrawData data))
                {
                    data.Current = current;
                    data.Mask = mask;
                    builder.UseTexture(mask);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static (DrawData draw, RasterGraphContext ctx) =>
                        Blitter.BlitTexture(ctx.cmd, draw.Mask, new Vector4(1, 1, 0, 0), draw.Current.Material, 1));
                }
            }
        }
    }
}
