using UnityEngine;

namespace Memories.Gameplay.UI
{
    [DisallowMultipleComponent]
    public sealed class GeometryVariantView : MonoBehaviour
    {
        [SerializeField] private MeshRenderer[] original;
        [SerializeField] private MeshRenderer simplified;

        private void OnEnable() => Apply(DisplaySettings.SavedSimpleGeometry);

        public void Apply(bool simple)
        {
            if (simplified == null || !simplified.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                simple = false;

            foreach (MeshRenderer section in original)
                if (section != null) section.enabled = !simple;
            if (simplified != null) simplified.enabled = simple;
        }
    }
}
