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
        private FootstepProfile surface;
        private AudioClip previous;
        private float distance;
        private int voice;

        public PlayerFootsteps(Transform parent, PlayerMovementSettings movement, AudioVolumeSettings settings)
        {
            this.movement = movement;
            for (int i = 0; i < voices.Length; i++)
            {
                GameObject root = new GameObject("Footstep voice " + i);
                root.transform.SetParent(parent, false);
                AudioSource source = root.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.mute = true; // Temporarily disable footstep sounds.
                source.loop = false;
                source.spatialBlend = 0;
                voices[i] = source;
                volumes[i] = root.AddComponent<AudioVolumeBinding>();
                volumes[i].Initialize(settings, AudioChannel.Sounds);
            }
        }

        public void ResetStride() { distance = 0; surface = null; }

        public void Moved(Vector3 delta, bool grounded, FootstepProfile profile, float deltaTime)
        {
            float travelled = new Vector2(delta.x, delta.z).magnitude;
            if (!grounded || profile == null || deltaTime <= 0 || travelled < .0001f
                || travelled > movement.RunSpeed * deltaTime * 1.5f + .1f)
            { ResetStride(); return; }
            if (surface != profile) { distance = 0; surface = profile; }
            float running = Mathf.InverseLerp(movement.WalkSpeed, movement.RunSpeed, travelled / deltaTime);
            float stride = Mathf.Max(.1f, Mathf.Lerp(profile.walkStepDistance, profile.runStepDistance, running));
            distance += travelled;
            if (distance < stride) return;
            distance %= stride;
            AudioClip clip = profile.ChooseClip(previous);
            if (clip == null) return;
            previous = clip;
            AudioSource source = voices[voice];
            source.Stop();
            source.clip = clip;
            source.pitch = Random.Range(profile.pitchRange.x, profile.pitchRange.y);
            volumes[voice].Volume = Random.Range(profile.volumeRange.x, profile.volumeRange.y);
            source.Play();
            voice = (voice + 1) % voices.Length;
        }
    }
}
