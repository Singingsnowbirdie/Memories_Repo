using Memories.Gameplay.Memories;
using Cysharp.Threading.Tasks;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.Reactions;

namespace Memories.Bootstrap
{
    // Однократное восстановление локации при загрузке; игровые переходы выполняются графами.
    internal static class GarageStateRestorer
    {
        // Настраивает вход перед восстановлением сохранения.
        public static void PrepareEntrance(GarageBindings bindings, bool isCurrentLocation)
        {
            bindings.GarageEntrance.enabled = !isCurrentLocation;
            bindings.GarageSideDoor.SetActive(isCurrentLocation);
        }

        // Восстанавливает взаимодействия с предметами до их исходной видимости.
        public static void RestorePickupInteractions(GarageBindings bindings)
        {
            foreach (var tracker in bindings.PickupItems)
                tracker.GetComponent<ReactionInteractable>().SetInteractionEnabled(true);
        }

        // Восстанавливает ранние состояния отца до применения чекпоинта.
        public static void RestoreFatherBeforeCheckpoint(GarageBindings bindings, CustomVariableStore variables, MemoryCollection memories)
        {
            bool completed = memories.Contains("garage_second_memory") ||
                variables.Get(bindings.GarageVariables, "father_compressor_delivered");
            bool laterStage = memories.Contains("garage_third_memory") || memories.Contains("garage_final_memory") ||
                variables.Get(bindings.GarageVariables, "father_hood_items_delivered") ||
                variables.Get(bindings.GarageVariables, "father_final_items_delivered");
            // Restore progression after object snapshots so stale visibility cannot bring back the first father.
            bool firstMemoryCompleted = memories.Contains("garage_first_memory");
            bindings.StandingGarageFather.SetActive(!firstMemoryCompleted && !completed && !laterStage);
            bindings.KneelingGarageFather.SetActive(firstMemoryCompleted && !completed && !laterStage);
            bindings.HoodGarageFather.SetActive(completed && !laterStage);
        }

        // Восстанавливает поздние состояния отца и проход к школе после чекпоинта.
        public static void RestoreAfterCheckpoint(GarageBindings bindings, CustomVariableStore variables,
            MemoryCollection memories, LocationTransitions transitions)
        {
            bool completed = variables
                .Get(bindings.GarageVariables, "father_hood_items_delivered") ||
                memories.Contains("garage_third_memory");
            bindings.WorkingGarageFather.SetActive(completed);
            if (completed)
            {
                bindings.GarageHood.RestoreState("open");
                bindings.HoodGarageFather.SetActive(false);
            }
            bool finalCompleted = variables.Get(bindings.GarageVariables, "father_final_items_delivered") ||
                memories.Contains("garage_final_memory");
            bindings.SchoolPassage.SetActive(false);
            bindings.FinalGarageFather.SetActive(finalCompleted);
            if (finalCompleted)
            {
                variables.Set(bindings.GarageVariables, "father_final_items_delivered", true);
                bindings.WorkingGarageFather.SetActive(false);
                transitions.RestoreGarageSchoolAsync(bindings.SchoolConnection, bindings.GarageGate).Forget();
            }
        }
    }
}
