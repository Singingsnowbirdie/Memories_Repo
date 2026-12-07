using UnityEngine;

namespace Memories.Gameplay.UI
{
    public sealed class DisplaySettings
    {
        private const string PreferenceKey = "Memories.Options.FullScreen";

        public bool FullScreen => Screen.fullScreen;

        public DisplaySettings()
        {
            if (PlayerPrefs.HasKey(PreferenceKey)) Apply(PlayerPrefs.GetInt(PreferenceKey) != 0);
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
