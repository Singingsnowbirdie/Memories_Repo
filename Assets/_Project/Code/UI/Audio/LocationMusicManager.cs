using System.Collections.Generic;
using UnityEngine;

namespace Memories.Gameplay.UI
{
    // Только звуковое представление: локацию и режим передают явно их владельцы.
    public sealed class LocationMusicManager : MonoBehaviour
    {
        private sealed class Voice
        {
            public AudioSource source;
            public AudioVolumeBinding binding;
            public float start, gain, target;
        }

        private readonly List<Voice> voices = new List<Voice>();
        private LocationMusicConfig config;
        private AudioVolumeSettings settings;
        private Voice current;
        private string location;
        private float transitionTime;
        private float duck = 1, duckStart = 1, duckTarget = 1, duckTime;

        public void Initialize(LocationMusicConfig config, AudioVolumeSettings settings)
        {
            this.config = config;
            this.settings = settings;
        }

        public void SetLocation(string scenePath)
        {
            if (config == null || location == scenePath) return;
            location = scenePath;
            LocationMusicConfig.Entry entry = config.Find(scenePath);
            AudioClip clip = entry?.clip;
            float target = entry != null ? Mathf.Clamp01(entry.volume) : 0;
            // Одна дорожка для нескольких сцен не перезапускается.
            if (current != null && current.source.clip == clip && current.target == target) return;
            Voice next = clip == null ? null : voices.Find(voice => voice.source.clip == clip);
            if (clip != null && next == null)
            {
                GameObject audio = new GameObject("Location music: " + clip.name);
                audio.transform.SetParent(transform, false);
                AudioSource source = audio.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0;
                source.ignoreListenerPause = true;
                source.volume = 0;
                source.clip = clip;
                source.outputAudioMixerGroup = config.outputGroup;
                AudioVolumeBinding binding = audio.AddComponent<AudioVolumeBinding>();
                binding.Initialize(settings, AudioChannel.Music);
                next = new Voice { source = source, binding = binding };
                voices.Add(next);
                source.Play();
            }
            current = next;
            transitionTime = 0;
            foreach (Voice voice in voices)
            {
                voice.start = voice.gain;
                voice.target = voice == current ? target : 0;
            }
            Advance(0);
        }

        public void SetMode(GameplayMode mode)
        {
            if (config == null) return;
            float target = mode == GameplayMode.Reading ? config.memoryGain :
                mode == GameplayMode.Playing ? 1 : config.pauseGain;
            target = Mathf.Clamp01(target);
            if (duckTarget == target) return;
            duckStart = duck;
            duckTarget = target;
            duckTime = 0;
            Advance(0);
        }

        private void Update() => Advance(Time.unscaledDeltaTime);

        // Интерполяция звука работает и при Time.timeScale == 0; прогрессию не проверяет.
        private void Advance(float deltaTime)
        {
            if (config == null) return;
            transitionTime += deltaTime;
            duckTime += deltaTime;
            float fade = config.crossfadeDuration <= 0 ? 1 : Mathf.Clamp01(transitionTime / config.crossfadeDuration);
            float attenuation = config.duckDuration <= 0 ? 1 : Mathf.Clamp01(duckTime / config.duckDuration);
            duck = Mathf.Lerp(duckStart, duckTarget, attenuation);
            for (int i = voices.Count - 1; i >= 0; i--)
            {
                Voice voice = voices[i];
                voice.gain = Mathf.Lerp(voice.start, voice.target, fade);
                voice.binding.Volume = voice.gain * duck;
                if (voice != current && fade >= 1)
                {
                    voice.source.Stop();
                    Destroy(voice.source.gameObject);
                    voices.RemoveAt(i);
                }
            }
        }

        public void StopImmediately()
        {
            foreach (Voice voice in voices)
            {
                voice.source.Stop();
                Destroy(voice.source.gameObject);
            }
            voices.Clear();
            current = null;
            location = null;
            duck = duckStart = duckTarget = 1;
        }

        private void OnDisable() => StopImmediately();
    }
}
