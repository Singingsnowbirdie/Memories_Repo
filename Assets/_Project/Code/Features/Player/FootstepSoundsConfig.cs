using UnityEngine;

namespace Memories.Gameplay.Player
{
    [CreateAssetMenu(menuName = "Memories/Audio/Footstep Sounds Config")]
    public sealed class FootstepSoundsConfig : ScriptableObject
    {
        [InspectorName("Асфальт")] public AudioClip asphalt;
        [Min(0f), InspectorName("Громкость асфальта (множитель)")] public float asphaltVolumeMultiplier = 1f;

        [InspectorName("Обочина"), Space] public AudioClip shoulder;
        [Min(0f), InspectorName("Громкость обочины (множитель)")] public float shoulderVolumeMultiplier = 1f;

        [InspectorName("Ковёр"), Space] public AudioClip carpet;
        [Min(0f), InspectorName("Громкость ковра (множитель)")] public float carpetVolumeMultiplier = 1f;

        [InspectorName("Трава"), Space] public AudioClip grass;
        [Min(0f), InspectorName("Громкость травы (множитель)")] public float grassVolumeMultiplier = 1f;

        [InspectorName("Металл"), Space] public AudioClip metal;
        [Min(0f), InspectorName("Громкость металла (множитель)")] public float metalVolumeMultiplier = 1f;

        [InspectorName("Дерево"), Space] public AudioClip wood;
        [Min(0f), InspectorName("Громкость дерева (множитель)")] public float woodVolumeMultiplier = 1f;

        [Space]
        [Min(.1f)] public float walkStepDistance = 1.8f;
        [Min(.1f)] public float runStepDistance = 2.3f;

        [Space]
        public Vector2 pitchRange = new Vector2(.94f, 1.06f);
        public Vector2 volumeRange = new Vector2(.65f, .8f);

        public float GetVolumeMultiplier(FootstepSurfaceKind kind) => kind switch
        {
            FootstepSurfaceKind.Asphalt => asphaltVolumeMultiplier,
            FootstepSurfaceKind.Shoulder => shoulderVolumeMultiplier,
            FootstepSurfaceKind.Carpet => carpetVolumeMultiplier,
            FootstepSurfaceKind.Grass => grassVolumeMultiplier,
            FootstepSurfaceKind.Metal => metalVolumeMultiplier,
            FootstepSurfaceKind.Wood => woodVolumeMultiplier,
            _ => 1f
        };

        public AudioClip GetClip(FootstepSurfaceKind kind) => kind switch
        {
            FootstepSurfaceKind.Asphalt => asphalt,
            FootstepSurfaceKind.Carpet => carpet,
            FootstepSurfaceKind.Grass => grass,
            FootstepSurfaceKind.Metal => metal,
            FootstepSurfaceKind.Shoulder => shoulder,
            FootstepSurfaceKind.Wood => wood,
            _ => null
        };
    }
}
