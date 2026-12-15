using System;
using System.Collections;
using System.Collections.Generic;
using Memories.Gameplay.Player;
using R3;
using UnityEngine;

namespace Memories.Gameplay.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody), typeof(AudioSource))]
    public sealed class RandomAmbientSound : MonoBehaviour
    {
        private AudioSource source;
        [SerializeField, InspectorName("Звуки (AudioClip, необязательно)")] private AudioClip[] clips = new AudioClip[0];
        [SerializeField, InspectorName("Без паузы")] private bool withoutPause;
        [SerializeField, InspectorName("Пауза между звуками, секунды")] private Vector2 delayRange = new Vector2(5, 15);
        [SerializeField, InspectorName("Высота тона (Pitch)")] private Vector2 pitchRange = new Vector2(0.9f, 1.1f);
        [SerializeField, InspectorName("Множитель громкости")] private Vector2 volumeRange = new Vector2(0.85f, 1);

        private readonly HashSet<Collider> occupants = new HashSet<Collider>();
        private Coroutine playback;
        private AudioVolumeSettings settings;
        private IDisposable volumeSubscription;
        private float authoredVolume;
        private readonly List<AudioClip> playableClips = new List<AudioClip>();
        private AudioClip previousClip;
        private AudioSource activeSource;
        private float callVolume;
        private bool ready;

        public AudioClip ChooseClip(AudioClip previous, AudioClip fallback)
        {
            List<AudioClip> choices = new List<AudioClip>();
            if (clips != null)
                foreach (AudioClip clip in clips)
                    if (clip != null && !choices.Contains(clip)) choices.Add(clip);
            if (choices.Count == 0) return fallback;
            if (choices.Count > 1) choices.Remove(previous);
            return choices[UnityEngine.Random.Range(0, choices.Count)];
        }

        public float ChoosePitch() => UnityEngine.Random.Range(pitchRange.x, pitchRange.y);
        public float ChooseVolumeMultiplier() => UnityEngine.Random.Range(volumeRange.x, volumeRange.y);
        public float ChooseDelay() => withoutPause ? 0f : UnityEngine.Random.Range(delayRange.x, delayRange.y);

        public void Initialize(AudioVolumeSettings audioSettings)
        {
            volumeSubscription?.Dispose();
            settings = audioSettings;
            volumeSubscription = settings.Changed.Subscribe(_ => ApplyVolume());
            ApplyVolume();
        }

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            if (source == null)
            {
                enabled = false;
                return;
            }
            if (clips != null)
            {
                foreach (AudioClip clip in clips)
                    if (clip != null && !playableClips.Contains(clip)) playableClips.Add(clip);
            }
            authoredVolume = source.volume;
            source.loop = false;
            source.playOnAwake = false;
            source.ignoreListenerPause = false;
            source.Stop();
            ready = true;
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            SphereCollider trigger = GetComponent<SphereCollider>();
            if (trigger == null) trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = Vector3.zero;
            float radius = source.maxDistance;
            Vector3 scale = transform.lossyScale;
            float largestScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            trigger.radius = radius / Mathf.Max(largestScale, 0.0001f);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!isActiveAndEnabled || other.GetComponentInParent<PlayerMotor>() == null) return;
            PruneOccupants();
            if (!occupants.Add(other) || occupants.Count != 1 || playback != null) return;
            if (playableClips.Count > 0 || source.clip != null) playback = StartCoroutine(RepeatCalls());
        }

        private void OnTriggerExit(Collider other)
        {
            if (!occupants.Remove(other)) return;
            PruneOccupants();
            if (occupants.Count == 0) StopPlayback();
        }

        private IEnumerator RepeatCalls()
        {
            // Only ambient audio scheduling; no gameplay progress is observed here.
            while (occupants.Count > 0)
            {
                while (AudioListener.pause && occupants.Count > 0)
                {
                    PruneOccupants();
                    yield return null;
                }
                if (occupants.Count == 0) break;
                activeSource = source;
                activeSource.clip = ChooseClip(previousClip, source.clip);
                previousClip = activeSource.clip;
                activeSource.pitch = ChoosePitch();
                callVolume = authoredVolume * ChooseVolumeMultiplier();
                ApplyVolume();
                activeSource.Play();
                yield return null;
                while (activeSource.isPlaying || AudioListener.pause)
                {
                    PruneOccupants();
                    if (occupants.Count == 0) break;
                    yield return null;
                }
                activeSource.Stop();
                activeSource = null;
                float remaining = ChooseDelay();
                while (remaining > 0 && occupants.Count > 0)
                {
                    yield return null;
                    PruneOccupants();
                    if (!AudioListener.pause) remaining -= Time.deltaTime;
                }
            }
            playback = null;
        }

        private void ApplyVolume()
        {
            if (ready && activeSource != null) activeSource.volume = callVolume * (settings?.Gain(AudioChannel.Ambient) ?? 1);
        }

        private void PruneOccupants() => occupants.RemoveWhere(item => item == null || !item.enabled || !item.gameObject.activeInHierarchy);

        private void StopPlayback()
        {
            if (playback != null) StopCoroutine(playback);
            playback = null;
            if (activeSource == null) return;
            activeSource.Stop();
            activeSource = null;
        }

        private void OnDisable() { StopPlayback(); occupants.Clear(); }
        private void OnDestroy() => volumeSubscription?.Dispose();

        private void OnValidate()
        {
            delayRange = ClampRange(delayRange, 0.05f, 86400);
            pitchRange = ClampRange(pitchRange, 0.01f, 3);
            volumeRange = ClampRange(volumeRange, 0, 1);
        }

        private static Vector2 ClampRange(Vector2 range, float minimum, float maximum)
        {
            float first = float.IsNaN(range.x) ? minimum : Mathf.Clamp(range.x, minimum, maximum);
            float second = float.IsNaN(range.y) ? minimum : Mathf.Clamp(range.y, minimum, maximum);
            return new Vector2(Mathf.Min(first, second), Mathf.Max(first, second));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1, 0.75f, 0.2f);
            AudioSource localSource = GetComponent<AudioSource>();
            if (localSource != null) Gizmos.DrawWireSphere(transform.position, localSource.maxDistance);
        }
    }
}
