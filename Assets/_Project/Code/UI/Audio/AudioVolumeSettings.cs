using R3;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Memories.Gameplay.UI
{
    public enum AudioChannel { Music, Sounds, Ambient }

    public sealed class AudioVolumeSettings : IDisposable
    {
        private const string Prefix = "Memories.Audio.";
        private const float EntryFadeSeconds = 3f;
        private float entryGain;
        private readonly Subject<Unit> changed = new Subject<Unit>();
        public Observable<Unit> Changed => changed;
        internal event Action<AudioSource> SoundCreated;
        internal void RegisterSound(AudioSource source) => SoundCreated?.Invoke(source);
        public float Master { get; private set; }
        public float Music { get; private set; }
        public float Sounds { get; private set; }
        public float Ambient { get; private set; }

        public AudioVolumeSettings()
        {
            Master = Read("Master");
            Music = Read("Music");
            Sounds = Read("Sounds");
            Ambient = Read("Ambient");
            MuteForLoading();
        }

        public void MuteForLoading()
        {
            entryGain = 0;
            ApplyMaster();
        }

        public async UniTask FadeInAsync(CancellationToken sessionToken)
        {
            float elapsed = 0;
            while (elapsed < EntryFadeSeconds)
            {
                await UniTask.NextFrame(cancellationToken: sessionToken);
                elapsed += Time.unscaledDeltaTime;
                entryGain = Mathf.SmoothStep(0, 1, elapsed / EntryFadeSeconds);
                ApplyMaster();
            }
        }

        private void ApplyMaster() => AudioListener.volume = Master * entryGain;

        public void SetMaster(float value) { Master = Clamp(value); ApplyMaster(); changed.OnNext(Unit.Default); }
        public void SetMusic(float value) { Music = Clamp(value); changed.OnNext(Unit.Default); }
        public void SetSounds(float value) { Sounds = Clamp(value); changed.OnNext(Unit.Default); }
        public void SetAmbient(float value) { Ambient = Clamp(value); changed.OnNext(Unit.Default); }
        public float Gain(AudioChannel channel) => channel == AudioChannel.Music ? Music :
            channel == AudioChannel.Ambient ? Ambient : Sounds;
        public void Dispose() => changed.Dispose();
        public void Save()
        {
            PlayerPrefs.SetFloat(Prefix + "Master", Master);
            PlayerPrefs.SetFloat(Prefix + "Music", Music);
            PlayerPrefs.SetFloat(Prefix + "Sounds", Sounds);
            PlayerPrefs.SetFloat(Prefix + "Ambient", Ambient);
            PlayerPrefs.Save();
        }

        public void DiscardChanges()
        {
            SetMaster(Read("Master"));
            SetMusic(Read("Music"));
            SetSounds(Read("Sounds"));
            SetAmbient(Read("Ambient"));
        }

        private static float Read(string key) => Clamp(PlayerPrefs.GetFloat(Prefix + key, 1));
        private static float Clamp(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 1 : Mathf.Clamp01(value);
    }
}
