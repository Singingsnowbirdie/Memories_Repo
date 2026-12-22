using System;
using System.Collections.Generic;
using UnityEngine;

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

            internal Track(AudioZone zone) => Zone = zone;

            internal void Stop()
            {
                foreach (Voice voice in Voices) voice.Stop();
                Voices.Clear();
                Gain = Envelope = 0;
            }
        }

        internal sealed class Voice
        {
            private AudioSource source;
            private AudioClip last;
            private float delay;
            private bool started, waiting;
            private AudioZone.Playback mode;
#if !UNITY_WEBGL || UNITY_EDITOR
            private AudioEchoFilter echo;
            private AudioLowPassFilter lowPass;
            private AudioHighPassFilter highPass;
            private AudioChorusFilter chorus;
            private AudioReverbFilter reverb;
#endif

            public bool Playing => source != null && source.isPlaying;

            private void Create(AudioZone zone)
            {
                GameObject emitter = new GameObject("Memories • звук зоны") { hideFlags = HideFlags.HideAndDontSave };
                if (Application.isPlaying) emitter.transform.SetParent(zone.transform, false);
                source = emitter.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.dopplerLevel = 0;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.velocityUpdateMode = AudioVelocityUpdateMode.Dynamic;
            }

            private void Configure(AudioZone zone, AudioZone.Layer layer, bool spatial)
            {
                if (source.outputAudioMixerGroup != zone.output) source.outputAudioMixerGroup = zone.output;
                source.spatialBlend = spatial ? 1 : 0;
                source.maxDistance = layer.maxDistance;
                source.minDistance = layer.minDistance;
#if !UNITY_WEBGL || UNITY_EDITOR
                if (zone.echo && echo == null) echo = source.gameObject.AddComponent<AudioEchoFilter>();
                if (echo != null)
                {
                    echo.enabled = zone.echo;
                    echo.delay = zone.echoDelay;
                    echo.decayRatio = zone.echoDecay;
                }
                if (zone.lowPass && lowPass == null) lowPass = source.gameObject.AddComponent<AudioLowPassFilter>();
                if (lowPass != null)
                {
                    lowPass.enabled = zone.lowPass;
                    lowPass.cutoffFrequency = zone.cutoff;
                }
                if (zone.highPass && highPass == null) highPass = source.gameObject.AddComponent<AudioHighPassFilter>();
                if (highPass != null)
                {
                    highPass.enabled = zone.highPass;
                    highPass.cutoffFrequency = zone.highPassCutoff;
                }
                if (zone.chorus && chorus == null) chorus = source.gameObject.AddComponent<AudioChorusFilter>();
                if (chorus != null)
                {
                    chorus.enabled = zone.chorus;
                    chorus.dryMix = zone.chorusDryMix;
                    chorus.wetMix1 = zone.chorusWetMix1;
                    chorus.wetMix2 = zone.chorusWetMix2;
                    chorus.wetMix3 = zone.chorusWetMix3;
                    chorus.delay = zone.chorusDelay;
                    chorus.rate = zone.chorusRate;
                    chorus.depth = zone.chorusDepth;
                }
                if (zone.reverb != AudioReverbPreset.Off && reverb == null)
                    reverb = source.gameObject.AddComponent<AudioReverbFilter>();
                if (reverb != null)
                {
                    reverb.enabled = zone.reverb != AudioReverbPreset.Off;
                    if (reverb.reverbPreset != zone.reverb) reverb.reverbPreset = zone.reverb;
                }
#endif
            }

            public void Tick(AudioZone zone, AudioZone.Layer layer, float gain, float dt, System.Random random, bool audition)
            {
                if (layer == null || !layer.enabled || layer.clips.Length == 0)
                {
                    Stop();
                    return;
                }
                bool spatial = layer.spatial && !audition;
#if UNITY_EDITOR
                if (source != null && (mode != layer.playback || last == null || Array.IndexOf(layer.clips, last) < 0)) Stop();
#endif
                if (source == null)
                {
                    if (!HasClip(layer)) return;
                    Create(zone);
                    mode = layer.playback;
                    Configure(zone, layer, spatial);
                }
#if UNITY_EDITOR
                else if (!Application.isPlaying) Configure(zone, layer, spatial);
#endif
                if (spatial) source.transform.position = layer.anchor != null ? layer.anchor.position : zone.WorldCenter;
                source.volume = gain * layer.volume;
                if (Playing || (started && mode == AudioZone.Playback.OnEnter)) return;
                if (started && last != null && last.loadState == AudioDataLoadState.Loading) return;
                if (started && mode == AudioZone.Playback.Random)
                {
                    if (!waiting)
                    {
                        delay = Mathf.Lerp(layer.interval.x, layer.interval.y, (float)random.NextDouble());
                        waiting = true;
                    }
                    delay -= dt;
                    if (delay > 0) return;
                }
                last = layer.Choose(last, random);
                if (last == null) return;
                waiting = false;
                source.clip = last;
                source.pitch = Mathf.Lerp(layer.pitch.x, layer.pitch.y, (float)random.NextDouble());
                source.loop = mode == AudioZone.Playback.Loop;
                source.Play();
                started = true;
            }

            private static bool HasClip(AudioZone.Layer layer)
            {
                foreach (AudioClip clip in layer.clips) if (clip != null) return true;
                return false;
            }

            public void Stop()
            {
                started = waiting = false;
                if (source == null) return;
                source.Stop();
                if (Application.isPlaying) UnityEngine.Object.Destroy(source.gameObject);
                else UnityEngine.Object.DestroyImmediate(source.gameObject);
                source = null;
            }
        }

        private readonly System.Random random = new System.Random();
        private readonly List<Track> tracks = new List<Track>();
        public IReadOnlyList<Track> Tracks => tracks;
        public int PlayingCount { get; private set; }
        public bool HasSolo { get; private set; }

        public void Add(AudioZone zone)
        {
            foreach (Track track in tracks) if (track.Zone == zone) return;
            tracks.Add(new Track(zone));
        }

        public void Tick(Vector3 listener, float dt, float ambient, int auditionLayer = -1)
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
                    tracks.RemoveAt(i);
                    continue;
                }
                if (!zone.isActiveAndEnabled) { track.Stop(); continue; }
                if (track.Solo && !track.Mute) HasSolo = true;
                float weight = auditionLayer >= 0 ? 1 : zone.Weight(listener);
                float fade = weight > track.Envelope ? zone.fadeIn : zone.fadeOut;
                track.Envelope = fade <= 0 || auditionLayer >= 0 ? weight :
                    Mathf.MoveTowards(track.Envelope, weight, dt / fade);
            }

            foreach (Track track in tracks)
            {
                AudioZone zone = track.Zone;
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
                for (int i = 0; i < zone.layers.Length; i++)
                {
                    if (i == track.Voices.Count) track.Voices.Add(new Voice());
                    Voice voice = track.Voices[i];
                    if (auditionLayer >= 0 && auditionLayer != i) { voice.Stop(); continue; }
                    voice.Tick(zone, zone.layers[i], track.Gain, dt, random, auditionLayer >= 0);
                    if (voice.Playing) PlayingCount++;
                }
            }
        }

        public void StopPlayback()
        {
            foreach (Track track in tracks) track.Stop();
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
