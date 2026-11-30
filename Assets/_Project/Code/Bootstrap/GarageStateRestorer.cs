using Cysharp.Threading.Tasks;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.Reactions;
using UnityEngine.SceneManagement;
using VContainer;

namespace Memories.Bootstrap
{
    // Однократное восстановление локации при загрузке; игровые переходы выполняются графами.
    internal static class GarageStateRestorer
    {
        // Настраивает вход перед восстановлением сохранения.
        public static void PrepareEntrance(Scene scene, bool isCurrentLocation)
        {
            if (scene.path == TestLocationLauncher.GaragePath)
            {
                var bindings = LocationBindings.For<GarageBindings>(scene);
                bindings.GarageEntrance.enabled = !isCurrentLocation;
                bindings.GarageSideDoor.SetActive(isCurrentLocation);
            }
        }

        // Восстанавливает взаимодействия с предметами до их исходной видимости.
        public static void RestorePickupInteractions(Scene scene)
        {
            if (scene.path == TestLocationLauncher.GaragePath)
                foreach (var tracker in LocationBindings.For<GarageBindings>(scene).PickupItems)
                    tracker.GetComponent<ReactionInteractable>().SetInteractionEnabled(true);
        }

        // Восстанавливает ранние состояния отца до применения чекпоинта.
        public static void RestoreFatherBeforeCheckpoint(Scene scene, LocationLifetimeScope scope)
        {
            if (scene.path == TestLocationLauncher.GaragePath)
            {
                var bindings = LocationBindings.For<GarageBindings>(scene);
                var memories = scope.Container.Resolve<Memories.Gameplay.Memories.MemoryCollection>();
                var variables = scope.Container.Resolve<CustomVariableStore>();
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
        }

        // Восстанавливает поздние состояния отца и проход к школе после чекпоинта.
        public static void RestoreAfterCheckpoint(Scene scene, LocationLifetimeScope scope, LocationTransitions transitions)
        {
            if (scene.path == TestLocationLauncher.GaragePath)
            {
                var bindings = LocationBindings.For<GarageBindings>(scene);
                bool completed = scope.Container.Resolve<CustomVariableStore>()
                    .Get(bindings.GarageVariables, "father_hood_items_delivered") ||
                    scope.Container.Resolve<Memories.Gameplay.Memories.MemoryCollection>().Contains("garage_third_memory");
                bindings.WorkingGarageFather.SetActive(completed);
                if (completed)
                {
                    bindings.GarageHood.RestoreState("open");
                    bindings.HoodGarageFather.SetActive(false);
                }
            }
            if (scene.path == TestLocationLauncher.GaragePath)
            {
                var bindings = LocationBindings.For<GarageBindings>(scene);
                var variables = scope.Container.Resolve<CustomVariableStore>();
                bool completed = variables.Get(bindings.GarageVariables, "father_final_items_delivered") ||
                    scope.Container.Resolve<Memories.Gameplay.Memories.MemoryCollection>().Contains("garage_final_memory");
                bindings.SchoolPassage.SetActive(false);
                bindings.FinalGarageFather.SetActive(completed);
                if (completed)
                {
                    variables.Set(bindings.GarageVariables, "father_final_items_delivered", true);
                    bindings.WorkingGarageFather.SetActive(false);
                    transitions.RestoreGarageSchoolAsync(bindings.SchoolConnection, bindings.GarageGate).Forget();
                }
            }
        }
    }
}
