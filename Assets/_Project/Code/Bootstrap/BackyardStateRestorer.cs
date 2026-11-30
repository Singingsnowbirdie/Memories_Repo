using Memories.Gameplay.Memories;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.Reactions;

namespace Memories.Bootstrap
{
    // Однократное восстановление локации при загрузке; игровые переходы выполняются графами.
    internal static class BackyardStateRestorer
    {
        // Настраивает вход и освещение перед восстановлением сохранения.
        public static void PrepareEntrance(BackyardBindings bindings, bool isCurrentLocation)
        {
            bindings.BackyardEntrance.enabled = !isCurrentLocation;
            if (isCurrentLocation)
                foreach (var group in bindings.BackyardEntranceLighting.GetComponentsInChildren<LightingGroup>(true))
                    group.RestoreBrightness(1);
        }

        // Однократно восстанавливает бейсбольную площадку после чекпоинта.
        public static void RestoreAfterCheckpoint(BackyardBindings bindings, CustomVariableStore variables,
            QuestInventory inventory, MemoryCollection memories)
        {
            // Однократное восстановление, включая старые сохранения без флага завершения игры.
            var bank = bindings.BackyardVariables;
            bool completed = variables.Get(bank, "baseball_game_completed") ||
                memories
                    .Contains("backyard_baseball_second_memory");
            if (completed)
            {
                variables.Set(bank, "baseball_game_completed", true);
                if (inventory.Contains(bindings.BaseballBat.Id)) inventory.TryConsume(bindings.BaseballBat);
            }
            bool ready = !completed && variables.Get(bank, "ben_received_cap") &&
                variables.Get(bank, "ben_received_baseball") && variables.Get(bank, "baseball_bat_found");
            bindings.IntactBaseballWindow.SetActive(!completed);
            bindings.BrokenBaseballWindow.SetActive(completed);
            if (completed) bindings.BenPitcher.SetActive(false);
            bindings.SeatedBen.SetActive(completed);
            // В старых снимках интерактивность этого объекта могла быть выключена.
            bindings.BaseballAreaReady.GetComponent<ReactionInteractable>().SetInteractionEnabled(true);
            bindings.BaseballAreaNormal.SetActive(!ready);
            bindings.BaseballAreaReady.SetActive(ready);
        }
    }
}
