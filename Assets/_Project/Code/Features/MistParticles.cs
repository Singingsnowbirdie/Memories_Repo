using UnityEngine;
using UnityEngine.Rendering;

namespace Memories.Gameplay
{
    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Memories/MistParticles")]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class MistParticles : MonoBehaviour
    {
        [Header("Клочья тумана")]
        [SerializeField, InspectorName("Цвет"), ColorUsage(false)] private Color tint = new Color(0.34f, 0.43f, 0.55f);
        [SerializeField, InspectorName("Непрозрачность, %"), Range(0, 100)] private float opacity = 8;
        [SerializeField, InspectorName("Количество"), Range(1, 256)] private int count = 16;
        [SerializeField, InspectorName("Ширина, м"), Min(0.1f)] private float width = 6;
        [SerializeField, InspectorName("Высота, м"), Min(0.1f)] private float height = 1.2f;
        [SerializeField, InspectorName("Время жизни, с"), Min(1)] private float lifetime = 14;
        [SerializeField, InspectorName("Мягкость у земли, м"), Min(0.01f)]
        [Tooltip("Расстояние, на котором частица растворяется у поверхности объекта.")]
        private float softness = 0.7f;
        [SerializeField, InspectorName("Зерно")] private int seed = 17;
        [Header("Движение и свет")]
        [SerializeField, InspectorName("Ветер локации")] private bool useWind = true;
        [SerializeField, InspectorName("Влияние ветра, %"), Range(0, 100)]
        [Tooltip("Доля скорости ветра локации. Для лёгкой дымки попробуйте 5–10 %.")]
        private float influence = 6;
        [SerializeField, InspectorName("Своя скорость, м/с"), Min(0)]
        [Tooltip("Используется, если ветер локации отключён или отсутствует.")]
        private float speed = 0.18f;
        [SerializeField, InspectorName("Своё направление, °"), Range(0, 360)]
        [Tooltip("При собственном движении 0° соответствует +Z, 90° соответствует +X.")]
        private float direction = 90;
        [SerializeField, InspectorName("Проявлять с небом")] private bool followSky;

        private Mesh particles;
        private int lastSeed;
        private MaterialPropertyBlock block;

        // Four vertices share a spawn point. The GPU expands and animates each quad.
        private void BuildMesh()
        {
            if (particles == null)
                particles = new Mesh { name = "MistParticles", hideFlags = HideFlags.HideAndDontSave };
            particles.Clear();
            lastSeed = seed;
            System.Random random = new System.Random(seed);
            Vector3[] positions = new Vector3[count * 4];
            Vector2[] corners = new Vector2[positions.Length];
            Vector2[] data = new Vector2[positions.Length];
            int[] indices = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                float x = ((float)random.NextDouble() - 0.5f) * 0.68f;
                float y = ((float)random.NextDouble() - 0.5f) * 0.36f;
                float z = (i + (float)random.NextDouble()) / count - 0.5f;
                Vector3 anchor = new Vector3(x, y, z);
                Vector2 variation = new Vector2((float)random.NextDouble() * 512, (i % 4) * 0.25f);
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
            if (mesh.sharedMaterial == null || mesh.sharedMaterial.shader.name != "Memories/MistParticles") return;
            if (particles == null || particles.vertexCount != count * 4 || seed != lastSeed) BuildMesh();
            block ??= new MaterialPropertyBlock();
            mesh.GetPropertyBlock(block);
            block.SetColor("_MistTint", tint);
            block.SetVector("_Appearance", new Vector4(opacity * 0.01f, followSky ? 1 : 0, 0, 0));
            block.SetVector("_SizeLife", new Vector4(width, height, lifetime, softness));
            float radians = direction * Mathf.Deg2Rad;
            block.SetVector("_Drift", new Vector4(Mathf.Sin(radians) * speed, Mathf.Cos(radians) * speed,
                useWind ? 1 : 0, influence * 0.01f));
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
        [UnityEditor.MenuItem("Tools/Туман на частицах/Создать")]
        [UnityEditor.MenuItem("GameObject/Эффекты/Туман на частицах", false, 11)]
        private static void Create(UnityEditor.MenuCommand command)
        {
            GameObject go = new GameObject("Туман на частицах");
            GameObject parent = command.context as GameObject;
            UnityEditor.GameObjectUtility.SetParentAndAlign(go, parent);
            if (parent == null && UnityEditor.SceneView.lastActiveSceneView != null)
                go.transform.position = UnityEditor.SceneView.lastActiveSceneView.pivot;
            go.transform.localScale = new Vector3(12, 3, 20);
            go.AddComponent<MistParticles>();
            UnityEditor.Undo.RegisterCreatedObjectUndo(go, "Создать туман на частицах");
            UnityEditor.Selection.activeGameObject = go;
        }

        private void Reset()
        {
            MeshRenderer mesh = GetComponent<MeshRenderer>();
            if (mesh.sharedMaterial != null || GetComponent<MeshFilter>().sharedMesh != null) return;
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath("508c8f594edd478691d59a4f5c637e18");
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
            Gizmos.color = new Color(0.45f, 0.85f, 1f, 0.85f);
            Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
        }
#endif
    }
}
