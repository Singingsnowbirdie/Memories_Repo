using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Memories.Gameplay.UI
{
    [DisallowMultipleComponent, AddComponentMenu("Memories/Аудиозона")]
    public sealed class AudioZone : MonoBehaviour
    {
        public enum Blend
        {
            [InspectorName("Смешивать")] Mix,
            [InspectorName("Приглушать нижние")] Duck,
            [InspectorName("Замещать нижние")] Replace
        }

        public enum Playback
        {
            [InspectorName("Зациклить")] Loop,
            [InspectorName("Случайные звуки")] Random,
            [InspectorName("Один раз при входе")] OnEnter,
            [InspectorName("В случайном наборе")] RandomSet,
            [InspectorName("Последовательное воспроизведение")] Sequential
        }

        [Serializable]
        public sealed class ClipSettings
        {
            [Min(0)] public float sequenceDelay;
            public bool individual;
            [Range(0, 1)] public float volume = 1;
            [Range(-1, 1)] public float panStereo;
            public Vector2 pitch = Vector2.one;
            public Transform anchor;
            [Range(0, 1)] public float spatialBlend;
            [Range(0, 1.1f)] public float reverbZoneMix = 1;
            [Range(0, 5)] public float dopplerLevel = 1;
            [Range(0, 360)] public float spread;
            public AudioRolloffMode rolloff = AudioRolloffMode.Linear;
            [Min(0.01f)] public float minDistance = 1;
            [Min(0.02f)] public float maxDistance = 20;
            public AnimationCurve curve = AnimationCurve.Linear(0, 1, 1, 0);
        }

        [Serializable]
        public sealed class Layer
        {
            public string title = "Новый слой";
            public bool enabled = true;
            public Playback playback;
            public bool repeatSequence;
            public AudioClip[] clips = Array.Empty<AudioClip>();
            // Слоты, а не ссылки на ассеты: один клип может звучать из разных точек.
            public ClipSettings[] clipSettings = Array.Empty<ClipSettings>();
            [Range(0, 1)] public float volume = 0.8f;
            [Range(-1, 1)] public float panStereo;
            public Vector2 pitch = Vector2.one;
            public Vector2 interval = new Vector2(5, 15);
            public bool withoutPause;
            public Vector2 volumeRange = Vector2.one;
            [Min(1)] public int setNumber = 1;
            public bool avoidRepeat = true;
            public bool spatial;
            public Transform anchor;
            [Min(0.01f)] public float minDistance = 1;
            [Min(0.02f)] public float maxDistance = 20;

            public ClipSettings SettingsAt(int index)
            {
                if (index < 0 || index >= clipSettings.Length) return null;
                ClipSettings settings = clipSettings[index];
                return settings != null && settings.individual ? settings : null;
            }

            public int NextIndex(int previousSlot)
            {
                int count = repeatSequence ? clips.Length : clips.Length - previousSlot - 1;
                for (int step = 1; step <= count; step++)
                {
                    int index = (previousSlot + step) % clips.Length;
                    if (clips[index] != null) return index;
                }
                return -1;
            }

            public int ChooseIndex(AudioClip previous, System.Random random)
            {
                int selected = -1;
                int count = 0;
                int fallback = -1;
                for (int i = 0; i < clips.Length; i++)
                {
                    AudioClip clip = clips[i];
                    if (clip == null) continue;
                    if (avoidRepeat && clip == previous) { fallback = i; continue; }
                    if (random.Next(++count) == 0) selected = i;
                }
                return selected >= 0 ? selected : fallback;
            }
        }

        [Serializable]
        public sealed class ReverbSettings
        {
            [Range(-10000f, 0f)] public float dryLevel = 0f;
            [Range(-10000f, 0f)] public float room = 0f;
            [Range(-10000f, 0f)] public float roomHF = 0f;
            [Range(-10000f, 0f)] public float roomLF = 0f;
            [Range(0.1f, 20f)] public float decayTime = 1f;
            [Range(0.1f, 2f)] public float decayHFRatio = 0.5f;
            [Range(-10000f, 1000f)] public float reflectionsLevel = -10000f;
            [Range(0f, 0.3f)] public float reflectionsDelay = 0f;
            [Range(-10000f, 2000f)] public float reverbLevel = 0f;
            [Range(0f, 0.1f)] public float reverbDelay = 0.04f;
            [Range(1000f, 20000f)] public float hfReference = 5000f;
            [Range(20f, 1000f)] public float lfReference = 250f;
            [Range(0f, 100f)] public float diffusion = 100f;
            [Range(0f, 100f)] public float density = 100f;
        }

        public Vector3 center;
        public Vector3 size = new Vector3(8, 4, 8);
        public Color color = new Color(0.18f, 0.8f, 0.65f);
        [Min(0)] public float transition = 2;
        [Min(0)] public float fadeIn = 1;
        [Min(0)] public float fadeOut = 1.5f;
        [Range(0, 1)] public float volume = 1;
        public int priority;
        public Blend blend;
        [Range(0, 1)] public float lowerVolume = 0.35f;
        public AudioMixerGroup output;
        public Layer[] layers = { new Layer() };
        public Vector2 setInterval = new Vector2(5, 15);
        public bool setsWithoutPause;
        public bool avoidRepeatSet = true;
        public bool echo;
        [Range(10, 5000)] public float echoDelay = 350;
        [Range(0, 1)] public float echoDecay = 0.3f;
        [Range(0, 1)] public float echoDryMix = 1f;
        [Range(0, 1)] public float echoWetMix = 1f;
        public AudioReverbPreset reverb = AudioReverbPreset.Off;
        public ReverbSettings customReverb = new ReverbSettings();
        public bool lowPass;
        [Range(10, 22000)] public float cutoff = 3200;
        public bool highPass;
        [Range(10, 22000)] public float highPassCutoff = 100;
        public bool chorus;
        [Range(0, 1)] public float chorusDryMix = 0.5f;
        [Range(0, 1)] public float chorusWetMix1 = 0.5f;
        [Range(0, 1)] public float chorusWetMix2 = 0.5f;
        [Range(0, 1)] public float chorusWetMix3 = 0.5f;
        [Range(0.1f, 100)] public float chorusDelay = 40;
        [Range(0, 20)] public float chorusRate = 0.8f;
        [Range(0, 1)] public float chorusDepth = 0.03f;

        public Vector3 WorldCenter => transform.TransformPoint(center);
        public Vector3 WorldSize
        {
            get
            {
                Vector3 scale = transform.lossyScale;
                return Vector3.Scale(size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            }
        }

        // Обе границы — ориентированные параллелепипеды. Ширина перехода всегда в метрах.
        public float Weight(Vector3 listener)
        {
            Vector3 local = Quaternion.Inverse(transform.rotation) * (listener - WorldCenter);
            Vector3 half = WorldSize * 0.5f;
            float outside = Mathf.Max(Mathf.Abs(local.x) - half.x,
                Mathf.Max(Mathf.Abs(local.y) - half.y, Mathf.Abs(local.z) - half.z));
            if (outside <= 0) return 1;
            return transition <= 0 ? 0 : Mathf.SmoothStep(1, 0, outside / transition);
        }

        private void OnValidate()
        {
            size = Vector3.Max(size, Vector3.one * 0.01f);
            setInterval.x = Mathf.Max(0, setInterval.x);
            setInterval.y = Mathf.Max(setInterval.x, setInterval.y);
            foreach (Layer layer in layers)
            {
                if (layer == null) continue;
                layer.interval.x = Mathf.Max(0, layer.interval.x);
                layer.interval.y = Mathf.Max(layer.interval.x, layer.interval.y);
                layer.setNumber = Mathf.Max(1, layer.setNumber);
                layer.volumeRange.x = Mathf.Clamp01(layer.volumeRange.x);
                layer.volumeRange.y = Mathf.Clamp(layer.volumeRange.y, layer.volumeRange.x, 1);
                layer.pitch.x = Mathf.Clamp(layer.pitch.x, 0.1f, 3);
                layer.pitch.y = Mathf.Clamp(layer.pitch.y, layer.pitch.x, 3);
                layer.maxDistance = Mathf.Max(layer.minDistance + 0.01f, layer.maxDistance);
                foreach (ClipSettings settings in layer.clipSettings)
                {
                    if (settings == null) continue;
                    settings.pitch.x = Mathf.Clamp(settings.pitch.x, 0.1f, 3);
                    settings.pitch.y = Mathf.Clamp(settings.pitch.y, settings.pitch.x, 3);
                    settings.maxDistance = Mathf.Max(settings.minDistance + 0.01f, settings.maxDistance);
                }
            }
        }

#if UNITY_EDITOR
        private void Reset()
        {
            AudioMixer mixer = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/_Project/MainAudioMixer.mixer");
            if (mixer != null)
                foreach (AudioMixerGroup group in mixer.FindMatchingGroups("Ambience"))
                    if (group.name == "Ambience") { output = group; break; }
        }
#endif
    }
}
