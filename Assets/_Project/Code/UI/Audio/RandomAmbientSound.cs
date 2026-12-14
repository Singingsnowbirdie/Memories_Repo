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
        [SerializeField, HideInInspector] private AudioSource source;
        [SerializeField, InspectorName("Источники звука (дочерние AudioSource)")] private AudioSource[] sources = new AudioSource[0];
        [SerializeField, InspectorName("Звуки (AudioClip, необязательно)")] private AudioClip[] clips = new AudioClip[0];
        [SerializeField, InspectorName("Пауза между звуками, секунды")] private Vector2 delayRange = new Vector2(5, 15);
        [SerializeField, InspectorName("Высота тона (Pitch)")] private Vector2 pitchRange = new Vector2(0.9f, 1.1f);
        [SerializeField, InspectorName("Множитель громкости")] private Vector2 volumeRange = new Vector2(0.85f, 1);

        private readonly HashSet<Collider> occupants = new HashSet<Collider>();
        private Coroutine playback;
        private AudioVolumeSettings settings;
        private IDisposable volumeSubscription;
        private readonly Dictionary<AudioSource, float> authoredVolumes = new Dictionary<AudioSource, float>();
        private readonly List<AudioSource> playableSources = new List<AudioSource>();
        private readonly List<AudioClip> playableClips = new List<AudioClip>();
        private AudioClip previousClip;
        private AudioSource activeSource;
        private AudioSource previousSource;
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
            ImportLegacySource();
            if (clips != null)
            {
                foreach (AudioClip clip in clips)
                    if (clip != null && !playableClips.Contains(clip)) playableClips.Add(clip);
            }
            foreach (AudioSource candidate in sources)
            {
                if (candidate == null || candidate.transform == transform || !candidate.transform.IsChildOf(transform))
                {
                    Debug.LogError("RandomAmbientSound: назначьте AudioSource на дочерних объектах.", this);
                    enabled = false;
                    return;
                }
            }
            foreach (AudioSource candidate in sources)
            {
                if (authoredVolumes.ContainsKey(candidate)) continue;
                authoredVolumes.Add(candidate, candidate.volume);
                candidate.loop = false;
                candidate.playOnAwake = false;
                candidate.ignoreListenerPause = false;
                candidate.Stop();
                candidate.gameObject.SetActive(false);
                if (playableClips.Count > 0 || candidate.clip != null) playableSources.Add(candidate);
            }
            ready = true;
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            SphereCollider trigger = GetComponent<SphereCollider>();
            if (trigger == null) trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            Vector3 center = sources.Length > 0 ? sources[0].transform.position : transform.position;
            trigger.center = transform.InverseTransformPoint(center);
            float radius = 0;
            foreach (AudioSource candidate in sources)
                radius = Mathf.Max(radius, Vector3.Distance(center, candidate.transform.position) + candidate.maxDistance);
            Vector3 scale = transform.lossyScale;
            float largestScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            trigger.radius = radius / Mathf.Max(largestScale, 0.0001f);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!isActiveAndEnabled || other.GetComponentInParent<PlayerMotor>() == null) return;
            PruneOccupants();
            if (!occupants.Add(other) || occupants.Count != 1 || playback != null) return;
            if (playableSources.Count > 0) playback = StartCoroutine(RepeatCalls());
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
                int previousIndex = playableSources.IndexOf(previousSource);
                int index = previousIndex >= 0 && playableSources.Count > 1
                    ? UnityEngine.Random.Range(0, playableSources.Count - 1)
                    : UnityEngine.Random.Range(0, playableSources.Count);
                if (previousIndex >= 0 && playableSources.Count > 1 && index >= previousIndex) index++;
                activeSource = playableSources[index];
                previousSource = activeSource;
                if (playableClips.Count > 0)
                {
                    int previousClipIndex = playableClips.IndexOf(previousClip);
                    int clipIndex = previousClipIndex >= 0 && playableClips.Count > 1
                        ? UnityEngine.Random.Range(0, playableClips.Count - 1)
                        : UnityEngine.Random.Range(0, playableClips.Count);
                    if (previousClipIndex >= 0 && playableClips.Count > 1 && clipIndex >= previousClipIndex) clipIndex++;
                    activeSource.clip = playableClips[clipIndex];
                    previousClip = activeSource.clip;
                }
                activeSource.pitch = UnityEngine.Random.Range(pitchRange.x, pitchRange.y);
                callVolume = authoredVolumes[activeSource] * UnityEngine.Random.Range(volumeRange.x, volumeRange.y);
                ApplyVolume();
                activeSource.gameObject.SetActive(true);
                activeSource.Play();
                yield return null;
                while (activeSource.isPlaying || AudioListener.pause)
                {
                    PruneOccupants();
                    if (occupants.Count == 0) break;
                    yield return null;
                }
                activeSource.Stop();
                activeSource.gameObject.SetActive(false);
                activeSource = null;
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
            if (ready && activeSource != null) activeSource.volume = callVolume * (settings?.Gain(AudioChannel.Sounds) ?? 1);
        }

        private void PruneOccupants() => occupants.RemoveWhere(item => item == null || !item.enabled || !item.gameObject.activeInHierarchy);

        private void StopPlayback()
        {
            if (playback != null) StopCoroutine(playback);
            playback = null;
            if (activeSource == null) return;
            activeSource.Stop();
            activeSource.gameObject.SetActive(false);
            activeSource = null;
        }

        private void OnDisable() { StopPlayback(); occupants.Clear(); }
        private void OnDestroy() => volumeSubscription?.Dispose();

        private void OnValidate()
        {
            ImportLegacySource();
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

        private void ImportLegacySource()
        {
            if (sources == null) sources = new AudioSource[0];
            if (sources.Length == 0 && source != null) sources = new[] { source };
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1, 0.75f, 0.2f);
            if (sources != null && sources.Length > 0)
            {
                foreach (AudioSource candidate in sources)
                    if (candidate != null) Gizmos.DrawWireSphere(candidate.transform.position, candidate.maxDistance);
            }
            else if (source != null) Gizmos.DrawWireSphere(source.transform.position, source.maxDistance);
        }
    }
}