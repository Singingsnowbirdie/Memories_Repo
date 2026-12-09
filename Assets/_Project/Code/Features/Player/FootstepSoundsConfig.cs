using UnityEngine;

namespace Memories.Gameplay.Player
{
    [CreateAssetMenu(menuName = "Memories/Audio/Footstep Sounds Config")]
    public sealed class FootstepSoundsConfig : ScriptableObject
    {
        [InspectorName("Асфальт")] public AudioClip asphalt;
        [InspectorName("Обочина")] public AudioClip shoulder;

        [InspectorName("Ковёр")] public AudioClip carpet;
        [InspectorName("Трава")] public AudioClip grass;
        [InspectorName("Металл")] public AudioClip metal;
        [InspectorName("Дерево")] public AudioClip wood;
        [Min(0f), InspectorName("Громкость дерева (множитель)")] public float woodVolumeMultiplier = 1.1f;
        [Min(.1f)] public float walkStepDistance = 1.8f;
        [Min(.1f)] public float runStepDistance = 2.3f;
        public Vector2 pitchRange = new Vector2(.94f, 1.06f);
        public Vector2 volumeRange = new Vector2(.65f, .8f);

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
