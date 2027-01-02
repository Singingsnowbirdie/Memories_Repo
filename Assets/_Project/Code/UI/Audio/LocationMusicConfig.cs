using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Memories.Gameplay.UI
{
    [CreateAssetMenu(menuName = "Memories/Audio/Location Music Config")]
    public sealed class LocationMusicConfig : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [Tooltip("Путь сцены, например Assets/_Project/Locations/House.unity")]
            public string locationScenePath;
            public AudioClip clip;
            [Range(0, 1)] public float volume = 1;
        }

        [InspectorName("Группа микшера")] public AudioMixerGroup outputGroup;
        [Min(0), InspectorName("Кроссфейд, секунд")] public float crossfadeDuration = 2;
        [Min(0), InspectorName("Кроссфейд аудиозон, секунд")] public float zoneCrossfadeDuration = 2f;
        [Range(0, 1), InspectorName("Громкость в паузе")] public float pauseGain = .3f;
        [Range(0, 1), InspectorName("Громкость во воспоминании")] public float memoryGain = .85f;
        [Min(0), InspectorName("Приглушение, секунд")] public float duckDuration = .5f;
        [InspectorName("Музыка локаций")] public Entry[] locations = Array.Empty<Entry>();

        public Entry Find(string scenePath)
        {
            foreach (Entry entry in locations)
                if (entry != null && string.Equals(entry.locationScenePath, scenePath, StringComparison.Ordinal)) return entry;
            return null;
        }

        private void OnValidate()
        {
            crossfadeDuration = Mathf.Max(0, crossfadeDuration);
            duckDuration = Mathf.Max(0, duckDuration);
        }
    }
}
