using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Memories.Gameplay.Reactions
{
    // Source intensities stay constant. Non-emissive material slots are never written.
    public sealed class LightingTransition
    {
        private readonly List<(Light light, float intensity)> lights = new();
        private readonly List<(Renderer renderer, int slot, Color emission, Color color)> glow = new();
        private readonly MonoBehaviour owner;
        private MaterialPropertyBlock block;
        private Coroutine routine;
        private readonly bool affectBaseColor;
        public float Brightness { get; private set; } = 1;
        public bool IsRunning => routine != null;

        public LightingTransition(MonoBehaviour owner, Light[] sources, Renderer[] renderers, float[] intensities = null,
            bool affectBaseColor = true, Material glowMaterial = null, bool overrideEmission = false, Color emission = default)
        {
            this.owner = owner;
            this.affectBaseColor = affectBaseColor;
            HashSet<Light> seen = new HashSet<Light>();
            for (int i = 0; sources != null && i < sources.Length; i++)
            {
                Light light = sources[i];
                if (!light || !seen.Add(light)) continue;
                // Explicit baselines describe lights authored off for an initial dark stage.
                float intensity = intensities != null && i < intensities.Length ? intensities[i] : light.intensity;
                if (intensity <= 0 || (intensities == null && !light.enabled)) continue;
                lights.Add((light, intensity));
            }
            HashSet<Renderer> seenRenderers = new HashSet<Renderer>();
            foreach (Renderer renderer in renderers ?? Array.Empty<Renderer>())
            {
                if (!renderer || !seenRenderers.Add(renderer)) continue;
                Material[] materials = renderer.sharedMaterials;
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    Material material = materials[slot];
                    if (!material || (glowMaterial != null && material != glowMaterial) ||
                        !material.HasProperty("_EmissionColor") ||
                        (!overrideEmission && !material.IsKeywordEnabled("_EMISSION")) ||
                        (affectBaseColor && !material.HasProperty("_BaseColor"))) continue;
                    Color sourceEmission = overrideEmission ? emission : material.GetColor("_EmissionColor");
                    if (sourceEmission.maxColorComponent <= 0) continue;
                    glow.Add((renderer, slot, sourceEmission,
                        material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white));
                }
            }
        }

        public void SetImmediate(float brightness)
        {
            Cancel();
            Apply(brightness);
        }

        public void Change(float brightness, float duration)
        {
            Cancel();
            if (duration <= 0 || Mathf.Approximately(Brightness, brightness)) { Apply(brightness); return; }
            routine = owner.StartCoroutine(Fade(brightness, duration));
        }

        public void Cancel()
        {
            if (routine != null && owner) owner.StopCoroutine(routine);
            routine = null;
        }

        private IEnumerator Fade(float target, float duration)
        {
            float start = Brightness;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.deltaTime)
            {
                Apply(Mathf.Lerp(start, target, Mathf.SmoothStep(0, 1, elapsed / duration)));
                yield return null;
            }
            Apply(target);
            routine = null;
        }

        private void Apply(float brightness)
        {
            Brightness = Mathf.Max(0, brightness);
            foreach ((Light light, float intensity) entry in lights)
                if (entry.light)
                {
                    entry.light.intensity = entry.intensity * Brightness;
                    entry.light.enabled = Brightness > 0;
                }
            block ??= new MaterialPropertyBlock();
            foreach ((Renderer renderer, int slot, Color emission, Color color) entry in glow)
            {
                if (!entry.renderer) continue;
                block.Clear();
                entry.renderer.GetPropertyBlock(block, entry.slot);
                block.SetColor("_EmissionColor", entry.emission * Brightness);
                if (affectBaseColor) block.SetColor("_BaseColor", Color.Lerp(entry.color * .12f, entry.color, Brightness));
                entry.renderer.SetPropertyBlock(block, entry.slot);
            }
        }
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("Memories/Reactions/Lighting Group")]
    public sealed class LightingGroup : MonoBehaviour, IObjectStateParticipant
    {
        [SerializeField] private Light[] lights = Array.Empty<Light>();
        [SerializeField] private Renderer[] glowingRenderers = Array.Empty<Renderer>();
        [SerializeField] private float[] sourceIntensities = Array.Empty<float>();
        [SerializeField, Min(0)] private float initialBrightness = 1;
        [SerializeField] private bool affectBaseColor = true;
        [SerializeField] private Material glowMaterial;
        [SerializeField] private bool overrideEmission;
        [SerializeField, ColorUsage(true, true)] private Color emission = Color.white;
        private LightingTransition transition;
        private float targetBrightness = 1;
        public string StateKey => "lighting-group";
        public bool IsTransitioning => transition != null && transition.IsRunning;
        private LightingTransition Transition => transition ??= new LightingTransition(this, lights, glowingRenderers,
            sourceIntensities.Length == lights.Length && sourceIntensities.Length > 0 ? sourceIntensities : null,
            affectBaseColor, glowMaterial, overrideEmission, emission);
        private void Awake()
        {
            if (transition == null) RestoreBrightness(initialBrightness);
        }
        // Only initialization/save restoration uses this path. Live transitions are graph actions.
        public void RestoreBrightness(float brightness)
        {
            targetBrightness = brightness;
            Transition.SetImmediate(brightness);
        }
        public void Change(float brightness, float duration)
        {
            targetBrightness = brightness;
            Transition.Change(brightness, duration);
            GetComponent<ObjectStateTracker>()?.Capture();
        }
        public string CaptureState() => targetBrightness.ToString(CultureInfo.InvariantCulture);
        public void RestoreState(string value)
        {
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float brightness) ||
                float.IsNaN(brightness) || float.IsInfinity(brightness) || brightness < 0) return;
            RestoreBrightness(brightness);
        }
        private void OnDisable() => transition?.SetImmediate(targetBrightness);
    }
}
