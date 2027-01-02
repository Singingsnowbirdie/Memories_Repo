using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memories.Gameplay.UI
{
    // Одинаковое сведение для камеры игрока и камеры Scene View.
    public sealed class AudioZoneMix : IDisposable
    {
        public sealed class Track
        {
            public readonly AudioZone Zone;
            public bool Solo, Mute;
            public float Gain { get; internal set; }
            internal float Envelope;
            internal readonly List<Voice> Voices = new List<Voice>();
            // Первый клип расходует всю одноразовую последовательность, даже если игрок уйдёт.
            private readonly HashSet<AudioZone.Layer> played = new HashSet<AudioZone.Layer>();

            private static bool IsOneShot(AudioZone.Layer layer) =>
                layer.playback == AudioZone.Playback.OnEnter ||
                (layer.playback == AudioZone.Playback.Sequential && !layer.repeatSequence);

            internal bool AlreadyPlayed(AudioZone.Layer layer) => IsOneShot(layer) && played.Contains(layer);

            internal void RecordStart(AudioZone.Layer layer)
            {
                if (IsOneShot(layer)) played.Add(layer);
            }

            internal bool HasRemainingAudio()
            {
                if (played.Count == 0) return true;
                foreach (AudioZone.Layer layer in Zone.layers)
                {
                    if (layer != null && layer.enabled && !AlreadyPlayed(layer)) return true;
                }
                return false;
            }

            private readonly List<(AudioSource source, double end)> tails = new List<(AudioSource, double)>();
            private readonly List<int> playableSets = new List<int>();
            private int previousSet;
            private float pause;
            internal int ActiveSet { get; private set; }

            private readonly AudioZoneMix mix;

            internal Track(AudioZone zone, AudioZoneMix mix)
            {
                Zone = zone;
                this.mix = mix;
            }

            internal void Finish(AudioSource source, float duration)
            {
                source.Stop();
                if (duration <= 0 || Zone == null || mix.stopping)
                {
                    DestroyEmitter(source);
                    return;
                }

                // Без входного потока Unity прекращает обработку фильтров.
                // На том же источнике продолжаем подавать тишину до затухания.
                source.clip = mix.Silence;
                source.loop = true;
                source.Play();
                tails.Add((source, AudioSettings.dspTime + duration + 0.1));
            }

            internal void UpdateTails(bool muted, bool clear = false)
            {
                for (int i = tails.Count - 1; i >= 0; i--)
                {
                    (AudioSource source, double end) = tails[i];
                    if (source != null && !clear && AudioSettings.dspTime < end)
                    {
                        if (source.mute != muted) source.mute = muted;
                        continue;
                    }
                    if (source != null) DestroyEmitter(source);
                    tails.RemoveAt(i);
                }
            }

            private static void DestroyEmitter(AudioSource source)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(source.gameObject);
                else UnityEngine.Object.DestroyImmediate(source.gameObject);
            }

            internal void UpdateSet(float dt, System.Random random)
            {
                if (ActiveSet != 0)
                {
                    for (int i = 0; i < Voices.Count; i++)
                    {
                        AudioZone.Layer layer = Zone.layers[i];
                        if (layer != null && layer.enabled && layer.playback == AudioZone.Playback.RandomSet &&
                            layer.setNumber == ActiveSet && Voices[i].Busy) return;
                    }
                    previousSet = ActiveSet;
                    ActiveSet = 0;
                    pause = Zone.setsWithoutPause ? 0 :
                        Mathf.Lerp(Zone.setInterval.x, Zone.setInterval.y, (float)random.NextDouble());
                }
                pause = Mathf.Max(0, pause - dt);
                if (pause > 0 && !Zone.setsWithoutPause) return;

                // Один шанс на набор независимо от количества слоёв в нём.
                playableSets.Clear();
                foreach (AudioZone.Layer layer in Zone.layers)
                {
                    if (layer == null || !layer.enabled || layer.playback != AudioZone.Playback.RandomSet ||
                        playableSets.Contains(layer.setNumber)) continue;
                    foreach (AudioClip clip in layer.clips)
                    {
                        if (clip == null) continue;
                        playableSets.Add(layer.setNumber);
                        break;
                    }
                }
                if (playableSets.Count == 0) return;
                if (Zone.avoidRepeatSet && playableSets.Count > 1) playableSets.Remove(previousSet);
                ActiveSet = playableSets[random.Next(playableSets.Count)];
                for (int i = 0; i < Voices.Count; i++)
                {
                    AudioZone.Layer layer = Zone.layers[i];
                    if (layer != null && layer.playback == AudioZone.Playback.RandomSet && layer.setNumber == ActiveSet)
                        Voices[i].BeginSet();
                }
            }

            internal void DetachSources(Action<AudioSource> detach)
            {
                foreach (Voice voice in Voices) voice.DetachSource(detach);
                foreach ((AudioSource source, double end) in tails)
                    if (source != null) detach(source);
                tails.Clear();
                Stop();
            }

            internal void Stop()
            {
                foreach (Voice voice in Voices) voice.Stop();
                Voices.Clear();
                ActiveSet = previousSet = 0;
                pause = 0;
                Gain = Envelope = 0;
            }
        }

        internal sealed class Voice
        {
            private readonly Track track;
            private float tailDuration;
            private AudioSource source;
            private AudioClip last;
            private int slot = -1;
            private int pendingSlot = -1;
            private float elapsedBeforeClip;
            private float pitchSample;
            private float volumeSample;
            private float delay;
            private bool started, waiting;
            private AudioZone.Playback mode;

            public Voice(Track track) => this.track = track;

            public bool Playing => source != null && source.isPlaying;
            public bool Busy => Playing || (started && last != null && last.loadState == AudioDataLoadState.Loading);

            public void BeginSet() => started = false;

            private void Create(AudioZone zone)
            {
                GameObject emitter = new GameObject("Memories • звук зоны") { hideFlags = HideFlags.HideAndDontSave };
                // Выключение объекта зоны не должно выключать уже звучащее эхо.
                if (Application.isPlaying)
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(emitter, zone.gameObject.scene);
                source = emitter.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.dopplerLevel = 0;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.velocityUpdateMode = AudioVelocityUpdateMode.Dynamic;
            }

            private void Configure(AudioZone zone, AudioZone.Layer layer, AudioZone.ClipSettings settings, bool audition)
            {
                if (source.outputAudioMixerGroup != zone.output) source.outputAudioMixerGroup = zone.output;
                source.spatialBlend = audition ? 0 : (settings?.spatialBlend ?? (layer.spatial ? 1 : 0));
                source.panStereo = settings?.panStereo ?? layer.panStereo;
                source.reverbZoneMix = settings?.reverbZoneMix ?? 1;
                source.dopplerLevel = audition ? 0 : (settings?.dopplerLevel ?? 0);
                source.spread = settings?.spread ?? 0;
                source.minDistance = 0.01f;
                source.maxDistance = settings?.maxDistance ?? layer.maxDistance;
                source.minDistance = settings?.minDistance ?? layer.minDistance;
                source.rolloffMode = settings?.rolloff ?? AudioRolloffMode.Linear;
                if (source.rolloffMode == AudioRolloffMode.Custom)
                    source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, settings.curve);
                Vector2 pitch = settings?.pitch ?? layer.pitch;
                source.pitch = Mathf.Lerp(pitch.x, pitch.y, pitchSample);
                tailDuration = AudioZoneEffects.Apply(source.gameObject, zone);
            }

            public void Tick(AudioZone zone, AudioZone.Layer layer, float gain, float dt, System.Random random, bool audition)
            {
                if (layer == null || !layer.enabled || layer.clips.Length == 0)
                {
                    Stop();
                    return;
                }
#if UNITY_EDITOR
                if (source != null && (mode != layer.playback || last == null || slot >= layer.clips.Length || layer.clips[slot] != last)) Stop();
#endif
                // Освобождаем голос для следующего клипа, сохраняя паузу и состояние набора.
                if (source != null && tailDuration > 0 && !Busy) Release();
                if (source != null)
                {
                    AudioZone.ClipSettings current = layer.SettingsAt(slot);
#if UNITY_EDITOR
                    if (!Application.isPlaying) Configure(zone, layer, current, audition);
#endif
                    UpdatePositionAndVolume(zone, layer, current, gain);
                }
                if (Busy || (started && (mode == AudioZone.Playback.OnEnter || mode == AudioZone.Playback.RandomSet))) return;
                if (started && mode == AudioZone.Playback.Random && !layer.withoutPause)
                {
                    if (!waiting)
                    {
                        delay = Mathf.Lerp(layer.interval.x, layer.interval.y, (float)random.NextDouble());
                        waiting = true;
                    }
                    delay -= dt;
                    if (delay > 0) return;
                }
                if (!started && track.AlreadyPlayed(layer)) return;
                if (layer.playback == AudioZone.Playback.Sequential)
                {
                    int next = layer.NextIndex(started && mode == layer.playback ? slot : -1);
                    if (next < 0) { pendingSlot = -1; Release(); return; }
                    if (pendingSlot != next)
                    {
                        pendingSlot = next;
                        elapsedBeforeClip = 0;
                    }
                    else elapsedBeforeClip += dt;
                    // Пауза действует и для клипов с общими настройками звука слоя.
                    if (next < layer.clipSettings.Length &&
                        elapsedBeforeClip < (layer.clipSettings[next]?.sequenceDelay ?? 0f)) return;
                    slot = next;
                }
                else slot = layer.ChooseIndex(last, random);
                if (slot < 0) { Stop(); return; }
                pendingSlot = -1;
                last = layer.clips[slot];
                if (source == null) Create(zone);
                mode = layer.playback;
                waiting = false;
                source.clip = last;
                pitchSample = (float)random.NextDouble();
                if (mode == AudioZone.Playback.Random || mode == AudioZone.Playback.RandomSet)
                    volumeSample = (float)random.NextDouble();
                AudioZone.ClipSettings settings = layer.SettingsAt(slot);
                Configure(zone, layer, settings, audition);
                UpdatePositionAndVolume(zone, layer, settings, gain);
                source.loop = mode == AudioZone.Playback.Loop;
                source.Play();
                if (!started) track.RecordStart(layer);
                started = true;
            }

            private void UpdatePositionAndVolume(AudioZone zone, AudioZone.Layer layer, AudioZone.ClipSettings settings, float gain)
            {
                source.volume = gain * (settings?.volume ?? layer.volume);
                if (mode == AudioZone.Playback.Random || mode == AudioZone.Playback.RandomSet)
                    source.volume *= Mathf.Lerp(layer.volumeRange.x, layer.volumeRange.y, volumeSample);
                if (source.spatialBlend <= 0) return;
                Transform anchor = settings != null ? settings.anchor : layer.anchor;
                source.transform.position = anchor != null ? anchor.position : zone.WorldCenter;
            }

            public void Stop()
            {
                pendingSlot = -1;
                started = waiting = false;
                Release();
            }

            internal void DetachSource(Action<AudioSource> detach)
            {
                if (source != null) detach(source);
                source = null;
            }

            private void Release()
            {
                if (source == null) return;
                track.Finish(source, tailDuration);
                source = null;
                tailDuration = 0;
            }
        }

        private readonly System.Random random = new System.Random();
        private AudioClip silence;
        private bool stopping;
        private AudioClip Silence
        {
            get
            {
                if (silence == null)
                {
                    silence = AudioClip.Create("Memories • тишина для фильтров", 4096, 1, AudioSettings.outputSampleRate, false);
                    silence.hideFlags = HideFlags.HideAndDontSave;
                }
                return silence;
            }
        }
        private readonly List<Track> tracks = new List<Track>();
        public IReadOnlyList<Track> Tracks => tracks;
        public int PlayingCount { get; private set; }
        public bool HasSolo { get; private set; }

        public void Add(AudioZone zone)
        {
            foreach (Track track in tracks) if (track.Zone == zone) return;
            tracks.Add(new Track(zone, this));
        }

        public void Tick(Vector3 listener, float dt, float ambient, int auditionLayer = -1,
            Scene? activeLocation = null)
        {
            HasSolo = false;
            PlayingCount = 0;
            for (int i = tracks.Count - 1; i >= 0; i--)
            {
                Track track = tracks[i];
                AudioZone zone = track.Zone;
                if (zone == null)
                {
                    track.Stop();
                    track.UpdateTails(false, true);
                    tracks.RemoveAt(i);
                    continue;
                }
                // Предзагруженные зоны не участвуют в сведении до перехода игрока.
                if (activeLocation.HasValue && zone.gameObject.scene != activeLocation.Value)
                {
                    track.Stop();
                    track.UpdateTails(false, true);
                    continue;
                }
                if (!zone.isActiveAndEnabled) { track.Stop(); continue; }
                if (track.Solo && !track.Mute) HasSolo = true;
                float weight = auditionLayer >= 0 ? 1 : zone.Weight(listener);
                // Завершённая зона при повторном входе не должна приглушать фон.
                if (weight > 0 && track.Envelope <= 0 && !track.HasRemainingAudio()) continue;
                float fade = weight > track.Envelope ? zone.fadeIn : zone.fadeOut;
                track.Envelope = fade <= 0 || auditionLayer >= 0 ? weight :
                    Mathf.MoveTowards(track.Envelope, weight, dt / fade);
            }

            foreach (Track track in tracks)
            {
                AudioZone zone = track.Zone;
                track.UpdateTails(track.Mute || (HasSolo && !track.Solo) || ambient <= 0);
                if (track.Envelope <= 0) { track.Stop(); continue; }
                float gain = track.Mute || (HasSolo && !track.Solo) ? 0 : track.Envelope * zone.volume;
                foreach (Track other in tracks)
                {
                    if (other.Envelope <= 0 || other.Mute || (HasSolo && !other.Solo) ||
                        other.Zone.priority <= zone.priority || other.Zone.blend == AudioZone.Blend.Mix) continue;
                    float remaining = other.Zone.blend == AudioZone.Blend.Replace ? 0 : other.Zone.lowerVolume;
                    gain *= Mathf.Lerp(1, remaining, other.Envelope);
                }
                track.Gain = gain * ambient;
                while (track.Voices.Count > zone.layers.Length)
                {
                    int last = track.Voices.Count - 1;
                    track.Voices[last].Stop();
                    track.Voices.RemoveAt(last);
                }
                if (auditionLayer < 0) track.UpdateSet(dt, random);
                for (int i = 0; i < zone.layers.Length; i++)
                {
                    if (i == track.Voices.Count) track.Voices.Add(new Voice(track));
                    Voice voice = track.Voices[i];
                    if (auditionLayer >= 0 && auditionLayer != i) { voice.Stop(); continue; }
                    AudioZone.Layer layer = zone.layers[i];
                    if (auditionLayer < 0 && layer != null && layer.playback == AudioZone.Playback.RandomSet &&
                        layer.setNumber != track.ActiveSet) { voice.Stop(); continue; }
                    voice.Tick(zone, layer, track.Gain, dt, random, auditionLayer >= 0);
                    if (voice.Playing) PlayingCount++;
                }
            }
        }

        public void StopPlayback()
        {
            stopping = true;
            foreach (Track track in tracks)
            {
                track.Stop();
                track.UpdateTails(false, true);
            }
            stopping = false;
            if (silence != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(silence);
                else UnityEngine.Object.DestroyImmediate(silence);
                silence = null;
            }
            PlayingCount = 0;
            HasSolo = false;
        }

        public void Dispose()
        {
            StopPlayback();
            tracks.Clear();
        }
    }
}
