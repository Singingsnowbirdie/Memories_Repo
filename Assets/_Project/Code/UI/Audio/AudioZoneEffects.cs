using System;
using System.Collections.Generic;
using UnityEngine;

namespace Memories.Gameplay.UI
{
    // У каждого типа фильтра свой приоритет. Разные фильтры соседних зон совместимы.
    internal sealed class AudioZoneEffects
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        private struct Selection
        {
            public AudioZone Echo, Low, High, Chorus, Reverb;

            public void Include(AudioZone zone)
            {
                if (zone.echo && Wins(zone, Echo)) Echo = zone;
                if (zone.lowPass && Wins(zone, Low)) Low = zone;
                if (zone.highPass && Wins(zone, High)) High = zone;
                if (zone.chorus && Wins(zone, Chorus)) Chorus = zone;
                if (zone.reverb != AudioReverbPreset.Off && Wins(zone, Reverb)) Reverb = zone;
            }

            private static bool Wins(AudioZone zone, AudioZone current) =>
                current == null || zone.priority > current.priority;

            public bool SameAs(Selection other) =>
                ReferenceEquals(Echo, other.Echo) && ReferenceEquals(Low, other.Low) &&
                ReferenceEquals(High, other.High) && ReferenceEquals(Chorus, other.Chorus) &&
                ReferenceEquals(Reverb, other.Reverb);
        }

        // Unity допускает только один фильтр каждого типа на объекте.
        // Сохраняем авторские параметры перед первым изменением, возвращаем при выходе.
        private sealed class Filter<T> where T : Behaviour
        {
            private T component;
            private bool owned, active, wasEnabled;
            private Action restore;

            public void Apply(GameObject target, AudioZone zone, Func<T, Action> capture, Action<T, AudioZone> configure)
            {
                if (zone == null) { Reset(); return; }
                if (component == null)
                {
                    owned = !target.TryGetComponent(out component);
                    if (owned) component = target.AddComponent<T>();
                    active = false;
                }
                if (!active && !owned)
                {
                    wasEnabled = component.enabled;
                    restore = capture(component);
                }
                active = true;
                configure(component, zone);
                component.enabled = true;
            }

            public void Reset()
            {
                if (active && component != null)
                {
                    restore?.Invoke();
                    component.enabled = !owned && wasEnabled;
                }
                restore = null;
                active = false;
            }

            public void Dispose()
            {
                Reset();
                if (!owned || component == null) return;
                if (Application.isPlaying) UnityEngine.Object.Destroy(component);
                else UnityEngine.Object.DestroyImmediate(component);
            }
        }

        private sealed class Output
        {
            public readonly AudioSource Source;
            private readonly Filter<AudioEchoFilter> echo = new Filter<AudioEchoFilter>();
            private readonly Filter<AudioLowPassFilter> low = new Filter<AudioLowPassFilter>();
            private readonly Filter<AudioHighPassFilter> high = new Filter<AudioHighPassFilter>();
            private readonly Filter<AudioChorusFilter> chorus = new Filter<AudioChorusFilter>();
            private readonly Filter<AudioReverbFilter> reverb = new Filter<AudioReverbFilter>();

            public Output(AudioSource source) => Source = source;

