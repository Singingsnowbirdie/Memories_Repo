using UnityEngine;

namespace Memories.Gameplay.UI
{
    // Каждый слой воспроизводится на собственном временном объекте.
    internal static class AudioZoneEffects
    {
        public static float Apply(GameObject emitter, AudioZone zone)
        {
            float tail = 0;
#if !UNITY_WEBGL || UNITY_EDITOR
            if (SetEnabled(emitter, zone.echo, out AudioEchoFilter echo))
            {
                echo.delay = zone.echoDelay;
                echo.decayRatio = zone.echoDecay;
                echo.dryMix = zone.echoDryMix;
                echo.wetMix = zone.echoWetMix;
                // Первый повтор слышен даже при нулевой обратной связи.
                // Считаем повторы до -60 дБ, ограничивая незатухающее эхо.
                float repeats = echo.decayRatio >= 1 ? float.PositiveInfinity :
                    Mathf.Max(1, Mathf.Ceil(Mathf.Log(0.001f) / Mathf.Log(Mathf.Max(0.001f, echo.decayRatio))));
                tail = Mathf.Min(30f, echo.delay * 0.001f * repeats);
            }
            if (SetEnabled(emitter, zone.lowPass, out AudioLowPassFilter low))
                low.cutoffFrequency = zone.cutoff;
            if (SetEnabled(emitter, zone.highPass, out AudioHighPassFilter high))
                high.cutoffFrequency = zone.highPassCutoff;
            if (SetEnabled(emitter, zone.chorus, out AudioChorusFilter chorus))
            {
                chorus.dryMix = zone.chorusDryMix;
                chorus.wetMix1 = zone.chorusWetMix1;
                chorus.wetMix2 = zone.chorusWetMix2;
                chorus.wetMix3 = zone.chorusWetMix3;
                chorus.delay = zone.chorusDelay;
                chorus.rate = zone.chorusRate;
                chorus.depth = zone.chorusDepth;
            }
            if (SetEnabled(emitter, zone.reverb != AudioReverbPreset.Off, out AudioReverbFilter reverb))
            {
                if (reverb.reverbPreset != zone.reverb) reverb.reverbPreset = zone.reverb;
                if (zone.reverb == AudioReverbPreset.User)
                {
                    AudioZone.ReverbSettings settings = zone.customReverb;
                    reverb.dryLevel = settings.dryLevel;
                    reverb.room = settings.room;
                    reverb.roomHF = settings.roomHF;
                    reverb.roomLF = settings.roomLF;
                    reverb.decayTime = settings.decayTime;
                    reverb.decayHFRatio = settings.decayHFRatio;
                    reverb.reflectionsLevel = settings.reflectionsLevel;
                    reverb.reflectionsDelay = settings.reflectionsDelay;
                    reverb.reverbLevel = settings.reverbLevel;
                    reverb.reverbDelay = settings.reverbDelay;
                    reverb.hfReference = settings.hfReference;
                    reverb.lfReference = settings.lfReference;
                    reverb.diffusion = settings.diffusion;
                    reverb.density = settings.density;
                }
                // Реверберация обрабатывает и последний повтор эха.
                tail += reverb.reflectionsDelay + reverb.reverbDelay + reverb.decayTime * Mathf.Max(1, reverb.decayHFRatio);
            }
#endif
            return tail;
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private static bool SetEnabled<T>(GameObject emitter, bool enabled, out T filter) where T : Behaviour
        {
            if (!emitter.TryGetComponent(out filter))
            {
                if (!enabled) return false;
                filter = emitter.AddComponent<T>();
            }
            if (filter.enabled != enabled) filter.enabled = enabled;
            return enabled;
        }
#endif
    }
}
