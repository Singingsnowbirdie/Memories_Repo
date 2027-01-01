using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Memories.Gameplay.UI
{
    public enum ContactShadowQuality { High, Medium, Off }

    public enum RealtimeShadowQuality { Off, Low, Medium, High }

    public enum GraphicsPreset { Custom, Low, Medium, High }
    public enum FogQuality { Off, Low, Medium, High }
    public enum WaterQuality { Low, Medium, High }

    public sealed class DisplaySettings : System.IDisposable
    {
        private const string GeometryKey = "Memories.Options.SimpleGeometry";
        public bool SimpleGeometry { get; private set; }

        internal static bool SavedSimpleGeometry => ReadGeometry((GraphicsPreset)PlayerPrefs.GetInt(PresetKey, 0));

        private static bool ReadGeometry(GraphicsPreset preset)
        {
            if (preset == GraphicsPreset.Low) return true;
            if (preset == GraphicsPreset.Medium || preset == GraphicsPreset.High) return false;
            bool mobile = QualitySettings.names[QualitySettings.GetQualityLevel()] == "Mobile";
            return PlayerPrefs.GetInt(GeometryKey, mobile ? 1 : 0) == 1;
        }

        public void SetSimpleGeometry(bool simple)
        {
            if (SimpleGeometry == simple) return;
            SimpleGeometry = simple;
            Preset = GraphicsPreset.Custom;
            ApplyGeometry();
        }

        private void ApplyGeometry()
        {
            foreach (GeometryVariantView geometry in Object.FindObjectsByType<GeometryVariantView>(FindObjectsSortMode.None))
                geometry.Apply(SimpleGeometry);
        }

        private const string PreferenceKey = "Memories.Options.FullScreen";
        private const string WidthKey = "Memories.Options.ResolutionWidth";
        private const string HeightKey = "Memories.Options.ResolutionHeight";
        private readonly List<Vector2Int> resolutions = new List<Vector2Int>();
        public Vector2Int SelectedResolution { get; private set; }
        public IReadOnlyList<Vector2Int> Resolutions => resolutions;
        public bool CanChangeResolution => resolutions.Count > 1 ||
            (resolutions.Count == 1 && resolutions[0] != SelectedResolution);
        private const string ShadowsKey = "Memories.Options.ContactShadows";
        private const string RealtimeShadowsKey = "Memories.Options.RealtimeShadows";
        private const string ShadowDistanceKey = "Memories.Options.ShadowDistance";
        private const string RenderScaleKey = "Memories.Options.RenderScalePercent";
        private const string FrameLimitKey = "Memories.Options.FrameLimit";
        private const string VSyncKey = "Memories.Options.VSync";
        private const string AntiAliasingKey = "Memories.Options.AntiAliasing";
        public AntialiasingMode AntiAliasing { get; private set; } = AntialiasingMode.None;
        private readonly int originalVSync = QualitySettings.vSyncCount;
        private readonly int originalFrameRate = Application.targetFrameRate;
        public int FrameLimit { get; private set; } = -1;
        public bool VSync { get; private set; }
        public const int RenderScaleStep = 5;
        public int RenderScalePercent { get; private set; } = 100;
        internal GrassDensitySettings GrassDensity { get; }
        private const string PresetKey = "Memories.Options.GraphicsPreset";
        private const string FogKey = "Memories.Options.FogQuality";
        private static readonly int MistReduction = Shader.PropertyToID("_MemoriesMistReduction");
        public FogQuality Fog { get; private set; }
        private const string WaterKey = "Memories.Options.WaterQuality";
        private static readonly GlobalKeyword LowWater = GlobalKeyword.Create("MEMORIES_WATER_LOW");
        private static readonly GlobalKeyword MediumWater = GlobalKeyword.Create("MEMORIES_WATER_MEDIUM");
        public WaterQuality Water { get; private set; }
        private const string GlobalIlluminationKey = "Memories.Options.GlobalIllumination";
        public bool GlobalIllumination
        {
            get => MemoriesGI.RuntimeEnabled;
            private set => MemoriesGI.RuntimeEnabled = value;
        }
        public GraphicsPreset Preset { get; private set; }
        public int ShadowDistance { get; private set; } = 50;
        private RenderPipelineAsset originalOverride;
        private UniversalRenderPipelineAsset sourcePipeline;
        private UniversalRenderPipelineAsset runtimePipeline;
        public RealtimeShadowQuality RealtimeShadows { get; private set; } = RealtimeShadowQuality.High;
        public ContactShadowQuality ContactShadows { get; private set; } = ContactShadowQuality.Medium;

        public bool FullScreen => Screen.fullScreen;

        public DisplaySettings()
        {
            RefreshResolutions();
            bool hasMode = PlayerPrefs.HasKey(PreferenceKey);
            Vector2Int savedSize = SavedResolution();
            if (hasMode || resolutions.Contains(savedSize))
                Apply(hasMode ? PlayerPrefs.GetInt(PreferenceKey) != 0 : FullScreen, savedSize);
            int preset = PlayerPrefs.GetInt(PresetKey, 0);
            Preset = preset >= 0 && preset <= (int)GraphicsPreset.High ? (GraphicsPreset)preset : GraphicsPreset.Custom;
            GrassDensity = new GrassDensitySettings(LoadQuality(Preset));
            int limit = PlayerPrefs.GetInt(FrameLimitKey, -1);
            if (limit == 30 || limit == 60 || limit == 90 || limit == 120)
                FrameLimit = limit;
            VSync = PlayerPrefs.GetInt(VSyncKey, 0) == 1;
            ApplyFrameTiming();
        }

        // Fixed presets leave the individual preferences intact for the return to Custom.
        private int LoadQuality(GraphicsPreset preset)
        {
            ApplyFog(preset switch
            {
                GraphicsPreset.Low => FogQuality.Low,
                GraphicsPreset.Medium => FogQuality.Medium,
                GraphicsPreset.High => FogQuality.High,
                _ => (FogQuality)Mathf.Clamp(PlayerPrefs.GetInt(FogKey, (int)FogQuality.High), 0, 3)
            });
            ApplyWater(preset switch
            {
                GraphicsPreset.Low => WaterQuality.Low,
                GraphicsPreset.Medium => WaterQuality.Medium,
                GraphicsPreset.High => WaterQuality.High,
                _ => (WaterQuality)Mathf.Clamp(PlayerPrefs.GetInt(WaterKey, (int)WaterQuality.High), 0, (int)WaterQuality.High)
            });
            GlobalIllumination = preset == GraphicsPreset.High ||
                (preset == GraphicsPreset.Custom && PlayerPrefs.GetInt(GlobalIlluminationKey, 0) == 1);
            SimpleGeometry = ReadGeometry(preset);
            if (preset != GraphicsPreset.Custom)
            {
                int grass;
                (RealtimeShadows, ShadowDistance, ContactShadows, grass, RenderScalePercent, AntiAliasing) = preset switch
                {
                    GraphicsPreset.Low => (RealtimeShadowQuality.Low, 15, ContactShadowQuality.Off, 25, 75, AntialiasingMode.None),
                    GraphicsPreset.Medium => (RealtimeShadowQuality.Medium, 30, ContactShadowQuality.Medium, 50, 90, AntialiasingMode.FastApproximateAntialiasing),
                    _ => (RealtimeShadowQuality.High, 50, ContactShadowQuality.High, 100, 100, AntialiasingMode.SubpixelMorphologicalAntiAliasing)
                };
                return grass;
            }

            int saved = PlayerPrefs.GetInt(ShadowsKey, (int)ContactShadowQuality.Medium);
            ContactShadows = ContactShadowQuality.Medium;
            if (saved >= 0 && saved <= (int)ContactShadowQuality.Off)
                ContactShadows = (ContactShadowQuality)saved;
            int shadows = PlayerPrefs.GetInt(RealtimeShadowsKey, (int)RealtimeShadowQuality.High);
            RealtimeShadows = RealtimeShadowQuality.High;
            if (shadows >= 0 && shadows <= (int)RealtimeShadowQuality.High)
                RealtimeShadows = (RealtimeShadowQuality)shadows;
            int distance = PlayerPrefs.GetInt(ShadowDistanceKey, 50);
            ShadowDistance = 50;
            if (distance == 15 || distance == 30 || distance == 50)
                ShadowDistance = distance;
            int scale = PlayerPrefs.GetInt(RenderScaleKey, 100);
            RenderScalePercent = 100;
            if (IsValidScale(scale)) RenderScalePercent = scale;
            AntialiasingMode savedMode = (AntialiasingMode)PlayerPrefs.GetInt(AntiAliasingKey, 0);
            AntiAliasing = AntialiasingMode.None;
            if (savedMode == AntialiasingMode.FastApproximateAntialiasing ||
                savedMode == AntialiasingMode.SubpixelMorphologicalAntiAliasing)
                AntiAliasing = savedMode;
            int density = PlayerPrefs.GetInt(GrassDensitySettings.Key, 100);
            return density == 25 || density == 50 || density == 75 ? density : 100;
        }

        public void SetPreset(Camera camera, GraphicsPreset preset)
        {
            if (camera == null || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)) return;
            if (preset == Preset) return;
            ApplyPreset(camera, preset);
        }

        public void SetGlobalIllumination(bool enabled)
        {
            if (GlobalIllumination == enabled) return;
            GlobalIllumination = enabled;
            Preset = GraphicsPreset.Custom;
        }

        private void ApplyFog(FogQuality quality)
        {
            Fog = quality;
            Shader.SetGlobalFloat(MistReduction, (int)FogQuality.High - (int)quality);
        }

        public void SetFogQuality(FogQuality quality)
        {
            if (Fog == quality) return;
            ApplyFog(quality);
            Preset = GraphicsPreset.Custom;
        }

        private void ApplyWater(WaterQuality quality)
        {
            Water = quality;
            Shader.SetKeyword(LowWater, quality == WaterQuality.Low);
            Shader.SetKeyword(MediumWater, quality == WaterQuality.Medium);
        }

        public void SetWaterQuality(WaterQuality quality)
        {
            if (Water == quality) return;
            ApplyWater(quality);
            Preset = GraphicsPreset.Custom;
        }

        public void SetGrassDensity(int percent)
        {
            if (percent < 25 || percent > 100 || percent % 25 != 0 || percent == GrassDensity.Percent) return;
            GrassDensity.SetPercent(percent);
            Preset = GraphicsPreset.Custom;
        }

        public void ApplyPreset(Camera camera, GraphicsPreset preset)
        {
            Preset = preset;
            GrassDensity.SetPercent(LoadQuality(preset));
            ApplyGraphics(camera);
            ApplyContactShadows(camera);
            ApplyGeometry();
        }

        public void SaveQuality()
        {
            PlayerPrefs.SetInt(PresetKey, (int)Preset);
            if (Preset != GraphicsPreset.Custom)
            {
                PlayerPrefs.Save();
                return;
            }
            PlayerPrefs.SetInt(GeometryKey, SimpleGeometry ? 1 : 0);
            PlayerPrefs.SetInt(GlobalIlluminationKey, GlobalIllumination ? 1 : 0);
            PlayerPrefs.SetInt(GrassDensitySettings.Key, GrassDensity.Percent);
            PlayerPrefs.SetInt(FogKey, (int)Fog);
            PlayerPrefs.SetInt(WaterKey, (int)Water);
            PlayerPrefs.SetInt(RealtimeShadowsKey, (int)RealtimeShadows);
            PlayerPrefs.SetInt(ShadowDistanceKey, ShadowDistance);
            PlayerPrefs.SetInt(ShadowsKey, (int)ContactShadows);
            PlayerPrefs.SetInt(RenderScaleKey, RenderScalePercent);
            PlayerPrefs.SetInt(AntiAliasingKey, (int)AntiAliasing);
            PlayerPrefs.Save();
        }

        public void SetAntiAliasing(Camera camera, AntialiasingMode mode)
        {
            if (camera == null) return;
            AntiAliasing = mode;
            ApplyAntiAliasing(camera.GetUniversalAdditionalCameraData());
            Preset = GraphicsPreset.Custom;
        }

        private void ApplyAntiAliasing(UniversalAdditionalCameraData data)
        {
            data.antialiasing = AntiAliasing;
            data.renderPostProcessing = AntiAliasing != AntialiasingMode.None;
            if (AntiAliasing == AntialiasingMode.SubpixelMorphologicalAntiAliasing)
                data.antialiasingQuality = AntialiasingQuality.High;
        }

        private void ApplyFrameTiming()
        {
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = VSync ? -1 : FrameLimit;
        }

        public void SetFrameTiming(int limit, bool vSync)
        {
            if (FrameLimit == limit && VSync == vSync) return;
            FrameLimit = limit;
            VSync = vSync;
            ApplyFrameTiming();
            PlayerPrefs.SetInt(VSyncKey, VSync ? 1 : 0);
            PlayerPrefs.SetInt(FrameLimitKey, FrameLimit);
            PlayerPrefs.Save();
        }

        private static bool IsValidScale(int percent) =>
            percent >= 50 && percent <= 100 && percent % RenderScaleStep == 0;

        public void SetRenderScale(Camera camera, int percent)
        {
            if (!IsValidScale(percent) || percent == RenderScalePercent) return;
            int previous = RenderScalePercent;
            RenderScalePercent = percent;
            if (!ApplyGraphics(camera))
            {
                RenderScalePercent = previous;
                return;
            }
            Preset = GraphicsPreset.Custom;
        }

        public bool ApplyGraphics(Camera camera)
        {
            if (camera == null || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline))
                return false;

            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            ApplyAntiAliasing(data);
            data.renderShadows = RealtimeShadows != RealtimeShadowQuality.Off;
            UniversalRenderPipelineAsset source = runtimePipeline == null ? pipeline : sourcePipeline;
            bool off = RealtimeShadows == RealtimeShadowQuality.Off;
            bool high = RealtimeShadows == RealtimeShadowQuality.High || off;
            float scale = RenderScalePercent / 100f;
            if (source.renderScale == scale && (off || (high && source.shadowDistance == ShadowDistance)))
            {
                RestorePipeline();
                return true;
            }

            // Only modify a runtime copy. Keep the project's renderer list (including SSAO) intact.
            if (runtimePipeline == null)
            {
                originalOverride = QualitySettings.renderPipeline;
                sourcePipeline = pipeline;
                runtimePipeline = Object.Instantiate(pipeline);
                runtimePipeline.hideFlags = HideFlags.DontSave;
            }
            bool low = RealtimeShadows == RealtimeShadowQuality.Low;
            runtimePipeline.mainLightShadowmapResolution = high ? source.mainLightShadowmapResolution : low ? 512 : 1024;
            runtimePipeline.additionalLightsShadowmapResolution = high ? source.additionalLightsShadowmapResolution : low ? 1024 : 2048;
            runtimePipeline.shadowCascadeCount = high ? source.shadowCascadeCount : low ? 1 : 2;
            runtimePipeline.shadowDistance = off ? source.shadowDistance : ShadowDistance;
            runtimePipeline.renderScale = scale;
            if (QualitySettings.renderPipeline != runtimePipeline)
                QualitySettings.renderPipeline = runtimePipeline;
            return true;
        }

        public void SetShadowDistance(Camera camera, int meters)
        {
            int previous = ShadowDistance;
            ShadowDistance = meters;
            if (!ApplyGraphics(camera))
            {
                ShadowDistance = previous;
                return;
            }
            Preset = GraphicsPreset.Custom;
        }

        public void SetRealtimeShadows(Camera camera, RealtimeShadowQuality quality)
        {
            RealtimeShadowQuality previous = RealtimeShadows;
            RealtimeShadows = quality;
            if (!ApplyGraphics(camera))
            {
                RealtimeShadows = previous;
                return;
            }
            Preset = GraphicsPreset.Custom;
        }

        private void RestorePipeline()
        {
            if (runtimePipeline == null) return;
            if (QualitySettings.renderPipeline == runtimePipeline)
                QualitySettings.renderPipeline = originalOverride;
            Object.Destroy(runtimePipeline);
            runtimePipeline = null;
            sourcePipeline = null;
        }

        public void Dispose()
        {
            QualitySettings.vSyncCount = originalVSync;
            Application.targetFrameRate = originalFrameRate;
            GrassDensity.Dispose();
            ApplyFog(FogQuality.High);
            ApplyWater(WaterQuality.High);
            RestorePipeline();
        }

        public bool ApplyContactShadows(Camera camera)
        {
            if (camera == null || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline))
                return false;

            // Resolve by name so a different pipeline or reordered renderer list is safe.
            System.ReadOnlySpan<ScriptableRendererData> renderers = pipeline.rendererDataList;
            int high = -1, medium = -1, off = -1;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                switch (renderers[i].name)
                {
                    case "PC_Renderer": high = i; break;
                    case "PC_Renderer_SSAOMedium": medium = i; break;
                    case "PC_Renderer_SSAOOff": off = i; break;
                }
            }
            if (high < 0 || medium < 0 || off < 0) return false;
            camera.GetUniversalAdditionalCameraData().SetRenderer(
                ContactShadows == ContactShadowQuality.High ? high :
                ContactShadows == ContactShadowQuality.Off ? off : medium);
            return true;
        }

        public void SetContactShadows(Camera camera, ContactShadowQuality quality)
        {
            ContactShadowQuality previous = ContactShadows;
            ContactShadows = quality;
            if (!ApplyContactShadows(camera))
            {
                ContactShadows = previous;
                return;
            }
            Preset = GraphicsPreset.Custom;
        }

        public void SetScreen(bool fullScreen, Vector2Int size)
        {
            bool resize = size != SelectedResolution && resolutions.Contains(size);
            if (!resize && fullScreen == FullScreen) return;
            Apply(fullScreen, resize ? size : SavedResolution());
            PlayerPrefs.SetInt(PreferenceKey, fullScreen ? 1 : 0);
            if (resize)
            {
                PlayerPrefs.SetInt(WidthKey, size.x);
                PlayerPrefs.SetInt(HeightKey, size.y);
            }
            PlayerPrefs.Save();
        }

        private static Vector2Int SavedResolution() =>
            new Vector2Int(PlayerPrefs.GetInt(WidthKey, 0), PlayerPrefs.GetInt(HeightKey, 0));

        public void RefreshResolutions()
        {
            SelectedResolution = new Vector2Int(Screen.width, Screen.height);
            resolutions.Clear();
            foreach (Resolution mode in Screen.resolutions)
            {
                Vector2Int size = new Vector2Int(mode.width, mode.height);
                if (size.x > 0 && size.y > 0 && !resolutions.Contains(size))
                    resolutions.Add(size);
            }
            resolutions.Sort((a, b) => a.x == b.x ? b.y.CompareTo(a.y) : b.x.CompareTo(a.x));
        }

        private void Apply(bool enabled, Vector2Int size)
        {
            bool supported = resolutions.Contains(size);
            if (supported) SelectedResolution = size;
#if !UNITY_EDITOR
            FullScreenMode mode = enabled ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (supported) Screen.SetResolution(size.x, size.y, mode);
            else Screen.fullScreenMode = mode;
#endif
        }
    }
}
