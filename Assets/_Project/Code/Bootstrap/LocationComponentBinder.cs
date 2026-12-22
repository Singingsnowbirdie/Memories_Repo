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
            foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                foreach (TeleportPlayerReaction teleport in root.GetComponentsInChildren<TeleportPlayerReaction>(true))
                    teleport.Initialize(scope.Container.Resolve<PlayerMotor>(), scope.Container.Resolve<PlayerMovementModel>());
        }

        // Подключает фокус камеры, графы, триггеры и интерактивные объекты.
        public static void BindInteractions(Scene scene, LocationLifetimeScope scope)
        {
            foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                foreach (FocusCameraReaction focus in root.GetComponentsInChildren<FocusCameraReaction>(true))
                    focus.Initialize(scope.Container.Resolve<PlayerMotor>(), scope.Container.Resolve<Memories.Gameplay.UI.GameplayModeState>());
            foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                foreach (ReactionGraphBinding graphBinding in root.GetComponentsInChildren<ReactionGraphBinding>(true))
                    if ((graphBinding.GetComponentInParent<Gameplay.Triggers.SceneEnterExitTrigger>(true) == null ||
                         !graphBinding.GetComponentInParent<Gameplay.Triggers.SceneEnterExitTrigger>(true).OwnsBinding(graphBinding)) &&
                        (scene.path != TestLocationLauncher.GaragePath ||
                         graphBinding != LocationBindings.For<GarageBindings>(scene).GymEntrance.GraphBinding))
                        graphBinding.Initialize(scope.Container.Resolve<ReactionManager>());
            foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
            {
                foreach (Gameplay.UI.RandomAmbientSound ambientSound in root.GetComponentsInChildren<Gameplay.UI.RandomAmbientSound>(true))
                    ambientSound.Initialize(scope.Container.Resolve<Gameplay.UI.AudioVolumeSettings>());
                foreach (Gameplay.UI.AudioZone zone in root.GetComponentsInChildren<Gameplay.UI.AudioZone>(true))
                {
                    UnityEngine.Transform camera = scope.Container.Resolve<PlayerMotor>().CameraTransform;
                    if (!camera.TryGetComponent(out Gameplay.UI.AudioZoneListener listener))
                        listener = camera.gameObject.AddComponent<Gameplay.UI.AudioZoneListener>();
                    listener.Register(zone, scope.Container.Resolve<Gameplay.UI.AudioVolumeSettings>());
                }
                foreach (Gameplay.Triggers.TriggerEvent trigger in root.GetComponentsInChildren<Memories.Gameplay.Triggers.TriggerEvent>(true))
                    trigger.Initialize(scope.Container.Resolve<Memories.Gameplay.UI.StoryTextPresenter>(),
                        scope.Container.Resolve<Memories.Gameplay.Memories.MemoryPresenter>());
                foreach (Gameplay.Triggers.SceneTrigger trigger in root.GetComponentsInChildren<Memories.Gameplay.Triggers.SceneTrigger>(true))
                    if (scene.path != TestLocationLauncher.GaragePath ||
                        trigger != LocationBindings.For<GarageBindings>(scene).GymEntrance)
                        trigger.Initialize(scope.Container.Resolve<ReactionManager>());
                foreach (Gameplay.Triggers.SceneEnterExitTrigger trigger in root.GetComponentsInChildren<Gameplay.Triggers.SceneEnterExitTrigger>(true))
                    trigger.Initialize(scope.Container.Resolve<ReactionManager>());
                foreach (ReactionInteractable interactable in root.GetComponentsInChildren<ReactionInteractable>(true))
                    interactable.Initialize(scope.Container.Resolve<ReactionManager>(), scope.Container.Resolve<QuestInventory>());
            }
        }
    }
}
