using UnityEngine;

namespace Memories.Gameplay.UI
{
    [DisallowMultipleComponent]
    public sealed class ParkPlatformView : MonoBehaviour
    {
        [SerializeField] private MeshRenderer[] original;
        [SerializeField] private MeshRenderer simplified;

        private void OnEnable() => Apply(DisplaySettings.SimpleParkPlatforms);

        public void Apply(bool simple)
        {
            if (simplified == null || simplified.GetComponent<MeshFilter>().sharedMesh == null)
                simple = false;

            foreach (MeshRenderer section in original)
                section.enabled = !simple;
            if (simplified != null) simplified.enabled = simple;
        }
    }
}
