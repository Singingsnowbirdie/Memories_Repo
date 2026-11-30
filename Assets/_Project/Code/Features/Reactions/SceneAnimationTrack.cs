using System;
using UnityEngine;

namespace Memories.Gameplay.Reactions
{
    [Serializable]
    public sealed class SceneAnimationTrack
    {
        public Transform target;
        public AnimationClip clip;
    }
}
