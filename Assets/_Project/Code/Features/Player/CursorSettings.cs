using UnityEngine;

namespace Memories.Gameplay.Player
{
    public sealed class CursorSettings
    {
        public const float MinimumSensitivity = 0.1f;
        public const float MaximumSensitivity = 2f;
        public const float DefaultSensitivity = 1f;
        // Настройки не зависят от прогресса сессии и сохраняются при сбросе сохранений.
        private const string Prefix = "Memories.Options.Cursor.";
        public bool InvertX { get; private set; } = PlayerPrefs.GetInt(Prefix + "InvertX", 0) != 0;
        public bool InvertY { get; private set; } = PlayerPrefs.GetInt(Prefix + "InvertY", 0) != 0;
        public float Sensitivity { get; private set; } = ReadSensitivity();

        public void SetInvertX(bool value) { InvertX = value; Save("InvertX", value); }
        public void SetInvertY(bool value) { InvertY = value; Save("InvertY", value); }
        public void SetSensitivity(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return;
            Sensitivity = Mathf.Clamp(value, MinimumSensitivity, MaximumSensitivity);
            PlayerPrefs.SetFloat(Prefix + "Sensitivity", Sensitivity);
            PlayerPrefs.Save();
        }

        public Vector2 Apply(Vector2 delta) =>
            new Vector2(InvertX ? -delta.x : delta.x, InvertY ? -delta.y : delta.y) * Sensitivity;

        private static float ReadSensitivity()
        {
            float value = PlayerPrefs.GetFloat(Prefix + "Sensitivity", DefaultSensitivity);
            return float.IsNaN(value) || float.IsInfinity(value) ? DefaultSensitivity :
                Mathf.Clamp(value, MinimumSensitivity, MaximumSensitivity);
        }

        private static void Save(string axis, bool value)
        {
            PlayerPrefs.SetInt(Prefix + axis, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
