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
            if (scene.path == TestLocationLauncher.HousePath)
            {
                HouseBindings house = LocationBindings.For<HouseBindings>(scene);
                scope.Container.Resolve<ReactionManager>().BindLocationHint(house, house.HouseHints);
            }
            else if (scene.path == TestLocationLauncher.BackyardPath)
            {
                BackyardBindings yard = LocationBindings.For<BackyardBindings>(scene);
                yard.GetComponent<CheckBackyardBonusReaction>().Initialize(
                    scope.Container.Resolve<Gameplay.AchievementManager>(), scope.Container.Resolve<MemoryCollection>(),
                    scope.Container.Resolve<CustomVariableStore>(), yard.BackyardVariables, yard.SeatedBen);
                scope.Container.Resolve<ReactionManager>().BindLocationHint(yard, yard.BackyardHints);
            }
            else if (scene.path == TestLocationLauncher.GaragePath)
            {
                GarageBindings garage = LocationBindings.For<GarageBindings>(scene);
                scope.Container.Resolve<ReactionManager>().BindLocationHint(garage, garage.GarageHints);
            }
            else if (scene.path == TestLocationLauncher.SchoolPath)
            {
                SchoolBindings school = LocationBindings.For<SchoolBindings>(scene);
                scope.Container.Resolve<ReactionManager>().BindLocationHint(school, school.SchoolHints);
            }
            else if (scene.path == "Assets/_Project/Locations/Park.unity")
            {
                ParkBindings park = LocationBindings.For<ParkBindings>(scene);
                scope.Container.Resolve<ReactionManager>().BindLocationHint(park, park.ParkHints);
            }
            LocationComponentBinder.BindInteractions(scene, scope);
            RestoreSavedState(scene, scope);
            if (testerCheckpoint.HasValue) checkpointCatalog.ApplyScene(testerCheckpoint.Value, scene);
            RestoreLocationState(scene, scope, isCurrentLocation);
            scope.Container.Resolve<ObjectStateStore>().CaptureScene(scene);
        }

        // Применяет исходную видимость до подключения компонентов и загрузки состояния.
        private static void ApplyInitialVisibility(Scene scene)
        {
            // Apply authored runtime defaults before binding and restoring saved progress.
            foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                foreach (ObjectStateTracker tracker in root.GetComponentsInChildren<ObjectStateTracker>(true))
                    tracker.ApplyInitialVisibility();
        }

        // Настраивает входы с учётом того, является ли локация текущей.
        private static void PrepareEntrances(Scene scene, bool isCurrentLocation)
        {
            if (scene.path == TestLocationLauncher.GaragePath)
            {
                GarageBindings bindings = LocationBindings.For<GarageBindings>(scene);
                bindings.GarageEntrance.enabled = !isCurrentLocation;
                bindings.GarageSideDoor.SetActive(isCurrentLocation);
            }
            if (scene.path == TestLocationLauncher.BackyardPath)
            {
                BackyardBindings bindings = LocationBindings.For<BackyardBindings>(scene);
                bindings.BackyardEntrance.enabled = !isCurrentLocation;
            }
        }

        // Восстанавливает проявленные фотографии до подключения взаимодействий.
        private static void RestorePhotos(Scene scene, LocationLifetimeScope scope)
        {
            foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                foreach (RevealPhotoReaction photo in root.GetComponentsInChildren<RevealPhotoReaction>(true))
                    photo.Restore(scope.Container.Resolve<CustomVariableStore>());
        }

        // Восстанавливает сохранённые объекты до применения тестового чекпоинта.
        private static void RestoreSavedState(Scene scene, LocationLifetimeScope scope)
        {
            if (scene.path == TestLocationLauncher.BackyardPath)
            {
                BackyardBindings bindings = LocationBindings.For<BackyardBindings>(scene);
                CustomVariableStore variables = scope.Container.Resolve<CustomVariableStore>();
                if (variables.Get(bindings.BackyardVariables, "ben_home_first_interaction"))
                    variables.Set(bindings.BackyardVariables, "ben_home_visible", false);
            }
            scope.Container.Resolve<ObjectStateStore>().RestoreScene(scene);
            foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                foreach (ReactionInteractable interactable in root.GetComponentsInChildren<ReactionInteractable>(true))
                    interactable.RestoreInitialVisibility(scope.Container.Resolve<QuestInventory>());
            foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                foreach (SavedObjectVisibility visibility in root.GetComponentsInChildren<SavedObjectVisibility>(true))
                    visibility.Restore(scope.Container.Resolve<CustomVariableStore>());
        }

        // Восстанавливает итоговое состояние локации после сохранения и тестового чекпоинта.
        private void RestoreLocationState(Scene scene, LocationLifetimeScope scope, bool isCurrentLocation)
        {
            if (scene.path == TestLocationLauncher.HousePath)
            {
                HouseBindings house = LocationBindings.For<HouseBindings>(scene);
                bool memoryViewed = scope.Container.Resolve<MemoryCollection>().Contains("house-tv-baseball");
                house.RestoreOptionalInspections(scope.Container.Resolve<CustomVariableStore>(), memoryViewed);
                if (memoryViewed)
                    house.TvBaseballScreen.GetComponent<ReactionInteractable>().SetInteractionEnabled(false);
                ObjectStateTracker remote = null;
                LightingGroup remoteLighting = null;
                foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                    foreach (ObjectStateTracker tracker in root.GetComponentsInChildren<ObjectStateTracker>(true))
                    {
                        if (tracker.PersistentId == "house.tv_remote") remote = tracker;
                        else if (tracker.PersistentId == "house.tv_remote_lighting")
                            remoteLighting = tracker.GetComponent<LightingGroup>();
                        else if (tracker.PersistentId == "house.living_room_ceiling")
                            tracker.GetComponent<LightingGroup>().RestoreBrightness(0);
                    }
                if (remoteLighting != null)
                    remoteLighting.RestoreBrightness(remote != null && remote.gameObject.activeSelf ? 1 : 0);
            }
            if (scene.path == TestLocationLauncher.BackyardPath)
            {
                BackyardBindings bindings = LocationBindings.For<BackyardBindings>(scene);
                CustomVariableStore variables = scope.Container.Resolve<CustomVariableStore>();
                bindings.FishingRodsLighting.RestoreBrightness(
                    variables.Get(bindings.BackyardVariables, "ben_home_first_interaction") &&
                    !variables.Get(bindings.BackyardVariables, "fishing_rods_inspected") &&
                    !variables.Get(bindings.BackyardVariables, "optional_interactives_memory_started") ? 1 : 0);
                bindings.BaseballEquipmentLighting.RestoreBrightness(
                    variables.Get(bindings.BackyardVariables, "baseball_equipment_revealed") &&
                    !variables.Get(bindings.BackyardVariables, "baseball_set_found") ? 1 : 0);
                bindings.BaseballCapLighting.RestoreBrightness(
                    variables.Get(bindings.BackyardVariables, "baseball_equipment_revealed") &&
                    !variables.Get(bindings.BackyardVariables, "baseball_cap_found") &&
                    !variables.Get(bindings.BackyardVariables, "ben_received_cap") ? 1 : 0);
                bindings.HoseLighting.RestoreBrightness(
                    variables.Get(bindings.BackyardVariables, "ben_home_first_interaction") &&
                    !variables.Get(bindings.BackyardVariables, "hose_inspected") &&
                    !variables.Get(bindings.BackyardVariables, "optional_interactives_memory_started") ? 1 : 0);
                bindings.BriefcaseLighting.RestoreBrightness(
                    variables.Get(bindings.BackyardVariables, "ben_home_first_interaction") &&
                    !variables.Get(bindings.BackyardVariables, "briefcase_inspected") &&
                    !variables.Get(bindings.BackyardVariables, "optional_interactives_memory_started") ? 1 : 0);
                bindings.BicycleLighting.RestoreBrightness(
                    variables.Get(bindings.BackyardVariables, "ben_home_first_interaction") &&
                    !variables.Get(bindings.BackyardVariables, "bicycle_inspected") &&
                    !variables.Get(bindings.BackyardVariables, "optional_interactives_memory_started") ? 1 : 0);
                bindings.WheelbarrowLighting.RestoreBrightness(
                    variables.Get(bindings.BackyardVariables, "ben_home_first_interaction") &&
                    !variables.Get(bindings.BackyardVariables, "wheelbarrow_inspected") &&
                    !variables.Get(bindings.BackyardVariables, "optional_interactives_memory_started") ? 1 : 0);
                bindings.WatergunsLighting.RestoreBrightness(
                    variables.Get(bindings.BackyardVariables, "ben_home_first_interaction") &&
                    !variables.Get(bindings.BackyardVariables, "waterguns_inspected") &&
                    !variables.Get(bindings.BackyardVariables, "optional_interactives_memory_started") ? 1 : 0);
                MemoryCollection memories = scope.Container.Resolve<MemoryCollection>();
                bindings.RestoreOptionalInspections(variables, memories.Contains("backyard_baseball_second_memory"));
                bool showBen = bindings.GetComponent<CheckBackyardBonusReaction>().IsAvailable();
                bindings.SeatedBen.SetActive(showBen);
                bindings.SeatedBenLighting.RestoreBrightness(
                    showBen && !memories.Contains("backyard_friendship_bonus_memory") ? 1 : 0);
                if (variables.Get(bindings.BackyardVariables, "ben_alex_inscription_read"))
                {
                    bindings.FenceInscription.SetInteractionEnabled(false);
                    bindings.FenceInscriptionLighting.RestoreBrightness(
                        variables.Get(bindings.BackyardVariables, "baseball_cap_found") &&
                        variables.Get(bindings.BackyardVariables, "baseball_set_found") &&
                        !variables.Get(bindings.BackyardVariables, "baseball_game_completed") ? 1 : 0);
                    bindings.BenHomeLighting.RestoreBrightness(
                        variables.Get(bindings.BackyardVariables, "ben_home_first_interaction") ? 0 : 1);
                }
            }
            if (scene.path == TestLocationLauncher.HousePath)
                transitions.RestoreCourtyard(LocationBindings.For<HouseBindings>(scene),
                    scope.Container.Resolve<MemoryCollection>());
            if (scene.path == TestLocationLauncher.SchoolPath &&
                scope.Container.Resolve<QuestInventory>().WasCollected("school_first_aid_kit"))
                foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                    foreach (ObjectStateTracker tracker in root.GetComponentsInChildren<ObjectStateTracker>(true))
                        if (tracker.PersistentId == "school.first_aid_lighting")
                            tracker.GetComponent<LightingGroup>().RestoreBrightness(0);
            if (scene.path == TestLocationLauncher.SchoolPath &&
                scope.Container.Resolve<QuestInventory>().WasCollected("school_tissue_box"))
                foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                    foreach (ObjectStateTracker tracker in root.GetComponentsInChildren<ObjectStateTracker>(true))
                        if (tracker.PersistentId == "school.tissue_lighting")
                            tracker.GetComponent<LightingGroup>().RestoreBrightness(0);
            if (scene.path == TestLocationLauncher.SchoolPath &&
                scope.Container.Resolve<QuestInventory>().WasCollected("school_ice_pack"))
                foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                    foreach (ObjectStateTracker tracker in root.GetComponentsInChildren<ObjectStateTracker>(true))
                        if (tracker.PersistentId == "school.ice_lighting")
                            tracker.GetComponent<LightingGroup>().RestoreBrightness(0);
            if (scene.path == TestLocationLauncher.SchoolPath &&
                scope.Container.Resolve<QuestInventory>().WasCollected("school_teacher_ruler"))
                foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                    foreach (ObjectStateTracker tracker in root.GetComponentsInChildren<ObjectStateTracker>(true))
                        if (tracker.PersistentId == "school.ruler_lighting")
                            tracker.GetComponent<LightingGroup>().RestoreBrightness(0);
            if (scene.path == TestLocationLauncher.SchoolPath)
            {
                SchoolBindings school = LocationBindings.For<SchoolBindings>(scene);
                MemoryCollection schoolMemories = scope.Container.Resolve<MemoryCollection>();
                foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                    foreach (ObjectStateTracker tracker in root.GetComponentsInChildren<ObjectStateTracker>(true))
                        if (tracker.PersistentId == "school.phone_lighting")
                            tracker.GetComponent<LightingGroup>().RestoreBrightness(
                                schoolMemories.Contains("school_coach_fourth_memory") &&
                                !schoolMemories.Contains("school_call_ambulance") ? 1 : 0);
                foreach (UnityEngine.GameObject root in scene.GetRootGameObjects())
                    foreach (ObjectStateTracker tracker in root.GetComponentsInChildren<ObjectStateTracker>(true))
                        if (tracker.PersistentId == "school.coin_lighting")
                            tracker.GetComponent<LightingGroup>().RestoreBrightness(
                                schoolMemories.Contains("school_coach_fourth_memory") &&
                                !scope.Container.Resolve<QuestInventory>().WasCollected("school_vending_coin") ? 1 : 0);
                bool courtyardOpen = school.CourtyardRightOpen.gameObject.activeSelf;
                if (courtyardOpen)
                    school.Giles.gameObject.SetActive(false);
                school.Ambulance.gameObject.SetActive(courtyardOpen);
                school.AmbulanceBeacons.gameObject.SetActive(courtyardOpen);
            }
            if (scene.path == "Assets/_Project/Locations/Park.unity")
            {
                ParkMimeBindings mimes = LocationBindings.For<ParkBindings>(scene).ParkMimes;
                if (scope.Container.Resolve<QuestInventory>().WasCollected(mimes.pendants.Id))
                    mimes.suitcase.transform.Find("Парные кулоны 2").gameObject.SetActive(false);
            }
            if (scene.path == TestLocationLauncher.HighwayPath)
                HighwaySceneInitializer.PrepareSky(LocationBindings.For<HighwayBindings>(scene), scope.Container.Resolve<CustomVariableStore>());
            // Direct starts outside the highway skip its sky reveal.
            if (isCurrentLocation && scene.path != TestLocationLauncher.HighwayPath)
                UnityEngine.Object.FindFirstObjectByType<Memories.Gameplay.GhostCosmosSky>()?.ShowImmediately();
            if (scene.path == TestLocationLauncher.GaragePath)
                transitions.RestoreSchoolConnection(LocationBindings.For<GarageBindings>(scene),
                    scope.Container.Resolve<CustomVariableStore>());
        }
    }
}
