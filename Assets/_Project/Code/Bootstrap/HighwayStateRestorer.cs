using Memories.Gameplay.Interaction;
using Memories.Gameplay.Reactions;
using UnityEngine.SceneManagement;
using VContainer;

namespace Memories.Bootstrap
{
    // Однократное восстановление локации при загрузке; игровые переходы выполняются графами.
    internal static class HighwayStateRestorer
    {
        public static void RestoreLighting(Scene scene, CustomVariableStore variables)
        {
            // Restore completed presentation once; live lighting is invoked only by graph nodes.
            if (scene.path == TestLocationLauncher.HighwayPath)
            {
                var bindings = LocationBindings.For<HighwayBindings>(scene);
                bool complete = variables.Get(bindings.HighwayVariables, "lighting_complete");
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var group in root.GetComponentsInChildren<LightingGroup>(true))
                        group.RestoreBrightness(complete ? 1 : 0);
                var sky = UnityEngine.Object.FindFirstObjectByType<Memories.Gameplay.GhostCosmosSky>();
                if (sky != null)
                {
                    if (complete) sky.ShowImmediately();
                    else sky.Prepare();
                }
            }
        }
    }
}
