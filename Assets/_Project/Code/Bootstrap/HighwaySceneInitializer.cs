using Memories.Gameplay.Reactions;

namespace Memories.Bootstrap
{
    // Однократное восстановление локации при загрузке; игровые переходы выполняются графами.
    internal static class HighwaySceneInitializer
    {
        public static void PrepareSky(HighwayBindings bindings, CustomVariableStore variables)
        {
            bool complete = variables.Get(bindings.HighwayVariables, "lighting_complete");
            Gameplay.GhostCosmosSky sky = UnityEngine.Object.FindFirstObjectByType<Memories.Gameplay.GhostCosmosSky>();
            if (sky != null)
            {
                if (complete) sky.ShowImmediately();
                else sky.Prepare();
            }
        }
    }
}
