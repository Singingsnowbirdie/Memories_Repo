using System;
using UnityEngine;

namespace Memories.Gameplay.UI
{
    public sealed class BrightnessSettings : IDisposable
    {
        public const float Minimum = 0.6f;
        public const float Maximum = 1.6f;
        public const float Default = 1f;
        private const string ValueKey = "Memories.Options.Brightness";
        private const string CalibratedKey = "Memories.Options.BrightnessCalibrated";
        private static readonly int ShaderProperty = Shader.PropertyToID("_MemoriesBrightness");

        public float Value { get; private set; }
        public bool IsCalibrated => PlayerPrefs.GetInt(CalibratedKey, 0) != 0;

        public BrightnessSettings() => SetBrightness(PlayerPrefs.GetFloat(ValueKey, Default));

        public void SetBrightness(float value)
        {
            Value = float.IsNaN(value) || float.IsInfinity(value) ? Default : Mathf.Clamp(value, Minimum, Maximum);
            Shader.SetGlobalFloat(ShaderProperty, Value);
        }

        public void ConfirmCalibration()
        {
            PlayerPrefs.SetFloat(ValueKey, Value);
            PlayerPrefs.SetInt(CalibratedKey, 1);
            PlayerPrefs.Save();
        }

        public void Dispose() => Shader.SetGlobalFloat(ShaderProperty, Default);
    }
}
