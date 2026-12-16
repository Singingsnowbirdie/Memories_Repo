using UnityEngine;

namespace Memories.Gameplay.UI
{
    // Только звуковое представление: локацию и режим передают явно их владельцы.
    public sealed class LocationMusicManager : MonoBehaviour
    {
        private const float SilenceDuration = .75f;
        private LocationMusicConfig config;
        private AudioSource source;
        private AudioVolumeBinding binding;
        private AudioClip requestedClip;
        private float requestedVolume, gain, startGain, silenceRemaining;
        private string location;
        private float transitionTime;
        private float duck = 1, duckStart = 1, duckTarget = 1, duckTime;

        public void Initialize(LocationMusicConfig config, AudioVolumeSettings settings)
        {
            this.config = config;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0;
            source.ignoreListenerPause = true;
            source.volume = 0;
            source.outputAudioMixerGroup = config.outputGroup;
            binding = gameObject.AddComponent<AudioVolumeBinding>();
            binding.Initialize(settings, AudioChannel.Music);
        }

        public void SetLocation(string scenePath)
        {
            if (config == null || location == scenePath) return;
            location = scenePath;
            LocationMusicConfig.Entry entry = config.Find(scenePath);
            AudioClip clip = entry?.clip;
            float target = entry != null ? Mathf.Clamp01(entry.volume) : 0;
            // Одна дорожка для нескольких сцен не перезапускается.
            if (requestedClip == clip && requestedVolume == target) return;
            bool fadingOut = source.clip != null && source.clip != requestedClip;
            requestedClip = clip;
            requestedVolume = target;
            // Смена следующего трека не продлевает уже начатое затухание.
            if (fadingOut && source.clip != requestedClip) return;
            startGain = gain;
            transitionTime = 0;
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
            duckTime += deltaTime;
            float attenuation = config.duckDuration <= 0 ? 1 : Mathf.Clamp01(duckTime / config.duckDuration);
            duck = Mathf.Lerp(duckStart, duckTarget, attenuation);
            if (source.clip == null)
            {
                silenceRemaining = Mathf.Max(0, silenceRemaining - deltaTime);
                if (silenceRemaining > 0 || requestedClip == null) return;
                source.clip = requestedClip;
                source.Play();
                deltaTime = 0;
            }

            transitionTime += deltaTime;
            float fade = config.crossfadeDuration <= 0 ? 1 : Mathf.Clamp01(transitionTime / config.crossfadeDuration);
            bool fadingOut = source.clip != requestedClip;
            gain = Mathf.Lerp(startGain, fadingOut ? 0 : requestedVolume, fade);
            binding.Volume = gain * duck;
            if (!fadingOut || gain > 0) return;

            source.Stop();
            source.clip = null;
            startGain = transitionTime = 0;
            silenceRemaining = SilenceDuration;
        }

        public void StopImmediately()
        {
            if (source != null)
            {
                source.Stop();
                source.clip = null;
                binding.Volume = 0;
            }
            requestedClip = null;
            requestedVolume = gain = startGain = transitionTime = silenceRemaining = 0;
            location = null;
            duck = duckStart = duckTarget = 1;
        }

        private void OnDisable() => StopImmediately();
    }
}
