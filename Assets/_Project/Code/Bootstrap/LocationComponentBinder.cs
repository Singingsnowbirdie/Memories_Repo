using Memories.Gameplay.Interaction;
using Memories.Gameplay.Player;
using Memories.Gameplay.Reactions;
using UnityEngine.SceneManagement;
using VContainer;

namespace Memories.Bootstrap
{
    // Подключает зависимости компонентов загруженной сцены.
    internal static class LocationComponentBinder
    {
        // Подключает перемещение игрока до подготовки входов локации.
        public static void BindTeleports(Scene scene, LocationLifetimeScope scope)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var teleport in root.GetComponentsInChildren<TeleportPlayerReaction>(true))
                    teleport.Initialize(scope.Container.Resolve<PlayerMotor>(), scope.Container.Resolve<PlayerMovementModel>());
        }

        // Подключает фокус камеры, графы, триггеры и интерактивные объекты.
        public static void BindInteractions(Scene scene, LocationLifetimeScope scope)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var focus in root.GetComponentsInChildren<FocusCameraReaction>(true))
                    focus.Initialize(scope.Container.Resolve<PlayerMotor>(), scope.Container.Resolve<Memories.Gameplay.UI.GameplayModeState>());
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var graphBinding in root.GetComponentsInChildren<ReactionGraphBinding>(true))
                    graphBinding.Initialize(scope.Container.Resolve<ReactionManager>());
                foreach (var trigger in root.GetComponentsInChildren<Memories.Gameplay.Triggers.TriggerEvent>(true))
                    trigger.Initialize(scope.Container.Resolve<Memories.Gameplay.UI.StoryTextPresenter>(),
                        scope.Container.Resolve<Memories.Gameplay.Memories.MemoryPresenter>());
                foreach (var trigger in root.GetComponentsInChildren<Memories.Gameplay.Triggers.SceneTrigger>(true))
                    if (scene.path != TestLocationLauncher.GaragePath ||
                        trigger != LocationBindings.For<GarageBindings>(scene).GymEntrance)
                        trigger.Initialize(scope.Container.Resolve<ReactionManager>());
                foreach (var interactable in root.GetComponentsInChildren<ReactionInteractable>(true))
                    interactable.Initialize(scope.Container.Resolve<ReactionManager>(), scope.Container.Resolve<QuestInventory>());
            }
        }
    }
}
