using Memories.Gameplay.UI;
using UnityEngine;

namespace Memories.Gameplay.Player
{
    // Called by the motor after actual movement, independently of clip duration.
    public sealed class PlayerFootsteps
    {
        private readonly AudioSource[] voices = new AudioSource[8];
        private readonly AudioVolumeBinding[] volumes = new AudioVolumeBinding[8];
        private readonly PlayerMovementSettings movement;
        private readonly FootstepSoundsConfig sounds;
        private FootstepSurfaceKind? surface;
        private float distance;
        private int voice;

        public PlayerFootsteps(Transform parent, PlayerMovementSettings movement, AudioVolumeSettings settings, FootstepSoundsConfig sounds)
        {
            this.movement = movement;
            this.sounds = sounds;
            for (int i = 0; i < voices.Length; i++)
            {
                GameObject root = new GameObject("Footstep voice " + i);
                root.transform.SetParent(parent, false);
                AudioSource source = root.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0;
                voices[i] = source;
                volumes[i] = root.AddComponent<AudioVolumeBinding>();
                volumes[i].Initialize(settings, AudioChannel.Sounds);
            }
        }

        public void ResetStride() { distance = 0; surface = null; }

        public void Moved(Vector3 delta, bool grounded, FootstepSurfaceKind? kind, float deltaTime)
        {
            AudioClip clip = kind.HasValue ? sounds.GetClip(kind.Value) : null;
            float travelled = new Vector2(delta.x, delta.z).magnitude;
            if (!grounded || clip == null || deltaTime <= 0 || travelled < .0001f
                || travelled > movement.RunSpeed * deltaTime * 1.5f + .1f)
            { ResetStride(); return; }
            if (surface != kind) { distance = 0; surface = kind; }
            float running = Mathf.InverseLerp(movement.WalkSpeed, movement.RunSpeed, travelled / deltaTime);
            float stride = Mathf.Max(.1f, Mathf.Lerp(sounds.walkStepDistance, sounds.runStepDistance, running));
            distance += travelled;
            if (distance < stride) return;
            distance %= stride;
            AudioSource source = voices[voice];
            source.Stop();
            source.clip = clip;
            source.pitch = Random.Range(sounds.pitchRange.x, sounds.pitchRange.y);
            float volume = Random.Range(sounds.volumeRange.x, sounds.volumeRange.y);
            if (kind == FootstepSurfaceKind.Wood) volume *= sounds.woodVolumeMultiplier;
            volumes[voice].Volume = volume;
            source.Play();
            voice = (voice + 1) % voices.Length;
        }
    }
}
