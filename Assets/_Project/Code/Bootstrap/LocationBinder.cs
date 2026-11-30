using Memories.Gameplay.Memories;
using Memories.Contracts;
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
        private readonly ILocationTransition locations;

        public LocationBinder(LocationTransitions transitions, ILocationTransition locations)
        {
            this.transitions = transitions;
            this.locations = locations;
        }
        public void Bind(Scene scene, LocationLifetimeScope scope, bool isCurrentLocation,
            TesterCheckpoint? testerCheckpoint, TesterCheckpointCatalog checkpointCatalog)
        {
            ApplyInitialVisibility(scene);
            LocationComponentBinder.BindTeleports(scene, scope);
            PrepareEntrances(scene, isCurrentLocation);
            RestorePhotos(scene, scope);
            LocationComponentBinder.BindInteractions(scene, scope);
            RestoreSavedState(scene, scope, isCurrentLocation);
            if (testerCheckpoint.HasValue) checkpointCatalog.ApplyScene(testerCheckpoint.Value, scene);
            RestoreLocationState(scene, scope, isCurrentLocation, testerCheckpoint);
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
                GarageStateRestorer.PrepareEntrance(LocationBindings.For<GarageBindings>(scene), isCurrentLocation);
            if (scene.path == TestLocationLauncher.BackyardPath)
                BackyardStateRestorer.PrepareEntrance(LocationBindings.For<BackyardBindings>(scene), isCurrentLocation);
        }

        // Восстанавливает проявленные фотографии до подключения взаимодействий.
        private static void RestorePhotos(Scene scene, LocationLifetimeScope scope)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var photo in root.GetComponentsInChildren<RevealPhotoReaction>(true))
                    photo.Restore(scope.Container.Resolve<CustomVariableStore>());
        }

        // Восстанавливает снимки объектов и совместимость сохранений до применения чекпоинта.
        private static void RestoreSavedState(Scene scene, LocationLifetimeScope scope, bool isCurrentLocation)
        {
            HintProgressRestoration.Restore(scope.Container.Resolve<QuestInventory>(),
                scope.Container.Resolve<CustomVariableStore>(), scope.Container.Resolve<Memories.Gameplay.Memories.MemoryCollection>());
            scope.Container.Resolve<ObjectStateStore>().RestoreScene(scene);
            if (scene.path == TestLocationLauncher.SchoolPath)
                SchoolStateRestorer.RestoreSavedState(LocationBindings.For<SchoolBindings>(scene),
                    scope.Container.Resolve<ObjectStateStore>(), scope.Container.Resolve<MemoryCollection>(), isCurrentLocation);
            if (scene.path == TestLocationLauncher.GaragePath)
                GarageStateRestorer.RestorePickupInteractions(LocationBindings.For<GarageBindings>(scene));
            foreach (var root in scene.GetRootGameObjects())
                foreach (var interactable in root.GetComponentsInChildren<ReactionInteractable>(true))
                    interactable.RestoreInitialVisibility(scope.Container.Resolve<QuestInventory>());
            if (scene.path == TestLocationLauncher.GaragePath)
                GarageStateRestorer.RestoreFatherBeforeCheckpoint(LocationBindings.For<GarageBindings>(scene),
                    scope.Container.Resolve<CustomVariableStore>(), scope.Container.Resolve<MemoryCollection>());
            foreach (var root in scene.GetRootGameObjects())
                foreach (var visibility in root.GetComponentsInChildren<SavedObjectVisibility>(true))
                    visibility.Restore(scope.Container.Resolve<CustomVariableStore>());
        }

        // Восстанавливает итоговое состояние локации после сохранения и тестового чекпоинта.
        private void RestoreLocationState(Scene scene, LocationLifetimeScope scope, bool isCurrentLocation,
            TesterCheckpoint? testerCheckpoint)
        {
            if (scene.path == TestLocationLauncher.HousePath)
                HouseStateRestorer.RestoreDoorsAndCourtyard(LocationBindings.For<HouseBindings>(scene),
                    scope.Container.Resolve<MemoryCollection>(), testerCheckpoint, locations);
            if (scene.path == TestLocationLauncher.HighwayPath)
                HighwayStateRestorer.RestoreLighting(LocationBindings.For<HighwayBindings>(scene), scope.Container.Resolve<CustomVariableStore>());
            // Direct starts outside the highway skip its sky reveal.
            if (isCurrentLocation && scene.path != TestLocationLauncher.HighwayPath)
                UnityEngine.Object.FindFirstObjectByType<Memories.Gameplay.GhostCosmosSky>()?.ShowImmediately();
            if (scene.path == TestLocationLauncher.HousePath)
            {
                var highwayScene = SceneManager.GetSceneByPath(TestLocationLauncher.HighwayPath);
                var highway = !isCurrentLocation && highwayScene.IsValid() && highwayScene.isLoaded
                    ? LocationBindings.For<HighwayBindings>(highwayScene) : null;
                HouseStateRestorer.RestoreLighting(LocationBindings.For<HouseBindings>(scene), highway,
                    scope.Container.Resolve<CustomVariableStore>(), isCurrentLocation);
            }
            if (scene.path == "Assets/_Project/Locations/Park.unity")
                ParkStateRestorer.Restore(LocationBindings.For<ParkBindings>(scene), scope.Container.Resolve<QuestInventory>(),
                    scope.Container.Resolve<ObjectStateStore>(), scope.Container.Resolve<CustomVariableStore>(),
                    scope.Container.Resolve<MemoryCollection>());
            if (scene.path == TestLocationLauncher.GaragePath)
                GarageStateRestorer.RestoreAfterCheckpoint(LocationBindings.For<GarageBindings>(scene),
                    scope.Container.Resolve<CustomVariableStore>(), scope.Container.Resolve<MemoryCollection>(), transitions);
            if (scene.path == TestLocationLauncher.BackyardPath)
                BackyardStateRestorer.RestoreAfterCheckpoint(LocationBindings.For<BackyardBindings>(scene),
                    scope.Container.Resolve<CustomVariableStore>(), scope.Container.Resolve<QuestInventory>(),
                    scope.Container.Resolve<MemoryCollection>());
        }
    }
}
