using UnityEngine;

namespace Memories.Gameplay.Player
{
    public enum FootstepSurfaceKind { Asphalt, Carpet, Grass, Metal, Shoulder, Wood }

    [DisallowMultipleComponent]
    public sealed class FootstepSurface : MonoBehaviour
    {
        public FootstepSurfaceKind kind;
    }
}
