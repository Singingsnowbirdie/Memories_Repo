using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Memories.Gameplay.UI
{
    public enum ContactShadowQuality { High, Medium, Off }

    public sealed class DisplaySettings
    {
        private const string PreferenceKey = "Memories.Options.FullScreen";
        private const string ShadowsKey = "Memories.Options.ContactShadows";
        public ContactShadowQuality ContactShadows { get; private set; } = ContactShadowQuality.Medium;

        public bool FullScreen => Screen.fullScreen;

        public DisplaySettings()
        {
            if (PlayerPrefs.HasKey(PreferenceKey)) Apply(PlayerPrefs.GetInt(PreferenceKey) != 0);
            int saved = PlayerPrefs.GetInt(ShadowsKey, (int)ContactShadowQuality.Medium);
            if (saved >= 0 && saved <= (int)ContactShadowQuality.Off)
                ContactShadows = (ContactShadowQuality)saved;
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

        public void CycleContactShadows(Camera camera)
        {
            ContactShadowQuality previous = ContactShadows;
            ContactShadows = previous switch
            {
                ContactShadowQuality.Medium => ContactShadowQuality.High,
                ContactShadowQuality.High => ContactShadowQuality.Off,
                _ => ContactShadowQuality.Medium
            };
            if (!ApplyContactShadows(camera))
            {
                ContactShadows = previous;
                return;
            }
            PlayerPrefs.SetInt(ShadowsKey, (int)ContactShadows);
            PlayerPrefs.Save();
        }

        public void SetFullScreen(bool enabled)
        {
            Apply(enabled);
            PlayerPrefs.SetInt(PreferenceKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        private static void Apply(bool enabled)
        {
#if !UNITY_EDITOR
            Screen.fullScreenMode = enabled ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
#endif
        }
    }
}
