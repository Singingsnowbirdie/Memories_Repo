using System;
using System.Collections;
using System.Collections.Generic;
using Memories.Gameplay.Player;
using R3;
using UnityEngine;

namespace Memories.Gameplay.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RandomAmbientSound : MonoBehaviour
    {
        [SerializeField, InspectorName("Источник звука (дочерний AudioSource)")] private AudioSource source;
        [SerializeField, InspectorName("Пауза между звуками, секунды")] private Vector2 delayRange = new Vector2(5, 15);
        [SerializeField, InspectorName("Высота тона (Pitch)")] private Vector2 pitchRange = new Vector2(0.9f, 1.1f);
        [SerializeField, InspectorName("Множитель громкости")] private Vector2 volumeRange = new Vector2(0.85f, 1);

        private readonly HashSet<Collider> occupants = new HashSet<Collider>();
        private Coroutine playback;
        private AudioVolumeSettings settings;
        private IDisposable volumeSubscription;
        private float authoredVolume;
        private float callVolume;
        private bool ready;

        public void Initialize(AudioVolumeSettings audioSettings)
        {
            volumeSubscription?.Dispose();
            settings = audioSettings;
            volumeSubscription = settings.Changed.Subscribe(_ => ApplyVolume());
            ApplyVolume();
        }

        private void Awake()
        {
            if (source == null || source.transform == transform || !source.transform.IsChildOf(transform))
            {
                Debug.LogError("RandomAmbientSound: назначьте AudioSource на дочернем объекте.", this);
                enabled = false;
                return;
            }
            authoredVolume = source.volume;
            ready = true;
            source.loop = false;
            source.playOnAwake = true;
            source.ignoreListenerPause = false;
            source.gameObject.SetActive(false);
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            SphereCollider trigger = GetComponent<SphereCollider>();
            if (trigger == null) trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.center = transform.InverseTransformPoint(source.transform.position);
            Vector3 scale = transform.lossyScale;
            float largestScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            trigger.radius = source.maxDistance / Mathf.Max(largestScale, 0.0001f);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!isActiveAndEnabled || other.GetComponentInParent<PlayerMotor>() == null) return;
            PruneOccupants();
            if (!occupants.Add(other) || occupants.Count != 1 || playback != null) return;
            if (source.clip != null) playback = StartCoroutine(RepeatCalls());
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
                source.pitch = UnityEngine.Random.Range(pitchRange.x, pitchRange.y);
                callVolume = authoredVolume * UnityEngine.Random.Range(volumeRange.x, volumeRange.y);
                ApplyVolume();
                source.gameObject.SetActive(true);
                yield return null;
                while (source.isPlaying || AudioListener.pause)
                {
                    PruneOccupants();
                    if (occupants.Count == 0) break;
                    yield return null;
                }
                source.Stop();
                source.gameObject.SetActive(false);
                float remaining = UnityEngine.Random.Range(delayRange.x, delayRange.y);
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
            if (ready && source != null) source.volume = callVolume * (settings?.Gain(AudioChannel.Sounds) ?? 1);
        }

        private void PruneOccupants() => occupants.RemoveWhere(item => item == null || !item.enabled || !item.gameObject.activeInHierarchy);

        private void StopPlayback()
        {
            if (playback != null) StopCoroutine(playback);
            playback = null;
            if (source == null || source.transform == transform) return;
            source.Stop();
            source.gameObject.SetActive(false);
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
            if (source == null) return;
            Gizmos.color = new Color(1, 0.75f, 0.2f);
            Gizmos.DrawWireSphere(source.transform.position, source.maxDistance);
        }
    }
}
