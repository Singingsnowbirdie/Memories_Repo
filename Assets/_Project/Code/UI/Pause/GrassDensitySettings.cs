using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memories.Gameplay.UI
{
    internal sealed class GrassDensitySettings : IDisposable
    {
        internal const string Key = "Memories.Options.GrassDensity";
        private readonly Dictionary<int, List<MeshRenderer>[]> scenes = new Dictionary<int, List<MeshRenderer>[]>();
        public int Percent { get; private set; }

        public GrassDensitySettings(int percent)
        {
            Percent = percent;
            SceneManager.sceneLoaded += OnLoaded;
            SceneManager.sceneUnloaded += OnUnloaded;
            ApplyLoadedScenes();
        }

        public void SetPercent(int percent)
        {
            if (Percent == percent) return;
            Percent = percent;
            ApplyLoadedScenes();
        }

        private void ApplyLoadedScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Apply(SceneManager.GetSceneAt(i));
        }

        private void OnLoaded(Scene scene, LoadSceneMode mode) => Apply(scene);
        private void OnUnloaded(Scene scene) => scenes.Remove(scene.handle);

        private void Apply(Scene scene)
        {
            if (!scene.isLoaded || !scene.path.StartsWith("Assets/_Project/Locations/", StringComparison.Ordinal)) return;
            if (!scenes.TryGetValue(scene.handle, out List<MeshRenderer>[] groups))
            {
                if (Percent == 100) return;
                groups = Collect(scene);
                scenes.Add(scene.handle, groups);
            }
            SetVisibleGroups(groups, Percent / 25);
        }

        private static void SetVisibleGroups(List<MeshRenderer>[] groups, int count)
        {
            for (int i = 0; i < groups.Length; i++)
            {
                bool hidden = i >= count;
                foreach (MeshRenderer renderer in groups[i])
                    if (renderer != null && renderer.forceRenderingOff != hidden)
                        renderer.forceRenderingOff = hidden;
            }
        }

        private static List<MeshRenderer>[] Collect(Scene scene)
        {
            List<MeshRenderer> renderers = new List<MeshRenderer>();
            Dictionary<Transform, List<MeshRenderer>> tufts = new Dictionary<Transform, List<MeshRenderer>>();
            List<(int cellX, int cellZ, float x, float z, int order, Transform tuft)> positions =
                new List<(int, int, float, float, int, Transform)>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                root.GetComponentsInChildren(true, renderers);
                foreach (MeshRenderer renderer in renderers)
                {
                    if (renderer.forceRenderingOff) continue;
                    Transform tuft = GrassRoot(renderer);
                    if (tuft == null) continue;
                    if (!tufts.TryGetValue(tuft, out List<MeshRenderer> parts))
                    {
                        parts = new List<MeshRenderer>(3);
                        tufts.Add(tuft, parts);
                        Vector3 p = tuft.localPosition;
                        positions.Add((Mathf.FloorToInt(p.x / 2f), Mathf.FloorToInt(p.z / 2f),
                            p.x, p.z, positions.Count, tuft));
                    }
                    parts.Add(renderer);
                }
            }

            // Spread each quarter across nearby tufts. Local coordinates survive scene alignment.
            positions.Sort();
            List<MeshRenderer>[] groups = new List<MeshRenderer>[4];
            for (int i = 0; i < groups.Length; i++) groups[i] = new List<MeshRenderer>();
            for (int i = 0; i < positions.Count; i++)
                groups[i % 4].AddRange(tufts[positions[i].tuft]);
            return groups;
        }

        private static Transform GrassRoot(MeshRenderer renderer)
        {
            string name = renderer.name;
            // Some park roots are named Instance-..., but the LOD children retain their prefab names.
            if (name.StartsWith("PT_Grass_", StringComparison.Ordinal) && name.Contains("_LOD"))
                return renderer.transform.parent;
            int suffix = name.IndexOf(" (", StringComparison.Ordinal);
            if (suffix >= 0) name = name.Substring(0, suffix);
            switch (name)
            {
                case "Grass_14": case "Grass_31": case "Grass_32": case "Grass_34":
                case "Grass_35": case "Grass_36": case "Grass_37": case "Grass_38":
                case "Grass_39": case "Grass_41": case "Grass 1": case "Grass3D_02":
                case "Grass_free_01_Prefab": case "grass Variant":
                case "SM_Gen_Env_Grass_01": case "SM_Gen_Env_Grass_02": case "SM_Gen_Env_Grass_03":
                case "SM_Gen_Env_Grass_04": case "SM_Gen_Env_Grass_05": case "SM_Gen_Env_Grass_06":
                    return renderer.transform;
            }
            Transform parent = renderer.transform.parent;
            if (parent == null) return null;
            string parentName = parent.name;
            return parentName == "littleGrassL" || parentName == "grassL" ||
                parentName.StartsWith("grassL (", StringComparison.Ordinal) ? parent : null;
        }

        public void Dispose()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneUnloaded -= OnUnloaded;
            foreach (List<MeshRenderer>[] groups in scenes.Values) SetVisibleGroups(groups, 4);
            scenes.Clear();
        }
    }
}
