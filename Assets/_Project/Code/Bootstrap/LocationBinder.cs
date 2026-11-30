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
            GarageStateRestorer.PrepareEntrance(scene, isCurrentLocation);
            BackyardStateRestorer.PrepareEntrance(scene, isCurrentLocation);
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
            SchoolStateRestorer.RestoreSavedState(scene, scope, isCurrentLocation);
            GarageStateRestorer.RestorePickupInteractions(scene);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var interactable in root.GetComponentsInChildren<ReactionInteractable>(true))
                    interactable.RestoreInitialVisibility(scope.Container.Resolve<QuestInventory>());
            GarageStateRestorer.RestoreFatherBeforeCheckpoint(scene, scope);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var visibility in root.GetComponentsInChildren<SavedObjectVisibility>(true))
                    visibility.Restore(scope.Container.Resolve<CustomVariableStore>());
        }

        // Восстанавливает итоговое состояние локации после сохранения и тестового чекпоинта.
        private void RestoreLocationState(Scene scene, LocationLifetimeScope scope, bool isCurrentLocation,
            TesterCheckpoint? testerCheckpoint)
        {
            HouseStateRestorer.RestoreDoorsAndCourtyard(scene, scope, testerCheckpoint, locations);
            HighwayStateRestorer.RestoreLighting(scene, scope.Container.Resolve<CustomVariableStore>());
            // Direct starts outside the highway skip its sky reveal.
            if (isCurrentLocation && scene.path != TestLocationLauncher.HighwayPath)
                UnityEngine.Object.FindFirstObjectByType<Memories.Gameplay.GhostCosmosSky>()?.ShowImmediately();
            HouseStateRestorer.RestoreLighting(scene, scope, isCurrentLocation);
            ParkStateRestorer.Restore(scene, scope);
            GarageStateRestorer.RestoreAfterCheckpoint(scene, scope, transitions);
            BackyardStateRestorer.RestoreAfterCheckpoint(scene, scope);
        }
    }
}
