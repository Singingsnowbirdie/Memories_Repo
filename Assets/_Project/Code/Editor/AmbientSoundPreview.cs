using System.Collections.Generic;
using Memories.Gameplay.UI;
using UnityEditor;
using UnityEngine;

namespace Memories.Editor
{
    // Temporary audio-only objects: no scene scripts or gameplay reactions are run.
    internal sealed class AmbientSoundPreview
    {
        private sealed class Voice
        {
            public AudioSource Original;
            public AudioSource Copy;
            public RandomAmbientSound Randomizer;
            public AudioClip Previous;
            public bool Inside;
            public bool Waiting;
            public double Next;
            public double Started;
        }

        private readonly List<Voice> voices = new List<Voice>();
        public int Count => voices.Count;

        public void Start(AudioZoneMix zones)
        {
            Stop();
            foreach (AudioSource original in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (!original.isActiveAndEnabled || !original.gameObject.scene.IsValid()) continue;
                RandomAmbientSound randomizer = original.GetComponent<RandomAmbientSound>();
                if (randomizer != null && !randomizer.isActiveAndEnabled) continue;
                if (randomizer == null && (!original.playOnAwake || original.clip == null)) continue;
                GameObject temporary = new GameObject("Ambient preview: " + original.name);
                temporary.hideFlags = HideFlags.HideAndDontSave;
                AudioSource copy = temporary.AddComponent<AudioSource>();
                EditorUtility.CopySerialized(original, copy);
                copy.playOnAwake = false;
                copy.velocityUpdateMode = AudioVelocityUpdateMode.Dynamic;
                foreach (Behaviour component in original.GetComponents<Behaviour>())
                {
                    if (!(component is AudioLowPassFilter || component is AudioHighPassFilter ||
                          component is AudioChorusFilter || component is AudioDistortionFilter ||
                          component is AudioEchoFilter || component is AudioReverbFilter)) continue;
                    Component filter = temporary.AddComponent(component.GetType());
                    EditorUtility.CopySerialized(component, filter);
                }
                zones.RegisterSource(copy);
                voices.Add(new Voice { Original = original, Copy = copy, Randomizer = randomizer });
            }
        }

        public void Tick(Vector3 listener, bool soloZone)
        {
            foreach (Voice voice in voices)
            {
                if (voice.Copy == null) continue;
                voice.Copy.mute = soloZone || (voice.Original != null && voice.Original.mute);
                if (voice.Original == null || !voice.Original.isActiveAndEnabled ||
                    (voice.Randomizer != null && !voice.Randomizer.isActiveAndEnabled))
                {
                    voice.Copy.Stop();
                    voice.Inside = false;
                    continue;
                }
                voice.Copy.transform.SetPositionAndRotation(voice.Original.transform.position, voice.Original.transform.rotation);
                bool inside = voice.Randomizer == null || Vector3.Distance(listener, voice.Original.transform.position) <= voice.Original.maxDistance;
                if (!inside)
                {
                    voice.Copy.Stop();
                    voice.Inside = false;
                    continue;
                }
                if (!voice.Inside)
                {
                    voice.Inside = true;
                    voice.Waiting = false;
                    Play(voice);
                }
                else if (voice.Randomizer != null && !voice.Copy.isPlaying &&
                         EditorApplication.timeSinceStartup - voice.Started > 0.1 &&
                         (voice.Copy.clip == null || voice.Copy.clip.loadState != AudioDataLoadState.Loading))
                {
                    if (!voice.Waiting)
                    {
                        voice.Next = EditorApplication.timeSinceStartup + voice.Randomizer.ChooseDelay();
                        voice.Waiting = true;
                    }
                    if (EditorApplication.timeSinceStartup >= voice.Next)
                    {
                        voice.Waiting = false;
                        Play(voice);
                    }
                }
            }
        }

        private static void Play(Voice voice)
        {
            AudioSource copy = voice.Copy;
            if (voice.Randomizer != null)
            {
                copy.loop = false;
                copy.clip = voice.Randomizer.ChooseClip(voice.Previous, voice.Original.clip);
                voice.Previous = copy.clip;
                copy.pitch = voice.Randomizer.ChoosePitch();
                copy.volume = voice.Original.volume * voice.Randomizer.ChooseVolumeMultiplier();
            }
            if (copy.clip != null) copy.Play();
            voice.Started = EditorApplication.timeSinceStartup;
        }

        public void Stop()
        {
            foreach (Voice voice in voices)
                if (voice.Copy != null) Object.DestroyImmediate(voice.Copy.gameObject);
            voices.Clear();
        }
    }
}
