using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memories.Gameplay
{
    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Memories/Ветер локации")]
    public sealed class LocationWind : MonoBehaviour
    {
        [SerializeField, InspectorName("Направление, °"), Range(0, 360)]
        [Tooltip("Куда дует ветер. 0° — вдоль +Z, 90° — вдоль +X.")]
        private float direction = 90f;
        [SerializeField, InspectorName("Сила ветра"), Min(0)] private float strength = 1f;
        [SerializeField, InspectorName("Скорость, м/с"), Min(0)] private float speed = 4f;
        [Header("Порывы • X — минимум, Y — максимум")]
        [SerializeField, InspectorName("Сила порывов")]
        [Tooltip("Добавка к силе ветра. Одинаковые значения задают постоянную силу порывов.")]
        private Vector2 gustStrength = new Vector2(0.2f, 0.6f);
        [SerializeField, InspectorName("Частота, Гц")]
        [Tooltip("0,2 Гц — один порыв за 5 секунд. Два нуля отключают порывы.")]
        private Vector2 gustFrequency = new Vector2(0.1f, 0.25f);

        private static readonly int Wind = Shader.PropertyToID("_LocationWind");
        private static readonly int Gusts = Shader.PropertyToID("_LocationGusts");
        private readonly List<Renderer> targets = new List<Renderer>();
        private bool dirty;
        private Vector3 Direction => Quaternion.Euler(0, direction, 0) * Vector3.forward;

        private void OnValidate()
        {
            gustStrength = Ordered(gustStrength);
            gustFrequency = Ordered(gustFrequency);
            dirty = true;
        }

        private static Vector2 Ordered(Vector2 range)
        {
            return new Vector2(Mathf.Max(0, Mathf.Min(range.x, range.y)), Mathf.Max(0, Mathf.Max(range.x, range.y)));
        }

        private void OnEnable()
        {
            dirty = true;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.hierarchyChanged += MarkDirty;
#endif
        }

#if UNITY_EDITOR
        private void MarkDirty()
        {
            if (!Application.isPlaying) dirty = true;
        }
#endif

        private void Update()
        {
            Scene scene = gameObject.scene;
            if (!dirty || !scene.isLoaded) return;
            dirty = false;
            Apply(Vector4.zero, Vector4.zero);
            targets.Clear();
            List<Renderer> renderers = new List<Renderer>();
            List<Material> materials = new List<Material>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                root.GetComponentsInChildren(true, renderers);
                foreach (Renderer target in renderers)
                {
                    if (!(target is MeshRenderer || target is SkinnedMeshRenderer)) continue;
                    target.GetSharedMaterials(materials);
                    foreach (Material material in materials)
                    {
                        if (material == null) continue;
                        string shaderName = material.shader.name;
                        if (shaderName != "Memories/Night Vegetation" && shaderName != "Memories/MistParticles") continue;
                        targets.Add(target);
                        break;
                    }
                }
            }
            Vector3 axis = Direction;
            Apply(new Vector4(axis.x, axis.z, strength, speed),
                new Vector4(gustStrength.x, gustStrength.y, gustFrequency.x, gustFrequency.y));
        }

        private void Apply(Vector4 wind, Vector4 gusts)
        {
            if (targets.Count == 0) return;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            foreach (Renderer target in targets)
            {
                if (target == null) continue;
                target.GetPropertyBlock(block);
                block.SetVector(Wind, wind);
                block.SetVector(Gusts, gusts);
                target.SetPropertyBlock(block);
            }
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.hierarchyChanged -= MarkDirty;
#endif
            Apply(Vector4.zero, Vector4.zero);
            targets.Clear();
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 start = transform.position;
            Vector3 end = start + Direction * 3f;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(start, end);
            Gizmos.DrawLine(end, end - Quaternion.Euler(0, 30, 0) * Direction * 0.7f);
            Gizmos.DrawLine(end, end - Quaternion.Euler(0, -30, 0) * Direction * 0.7f);
        }
    }
}
