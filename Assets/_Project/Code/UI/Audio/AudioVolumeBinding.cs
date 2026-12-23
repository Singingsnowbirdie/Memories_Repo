using R3;
using System;
using UnityEngine;

namespace Memories.Gameplay.UI
{
    // Воспроизведение и плавные переходы задают Volume; привязка применяет пользовательскую громкость категории.
    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioVolumeBinding : MonoBehaviour
    {
        private IDisposable subscription;
        private AudioSource source;
        private AudioVolumeSettings settings;
        private AudioChannel channel;
        private float volume = 1;
        public float Volume { get => volume; set { volume = Mathf.Clamp01(value); Apply(); } }
        private void Awake() { source = GetComponent<AudioSource>(); volume = source.volume; }
        public void Initialize(AudioVolumeSettings settings, AudioChannel channel)
        {
            subscription?.Dispose();
            this.settings = settings;
            this.channel = channel;
            if (source == null) source = GetComponent<AudioSource>();
            if (channel == AudioChannel.Music)
            {
                // Музыка локаций и воспоминаний не участвует в акустике сцены.
                source.bypassEffects = true;
                source.bypassListenerEffects = true;
                source.bypassReverbZones = true;
                source.reverbZoneMix = 0f;
            }
            else settings.RegisterSound(source);
            subscription = settings.Changed.Subscribe(_ => Apply());
            Apply();
        }
        private void Apply()
        {
            if (source != null) source.volume = volume * (settings?.Gain(channel) ?? 1);
        }
        private void OnDestroy() { subscription?.Dispose(); }
    }
}
