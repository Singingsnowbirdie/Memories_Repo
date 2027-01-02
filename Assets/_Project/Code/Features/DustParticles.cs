using UnityEngine;
using UnityEngine.Rendering;

namespace Memories.Gameplay
{
    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Memories/DustParticles")]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class DustParticles : MonoBehaviour
    {
        [SerializeField, ColorUsage(false)] private Color tint = new Color(1f, 0.91f, 0.76f);
        [SerializeField, Range(0, 100)] private float opacity = 38;
        [SerializeField, Range(1, 12000)] private int count = 320;
        [SerializeField, Range(1, 25)] private float diameter = 8;
        [SerializeField, Range(0, 15)] private float speed = 3;
        [SerializeField, Range(0, 50)] private float drift = 12;
        [SerializeField, Range(1, 20)] private float distance = 6;
        [SerializeField, Range(0, 1)] private float minimumLight = 0.06f;
        [SerializeField] private int seed = 17;
        [SerializeField] private bool insideOnly = true;

        private Mesh particles;
        private int lastSeed;
        private MaterialPropertyBlock block;

        // Four vertices share a spawn point. The GPU expands and animates each quad.
        private void BuildMesh()
        {
            if (particles == null)
                particles = new Mesh { name = "DustParticles", hideFlags = HideFlags.HideAndDontSave };
            particles.Clear();
            lastSeed = seed;
            System.Random random = new System.Random(seed);
            Vector3[] positions = new Vector3[count * 4];
            Vector2[] corners = new Vector2[positions.Length];
            Vector2[] data = new Vector2[positions.Length];
            int[] indices = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                float x = ((float)random.NextDouble() - 0.5f);
                float y = ((float)random.NextDouble() - 0.5f);
                float z = (i + (float)random.NextDouble()) / count - 0.5f;
                Vector3 anchor = new Vector3(x, y, z);
                Vector2 variation = new Vector2((float)random.NextDouble() * 512, (float)random.NextDouble());
                int start = i * 4;
                for (int j = 0; j < 4; j++)
                {
                    positions[start + j] = anchor;
                    corners[start + j] = new Vector2((j & 1) == 0 ? -1 : 1, j < 2 ? -1 : 1);
                    data[start + j] = variation;
                }
                int k = i * 6;
                indices[k] = start;
                indices[k + 1] = indices[k + 3] = start + 1;
                indices[k + 2] = indices[k + 4] = start + 2;
                indices[k + 5] = start + 3;
            }
            particles.vertices = positions;
            particles.uv = corners;
            particles.uv2 = data;
            particles.triangles = indices;
            particles.bounds = new Bounds(Vector3.zero, Vector3.one);
            GetComponent<MeshFilter>().sharedMesh = particles;
        }

        private void OnEnable() => Apply();

        private void Apply()
        {
            MeshRenderer mesh = GetComponent<MeshRenderer>();
            if (mesh.sharedMaterial == null || mesh.sharedMaterial.shader.name != "Memories/DustParticles") return;
            if (particles == null || particles.vertexCount != count * 4 || seed != lastSeed) BuildMesh();
            block ??= new MaterialPropertyBlock();
            mesh.GetPropertyBlock(block);
            block.SetColor("_DustTint", tint);
            block.SetVector("_Appearance", new Vector4(opacity * 0.01f, diameter * 0.0005f, distance, minimumLight));
            block.SetVector("_Motion", new Vector4(speed * 0.01f, drift * 0.01f, insideOnly ? 1 : 0, 0));
            mesh.SetPropertyBlock(block);
        }

        private void OnDisable()
        {
            if (particles == null) return;
            if (TryGetComponent(out MeshFilter filter) && filter.sharedMesh == particles) filter.sharedMesh = null;
            if (Application.IsPlaying(gameObject)) Destroy(particles);
            else DestroyImmediate(particles);
            particles = null;
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Tools/Пыль в воздухе/Создать")]
        [UnityEditor.MenuItem("GameObject/Эффекты/Пыль в воздухе", false, 11)]
        private static void Create(UnityEditor.MenuCommand command)
        {
            GameObject go = new GameObject("Пыль в воздухе");
            GameObject parent = command.context as GameObject;
            UnityEditor.GameObjectUtility.SetParentAndAlign(go, parent);
            if (parent == null && UnityEditor.SceneView.lastActiveSceneView != null)
                go.transform.position = UnityEditor.SceneView.lastActiveSceneView.pivot;
            go.transform.localScale = new Vector3(5, 3, 5);
            go.AddComponent<DustParticles>();
            UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Создать пыль в воздухе");
            UnityEditor.Selection.activeGameObject = go;
        }

        private void Reset()
        {
            MeshRenderer mesh = GetComponent<MeshRenderer>();
            if (mesh.sharedMaterial != null || GetComponent<MeshFilter>().sharedMesh != null) return;
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath("5514abe299b04af3b50e221ecdb6479b");
            mesh.sharedMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
            mesh.shadowCastingMode = ShadowCastingMode.Off;
            mesh.receiveShadows = false;
            mesh.lightProbeUsage = LightProbeUsage.Off;
            mesh.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mesh.allowOcclusionWhenDynamic = false;
            if (isActiveAndEnabled) Apply();
        }

        private void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall -= Refresh;
            UnityEditor.EditorApplication.delayCall += Refresh;
        }

        private void Refresh()
        {
            if (this != null && isActiveAndEnabled) Apply();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.8f, 0.35f, 0.85f);
            Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
        }
#endif
    }
}
