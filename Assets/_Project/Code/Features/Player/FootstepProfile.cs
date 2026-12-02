using UnityEngine;

namespace Memories.Gameplay.Player
{
    [CreateAssetMenu(menuName = "Memories/Audio/Footstep Profile")]
    public sealed class FootstepProfile : ScriptableObject
    {
        public AudioClip[] clips = new AudioClip[0];
        [Min(.1f)] public float walkStepDistance = 1.8f;
        [Min(.1f)] public float runStepDistance = 2.3f;
        public Vector2 pitchRange = new Vector2(.94f, 1.06f);
        public Vector2 volumeRange = new Vector2(.65f, .8f);

        public AudioClip ChooseClip(AudioClip previous)
        {
            // Reservoir sampling also handles duplicate references and empty slots.
            AudioClip selected = null;
            int candidates = 0;
            foreach (AudioClip clip in clips)
                if (clip != null && clip != previous && Random.Range(0, ++candidates) == 0)
                    selected = clip;
            return selected;
        }
    }
}