            public void Apply(Selection selection)
            {
                GameObject target = Source.gameObject;
                echo.Apply(target, selection.Echo, f =>
                {
                    float delay = f.delay, decay = f.decayRatio;
                    return () => { f.delay = delay; f.decayRatio = decay; };
                }, (f, z) => { f.delay = z.echoDelay; f.decayRatio = z.echoDecay; });
                low.Apply(target, selection.Low, f =>
                {
                    AnimationCurve curve = f.customCutoffCurve;
                    float cutoff = f.cutoffFrequency;
                    return () =>
                    {
                        f.cutoffFrequency = cutoff;
                        if (curve != null && curve.length > 1) f.customCutoffCurve = curve;
                    };
                }, (f, z) => f.cutoffFrequency = z.cutoff);
                high.Apply(target, selection.High, f =>
                {
                    float cutoff = f.cutoffFrequency;
                    return () => f.cutoffFrequency = cutoff;
                }, (f, z) => f.cutoffFrequency = z.highPassCutoff);
                chorus.Apply(target, selection.Chorus, f =>
                {
                    float dry = f.dryMix, a = f.wetMix1, b = f.wetMix2, c = f.wetMix3;
                    float delay = f.delay, rate = f.rate, depth = f.depth;
                    return () =>
                    {
                        f.dryMix = dry; f.wetMix1 = a; f.wetMix2 = b; f.wetMix3 = c;
                        f.delay = delay; f.rate = rate; f.depth = depth;
                    };
                }, (f, z) =>
                {
                    f.dryMix = z.chorusDryMix; f.wetMix1 = z.chorusWetMix1;
                    f.wetMix2 = z.chorusWetMix2; f.wetMix3 = z.chorusWetMix3;
                    f.delay = z.chorusDelay; f.rate = z.chorusRate; f.depth = z.chorusDepth;
                });
                reverb.Apply(target, selection.Reverb, CaptureReverb,
                    (f, z) => { if (f.reverbPreset != z.reverb) f.reverbPreset = z.reverb; });
            }

            private static Action CaptureReverb(AudioReverbFilter f)
            {
                AudioReverbPreset preset = f.reverbPreset;
                if (preset != AudioReverbPreset.User) return () => f.reverbPreset = preset;
                float dry = f.dryLevel, room = f.room, hf = f.roomHF, lf = f.roomLF;
                float decay = f.decayTime, ratio = f.decayHFRatio, reflections = f.reflectionsLevel;
                float delay = f.reflectionsDelay, level = f.reverbLevel, reverbDelay = f.reverbDelay;
                float high = f.hfReference, low = f.lfReference, diffusion = f.diffusion, density = f.density;
                return () =>
                {
                    f.reverbPreset = preset;
                    f.dryLevel = dry; f.room = room; f.roomHF = hf; f.roomLF = lf;
                    f.decayTime = decay; f.decayHFRatio = ratio; f.reflectionsLevel = reflections;
                    f.reflectionsDelay = delay; f.reverbLevel = level; f.reverbDelay = reverbDelay;
                    f.hfReference = high; f.lfReference = low; f.diffusion = diffusion; f.density = density;
                };
            }

            public void Dispose()
            {
                echo.Dispose(); low.Dispose(); high.Dispose(); chorus.Dispose(); reverb.Dispose();
            }
        }

        private Selection current;
        private readonly List<Output> outputs = new List<Output>();
#endif

        public void Register(AudioSource source)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            if (source == null || source.bypassEffects || source.GetComponent<AudioListener>() != null ||
                (source.outputAudioMixerGroup != null && source.outputAudioMixerGroup.name == "Music")) return;
            foreach (Output existing in outputs)
                if (existing.Source != null && existing.Source.gameObject == source.gameObject) return;
            Output output = new Output(source);
            outputs.Add(output);
            output.Apply(current);
#endif
        }

        public void Update(List<AudioZoneMix.Track> tracks, bool solo)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            Selection next = default;
            int minimum = int.MinValue;
            foreach (AudioZoneMix.Track track in tracks)
                if (track.Inside && !track.Mute && (!solo || track.Solo) && track.Zone.blend == AudioZone.Blend.Replace)
                    minimum = Mathf.Max(minimum, track.Zone.priority);
            foreach (AudioZoneMix.Track track in tracks)
                if (track.Inside && !track.Mute && (!solo || track.Solo) && track.Zone.priority >= minimum)
                    next.Include(track.Zone);
            bool changed = !current.SameAs(next) || !Application.isPlaying;
            current = next;
            for (int i = outputs.Count - 1; i >= 0; i--)
            {
                Output output = outputs[i];
                if (output.Source == null) { outputs.RemoveAt(i); continue; }
                if (changed) output.Apply(current);
            }
#endif
        }

        public void Clear()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            foreach (Output output in outputs) output.Dispose();
            outputs.Clear();
            current = default;
#endif
        }
    }
}
