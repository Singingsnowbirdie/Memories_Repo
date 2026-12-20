using UnityEngine;

namespace Memories.Gameplay.UI
{
    [DisallowMultipleComponent]
    public sealed class GeometryVariantView : MonoBehaviour
    {
        [SerializeField] private GameObject originalObject;
        [SerializeField] private GameObject simplifiedObject;

        private void OnEnable() => Apply(DisplaySettings.SavedSimpleGeometry);

        public void Apply(bool simple)
        {
            if (simplifiedObject == null || !simplifiedObject.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                simple = false;

            if (originalObject != null) originalObject.SetActive(!simple);
            if (simplifiedObject != null) simplifiedObject.SetActive(simple);
        }
    }
}
