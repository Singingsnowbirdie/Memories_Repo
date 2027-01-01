using UnityEngine;

namespace Memories.Gameplay
{
    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Memories/LocalMistVolume")]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class LocalMistVolume : MonoBehaviour
    {
        [SerializeField, ColorUsage(false)] private Color tint = new Color(0.34f, 0.43f, 0.55f);
        [SerializeField, Range(0, 50)] private float density = 6;
        [SerializeField, Range(0, 100)] private float opacity = 12;
        [SerializeField, Range(0, 100)] private float variation = 100;
        [SerializeField, Range(0, 35)] private float margin = 16;
        [SerializeField, Range(1, 100)] private float softenX = 100;
        [SerializeField, Range(1, 100)] private float softenY = 44;
        [SerializeField, Range(1, 100)] private float softenZ = 24;
        [SerializeField, Range(0, 360)] private float direction = 67.0679f;
        [SerializeField, Min(0)] private float speed = 0.14115594f;
        [SerializeField, Range(0, 100)] private float scattering = 25;
        [SerializeField] private bool followSky;
        [SerializeField] private bool distanceFade;
        [SerializeField, Min(0)] private float startDistance;
        [SerializeField, Min(0)] private float fadeDistance = 40;
        [SerializeField] private bool limitView;
        [SerializeField] private bool bothDirections = true;
        [SerializeField, Range(0, 89)] private float fullAngle = 8.109614f;
        [SerializeField, Range(1, 90)] private float endAngle = 24.49465f;

        private MaterialPropertyBlock properties;

        private void OnEnable() => Apply();

        private void OnDisable()
        {
            if (properties != null && TryGetComponent(out MeshRenderer mesh)) mesh.forceRenderingOff = true;
        }

        private void OnDestroy()
        {
            if (properties == null || !TryGetComponent(out MeshRenderer mesh)) return;
            mesh.forceRenderingOff = false;
            mesh.SetPropertyBlock(null);
        }

#if UNITY_EDITOR
        private void Reset()
        {
            MeshFilter filter = GetComponent<MeshFilter>();
            MeshRenderer mesh = GetComponent<MeshRenderer>();
            if (filter.sharedMesh != null || mesh.sharedMaterial != null) return;

            string path = UnityEditor.AssetDatabase.GUIDToAssetPath("78872770e72049b384af058096ea7879");
            mesh.sharedMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
            filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            mesh.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mesh.receiveShadows = false;
            mesh.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mesh.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            mesh.allowOcclusionWhenDynamic = false;
            if (isActiveAndEnabled) Apply();
        }

        private void OnValidate()
        {
            endAngle = Mathf.Max(fullAngle + 0.1f, endAngle);
            UnityEditor.EditorApplication.delayCall -= Refresh;
            UnityEditor.EditorApplication.delayCall += Refresh;
        }

        private void Refresh()
        {
            if (this != null && isActiveAndEnabled) Apply();
        }
#endif

        private void Apply()
        {
            MeshRenderer mesh = GetComponent<MeshRenderer>();
            if (mesh.sharedMaterial == null || mesh.sharedMaterial.shader.name != "Memories/LocalMist") return;
            mesh.forceRenderingOff = false;
            properties ??= new MaterialPropertyBlock();
            mesh.GetPropertyBlock(properties);
            properties.SetColor("_Tint", tint);
            properties.SetFloat("_Density", density * 0.001f);
            properties.SetFloat("_MaxOpacity", opacity * 0.01f);
            properties.SetFloat("_Variation", variation * 0.01f);
            properties.SetFloat("_ClearMargin", margin * 0.01f);
            properties.SetVector("_Softness", new Vector4(softenX, softenY, softenZ, 0) * 0.01f);
            float radians = direction * Mathf.Deg2Rad;
            properties.SetVector("_Wind", new Vector4(Mathf.Sin(radians), Mathf.Cos(radians), 0, 0) * speed);
            properties.SetFloat("_Lighting", scattering * 0.01f);
            properties.SetFloat("_FollowSky", followSky ? 1f : 0f);
            properties.SetFloat("_DistantStart", distanceFade ? startDistance : 0f);
            properties.SetFloat("_FadeDistance", distanceFade ? fadeDistance : 0f);
            properties.SetVector("_ViewCone", new Vector4(limitView ? 1f : 0f, bothDirections ? 1f : 0f,
                Mathf.Cos(endAngle * Mathf.Deg2Rad), Mathf.Cos(fullAngle * Mathf.Deg2Rad)));
            mesh.SetPropertyBlock(properties);
        }
    }
}
