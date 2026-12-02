using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using Memories.Gameplay.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

namespace Memories.Gameplay.Reactions
{
    // Используем только временные материалы во время игры: исходные ресурсы и состояние рендереров восстанавливаются.
    [DisallowMultipleComponent]
    public sealed class ObjectReveal : MonoBehaviour
    {
        readonly List<(Renderer renderer, Material[] materials, ShadowCastingMode shadows)> renderers = new();
        readonly List<Material> temporary = new();
        readonly List<(Collider collider, bool enabled)> colliders = new();
        readonly List<(ReactionInteractable item, bool enabled)> interactions = new();
        bool restored;

        public static void Play(GameObject target, Shader shader, float duration, float delay)
        {
            if (target.TryGetComponent<ObjectReveal>(out _)) { target.SetActive(true); return; }
            ObjectReveal effect = target.AddComponent<ObjectReveal>();
            effect.Prepare(shader);
            target.SetActive(true);
            // OnEnable может настроить интерактивный объект, поэтому блокируем ввод и после активации.
            foreach ((ReactionInteractable item, bool enabled) state in effect.interactions) if (state.item != null) state.item.enabled = false;
            effect.StartCoroutine(effect.Animate(Mathf.Max(.01f, duration), Mathf.Max(0, delay)));
        }

        public static async UniTask DissolveAsync(GameObject target, Shader dissolveShader, float duration, float delay, CancellationToken cancellationToken)
        {
            List<(Renderer renderer, Material[] materials)> originals = new List<(Renderer renderer, Material[] materials)>();
            List<Material> temporary = new List<Material>();
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (delay > 0) await UniTask.Delay(System.TimeSpan.FromSeconds(delay), cancellationToken: cancellationToken);
                foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] source = renderer.sharedMaterials;
                    originals.Add((renderer, source));
                    Material[] replacements = new Material[source.Length];
                    for (int i = 0; i < source.Length; i++)
                    {
                        if (!source[i]) continue;
                        Material material = new Material(dissolveShader) { hideFlags = HideFlags.HideAndDontSave };
                        material.CopyPropertiesFromMaterial(source[i]);
                        material.SetFloat("_Reveal", 1);
                        replacements[i] = material;
                        temporary.Add(material);
                    }
                    renderer.sharedMaterials = replacements;
                }
                for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
                {
                    foreach (Material material in temporary)
                        material.SetFloat("_Reveal", 1 - Mathf.SmoothStep(0, 1, elapsed / duration));
                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                }
                target.SetActive(false);
            }
            finally
            {
                foreach ((Renderer renderer, Material[] materials) entry in originals) if (entry.renderer) entry.renderer.sharedMaterials = entry.materials;
                foreach (Material material in temporary) if (material) Destroy(material);
            }
        }

        void Prepare(Shader shader)
        {
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                Material[] originals = renderer.sharedMaterials;
                renderers.Add((renderer, originals, renderer.shadowCastingMode));
                Material[] replacements = originals.Select(original =>
                {
                    if (original == null) return null;
                    // Copy resolved properties into an independent material, without inheriting variant parentage.
                    Material material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                    material.CopyPropertiesFromMaterial(original);
                    material.SetFloat("_Reveal", 0);
                    temporary.Add(material);
                    return material;
                }).ToArray();
                renderer.sharedMaterials = replacements;
                // Не допускаем сплошной тени до появления самого объекта.
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) { colliders.Add((c, c.enabled)); c.enabled = false; }
            foreach (ReactionInteractable item in GetComponentsInChildren<ReactionInteractable>(true))
            { interactions.Add((item, item.enabled)); item.enabled = false; }
        }

        IEnumerator Animate(float duration, float delay)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            float elapsed = 0;
            while (elapsed < duration)
            {
                float value = Mathf.SmoothStep(0, 1, elapsed / duration);
                foreach (Material material in temporary) material.SetFloat("_Reveal", value);
                yield return null;
                elapsed += Time.deltaTime;
            }
            Finish();
        }

        void Finish()
        {
            StopAllCoroutines();
            Restore();
            Destroy(this);
        }

        void Restore()
        {
            if (restored) return;
            restored = true;
            foreach ((Renderer renderer, Material[] materials, ShadowCastingMode shadows) state in renderers) if (state.renderer != null)
            { state.renderer.sharedMaterials = state.materials; state.renderer.shadowCastingMode = state.shadows; }
            foreach ((Collider collider, bool enabled) state in colliders) if (state.collider != null) state.collider.enabled = state.enabled;
            foreach ((ReactionInteractable item, bool enabled) state in interactions) if (state.item != null) state.item.enabled = state.enabled;
            foreach (Material material in temporary) if (material != null)
            {
                if (Application.isPlaying) Destroy(material);
                else DestroyImmediate(material);
            }
        }

        void OnDisable() { StopAllCoroutines(); Restore(); if (Application.isPlaying) Destroy(this); }
        void OnDestroy() => Restore();
    }
}
