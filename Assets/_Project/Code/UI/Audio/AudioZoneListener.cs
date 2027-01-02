using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memories.Gameplay.UI
{
    [DisallowMultipleComponent, AddComponentMenu("")]
    public sealed class AudioZoneListener : MonoBehaviour
    {
        private readonly AudioZoneMix mix = new AudioZoneMix();
        private AudioVolumeSettings settings;
        private readonly List<(AudioSource source, float volume, float start, float duration)> outgoing = new();
        private LocationMusicConfig config;
        private Scene location;
        private float clock, fadeStart, fadeDuration, lastAmbient;

        private void Awake() => config = Resources.Load<LocationMusicConfig>("LocationMusicConfig");

        public void SetLocation(Scene next)
        {
            if (location == next) return;
            fadeStart = clock;
            fadeDuration = location.IsValid() ? Mathf.Max(0, config.zoneCrossfadeDuration) : 0;
            // Смена происходит до отключения корней и выгрузки старой сцены.
            foreach (AudioZoneMix.Track track in mix.Tracks)
                if (track.Zone != null && track.Zone.gameObject.scene == location)
                    track.DetachSources(FadeOut);
            location = next;
        }

        private void FadeOut(AudioSource source)
        {
            if (fadeDuration <= 0 || lastAmbient <= 0 || (!source.isPlaying && !AudioListener.pause))
            {
                source.Stop();
                Destroy(source.gameObject);
                return;
            }
            // Сохраняем позицию и текущий клип, но больше не запускаем звуки зоны.
            SceneManager.MoveGameObjectToScene(source.gameObject, gameObject.scene);
            outgoing.Add((source, source.volume / lastAmbient, clock, fadeDuration));
        }

        public void Register(AudioZone zone, AudioVolumeSettings audio)
        {
            settings = audio;
            mix.Add(zone);
        }

        private void LateUpdate()
        {
            if (AudioListener.pause || settings == null) return;
            float dt = Time.unscaledDeltaTime;
            clock += dt;
            lastAmbient = settings.Ambient;
            for (int i = outgoing.Count - 1; i >= 0; i--)
            {
                (AudioSource source, float volume, float start, float duration) = outgoing[i];
                float t = (clock - start) / duration;
                if (source != null && source.isPlaying && t < 1)
                {
                    source.volume = volume * lastAmbient * (1 - t);
                    continue;
                }
                if (source != null) Destroy(source.gameObject);
                outgoing.RemoveAt(i);
            }
            float gain = fadeDuration > 0 ? Mathf.Clamp01((clock - fadeStart) / fadeDuration) : 1;
            mix.Tick(transform.position, dt, lastAmbient * gain, activeLocation: location);
        }

        private void OnDisable()
        {
            foreach ((AudioSource source, float volume, float start, float duration) in outgoing)
                if (source != null) Destroy(source.gameObject);
            outgoing.Clear();
            mix.StopPlayback();
        }
        private void OnDestroy() => mix.Dispose();
    }
}
