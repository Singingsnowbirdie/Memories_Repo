using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Experimental.Rendering;

namespace Memories.Gameplay
{
    [DisallowMultipleRendererFeature]
    public sealed class MemoriesGI : ScriptableRendererFeature
    {
        internal static bool RuntimeEnabled { get; set; }
        [SerializeField] private Material settings;
        private BouncePass pass;

        public override void Create()
        {
            pass = new BouncePass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
            pass.ConfigureInput(ScriptableRenderPassInput.Color | ScriptableRenderPassInput.Depth |
                                ScriptableRenderPassInput.Normal);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            CameraData camera = renderingData.cameraData;
            if ((Application.isPlaying && !RuntimeEnabled) ||
                !settings || settings.GetFloat("_GIEnabled") < 0.5f ||
                camera.renderType != CameraRenderType.Base || camera.camera.orthographic ||
                (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView)) return;

            pass.Settings = settings;
            renderer.EnqueuePass(pass);
        }

        private sealed class BouncePass : ScriptableRenderPass
        {
            public Material Settings;

            private sealed class DrawData
            {
                public TextureHandle Source;
                public Material Material;
                public int Index;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                if (!resources.cameraOpaqueTexture.IsValid() || !resources.cameraDepthTexture.IsValid() ||
                    !resources.cameraNormalsTexture.IsValid()) return;

                TextureDesc desc = graph.GetTextureDesc(resources.activeColorTexture);
                desc.name = "Memories GI - indirect RGB / eye depth";
                desc.width = (desc.width + 1) / 2;
                desc.height = (desc.height + 1) / 2;
                desc.format = GraphicsFormat.R16G16B16A16_SFloat;
                desc.msaaSamples = MSAASamples.None;
                desc.bindTextureMS = false;
                desc.clearBuffer = false;
                TextureHandle indirect = graph.CreateTexture(desc);
                Draw(graph, resources, "Memories GI - trace", resources.cameraOpaqueTexture, indirect, 0);
                if (Settings.GetFloat("_Smoothing") > 0)
                {
                    desc.name = "Memories GI - filtered";
                    TextureHandle filtered = graph.CreateTexture(desc);
                    Draw(graph, resources, "Memories GI - denoise", indirect, filtered, 2);
                    indirect = filtered;
                }
                Draw(graph, resources, "Memories GI - bilateral resolve", indirect, resources.activeColorTexture, 1);
            }

            private void Draw(RenderGraph graph, UniversalResourceData resources, string label,
                TextureHandle source, TextureHandle target, int index)
            {
                using IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass(label, out DrawData data);
                data.Source = source;
                data.Material = Settings;
                data.Index = index;
                builder.UseTexture(source);
                builder.UseTexture(resources.cameraDepthTexture);
                builder.UseTexture(resources.cameraNormalsTexture);
                // The resolve blends over the camera attachment without sampling it.
                builder.SetRenderAttachment(target, 0, index == 1 ? AccessFlags.ReadWrite : AccessFlags.WriteAll);
                builder.SetRenderFunc(static (DrawData draw, RasterGraphContext context) =>
                    Blitter.BlitTexture(context.cmd, draw.Source, new Vector4(1, 1, 0, 0), draw.Material, draw.Index));
            }
        }
    }
}
