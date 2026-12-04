using UnityEngine;

namespace Memories.Gameplay.UI
{
    public sealed class HintFrequencySettings
    {
        public const int MinimumSeconds = 30;
        public const int MaximumSeconds = 60;
        public const int DefaultSeconds = 60;
        private const string PreferenceKey = "Memories.Hints.IntervalSeconds";

        public int IntervalSeconds { get; private set; }

        public HintFrequencySettings()
        {
            IntervalSeconds = Mathf.Clamp(PlayerPrefs.GetInt(PreferenceKey, DefaultSeconds), MinimumSeconds, MaximumSeconds);
        }

        public void SetInterval(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds)) return;
            IntervalSeconds = Mathf.Clamp(Mathf.RoundToInt(seconds), MinimumSeconds, MaximumSeconds);
            PlayerPrefs.SetInt(PreferenceKey, IntervalSeconds);
        }

        public void Save() => PlayerPrefs.Save();
    }
}
