using Memories.Gameplay.Memories;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.Reactions;
using UnityEngine.SceneManagement;
using VContainer;

namespace Memories.Bootstrap
{
    // Подключает компоненты загруженной локации и восстанавливает их состояние в установленном порядке.
    internal sealed class LocationBinder
    {
        private readonly LocationTransitions transitions;

        public LocationBinder(LocationTransitions transitions)
        {
            this.transitions = transitions;
        }
        public void Bind(Scene scene, LocationLifetimeScope scope, bool isCurrentLocation,
            TesterCheckpoint? testerCheckpoint, TesterCheckpointCatalog checkpointCatalog)
        {
            ApplyInitialVisibility(scene);
            LocationComponentBinder.BindTeleports(scene, scope);
            PrepareEntrances(scene, isCurrentLocation);
            RestorePhotos(scene, scope);
            LocationComponentBinder.BindInteractions(scene, scope);
            RestoreSavedState(scene, scope);
            if (testerCheckpoint.HasValue) checkpointCatalog.ApplyScene(testerCheckpoint.Value, scene);
            RestoreLocationState(scene, scope, isCurrentLocation);
        }

        // Применяет исходную видимость до подключения компонентов и загрузки состояния.
        private static void ApplyInitialVisibility(Scene scene)
        {
            // Apply authored runtime defaults before binding and restoring saved progress.
            foreach (var root in scene.GetRootGameObjects())
                foreach (var tracker in root.GetComponentsInChildren<ObjectStateTracker>(true))
                    tracker.ApplyInitialVisibility();
        }

        // Настраивает входы с учётом того, является ли локация текущей.
        private static void PrepareEntrances(Scene scene, bool isCurrentLocation)
        {
            if (scene.path == TestLocationLauncher.GaragePath)
            {
                var bindings = LocationBindings.For<GarageBindings>(scene);
                bindings.GarageEntrance.enabled = !isCurrentLocation;
                bindings.GarageSideDoor.SetActive(isCurrentLocation);
            }
            if (scene.path == TestLocationLauncher.BackyardPath)
            {
                var bindings = LocationBindings.For<BackyardBindings>(scene);
                bindings.BackyardEntrance.enabled = !isCurrentLocation;
                if (isCurrentLocation)
                    foreach (var group in bindings.BackyardEntranceLighting.GetComponentsInChildren<LightingGroup>(true))
                        group.RestoreBrightness(1);
            }
        }

        // Восстанавливает проявленные фотографии до подключения взаимодействий.
        private static void RestorePhotos(Scene scene, LocationLifetimeScope scope)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var photo in root.GetComponentsInChildren<RevealPhotoReaction>(true))
                    photo.Restore(scope.Container.Resolve<CustomVariableStore>());
        }

        // Восстанавливает сохранённые объекты до применения тестового чекпоинта.
        private static void RestoreSavedState(Scene scene, LocationLifetimeScope scope)
        {
            scope.Container.Resolve<ObjectStateStore>().RestoreScene(scene);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var interactable in root.GetComponentsInChildren<ReactionInteractable>(true))
                    interactable.RestoreInitialVisibility(scope.Container.Resolve<QuestInventory>());
            foreach (var root in scene.GetRootGameObjects())
                foreach (var visibility in root.GetComponentsInChildren<SavedObjectVisibility>(true))
                    visibility.Restore(scope.Container.Resolve<CustomVariableStore>());
        }

        // Восстанавливает итоговое состояние локации после сохранения и тестового чекпоинта.
        private void RestoreLocationState(Scene scene, LocationLifetimeScope scope, bool isCurrentLocation)
        {
            if (scene.path == TestLocationLauncher.HousePath)
                transitions.RestoreCourtyard(LocationBindings.For<HouseBindings>(scene),
                    scope.Container.Resolve<MemoryCollection>());
            if (scene.path == TestLocationLauncher.HighwayPath)
                HighwaySceneInitializer.RestoreLighting(LocationBindings.For<HighwayBindings>(scene), scope.Container.Resolve<CustomVariableStore>());
            // Direct starts outside the highway skip its sky reveal.
            if (isCurrentLocation && scene.path != TestLocationLauncher.HighwayPath)
                UnityEngine.Object.FindFirstObjectByType<Memories.Gameplay.GhostCosmosSky>()?.ShowImmediately();
            if (scene.path == TestLocationLauncher.GaragePath)
                transitions.RestoreSchoolConnection(LocationBindings.For<GarageBindings>(scene),
                    scope.Container.Resolve<CustomVariableStore>());
        }
    }
}
