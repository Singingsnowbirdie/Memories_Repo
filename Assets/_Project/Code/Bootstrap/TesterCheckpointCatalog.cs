using System;
using System.Linq;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.Memories;
using Memories.Gameplay.Reactions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memories.Bootstrap
{
    public enum TesterCheckpoint { HouseEntrance, HouseMemoryComplete, BackyardMemoryComplete, GarageCorridorOpen, SchoolCourtyardOpen, ParkExitOpen }

    public sealed class TesterCheckpointCatalog : ScriptableObject
    {
        public CustomVariableBank houseVariables, backyardVariables;
        public MemoryGraph houseMemory, backyardFirstMemory, backyardSecondMemory;
        public QuestItem[] houseItems, backyardItems;
        public CustomVariableBank garageVariables;
        public MemoryGraph[] garageMemories;
        public QuestItem[] garageItems;
        public CustomVariableBank schoolVariables;
        public MemoryGraph[] schoolMemories;
        public QuestItem[] schoolItems;
        public CustomVariableBank parkVariables;
        public QuestItem[] parkConsumedItems;
        public QuestItem parkReceipt;
        public MemoryGraph[] parkMemories;

        public void Seed(TesterCheckpoint checkpoint, CustomVariableStore variables, QuestInventory inventory, MemoryCollection memories)
        {
            if (checkpoint == TesterCheckpoint.HouseEntrance) return;
            variables.Set(houseVariables, "a658183a452d4c2b9ef92252e09264ec", true);
            variables.Set(houseVariables, "woman_missing_remote_read", true);
            variables.Set(houseVariables, "television_on", true);
            variables.Set(houseVariables, "baseball_memory_viewed", true);
            variables.Set(houseVariables, "player_exited_to_backyard", HasCompletedBackyard(checkpoint));
            foreach (string id in new[] { "remote_found", "remote_battery_first_found", "remote_battery_second_found" })
                variables.Set(houseVariables, id, true);
            foreach (QuestItem item in houseItems) inventory.RestoreConsumed(item.Id);
            memories.Collect("house-tv-baseball", houseMemory);
            if (checkpoint != TesterCheckpoint.BackyardMemoryComplete && checkpoint != TesterCheckpoint.GarageCorridorOpen && checkpoint != TesterCheckpoint.SchoolCourtyardOpen && checkpoint != TesterCheckpoint.ParkExitOpen) return;
            foreach (string id in new [] {"ben_alex_inscription_read", "ben_home_first_interaction", "optional_interactives_memory_started",
                "fishing_rods_inspected", "hose_inspected", "bicycle_inspected", "waterguns_inspected", "briefcase_inspected", "wheelbarrow_inspected",
                "baseball_equipment_revealed", "ben_received_baseball", "ben_received_cap", "baseball_set_found", "baseball_cap_found"})
                variables.Set(backyardVariables, id, true);
            variables.Set(backyardVariables, "optional_interactives_inspected", 6);
            foreach (QuestItem item in backyardItems) inventory.RestoreConsumed(item.Id);
            memories.Collect("backyard_optional_memory", backyardFirstMemory);
            memories.Collect("backyard_baseball_second_memory", backyardSecondMemory);
            variables.Set(backyardVariables, "baseball_game_completed", true);
            if (checkpoint != TesterCheckpoint.GarageCorridorOpen && checkpoint != TesterCheckpoint.SchoolCourtyardOpen && checkpoint != TesterCheckpoint.ParkExitOpen) return;
            foreach (string id in new[] { "father_first_memory_viewed", "father_final_items_requested",
                "father_compressor_requested", "father_hood_items_requested", "hood_items_found", "father_hood_items_delivered",
                "father_compressor_delivered", "father_final_items_delivered", "compressor_found", "headlamp_found", "toolbox_found",
                "vacuum_hose_found", "silicone_spray_found", "paper_wipes_found", "final_items_found" })
                variables.Set(garageVariables, id, true);
            foreach (QuestItem item in garageItems) inventory.RestoreConsumed(item.Id);
            string[] memoryIds = { "garage_first_memory", "garage_second_memory", "garage_third_memory", "garage_final_memory" };
            for (int i = 0; i < memoryIds.Length; i++) memories.Collect(memoryIds[i], garageMemories[i]);
            if (checkpoint != TesterCheckpoint.SchoolCourtyardOpen && checkpoint != TesterCheckpoint.ParkExitOpen) return;
            variables.Set(schoolVariables, "533df6a400b34918b24179ce48127816", true);
            foreach (string id in new[] { "school_commentator_interacted", "school_first_aid_requested",
                "first_aid_kit_found", "ice_pack_found", "teacher_ruler_found", "tissue_box_found", "vending_coin_found",
                "school_supplies_returned", "school_payphone_tried", "school_ambulance_called" })
                variables.Set(schoolVariables, id, true);
            foreach (QuestItem item in schoolItems) inventory.RestoreConsumed(item.Id);
            string[] schoolIds = { "school_commentator_memory", "school_giles_second_memory", "school_coach_third_memory", "school_coach_fourth_memory", "school_call_ambulance" };
            for (int i = 0; i < schoolIds.Length; i++) memories.Collect(schoolIds[i], schoolMemories[i]);
            if (checkpoint != TesterCheckpoint.ParkExitOpen) return;
            foreach (string id in new[] { "a8f963194df740f4b6015ef9d0b71c22", "cinema_tickets_bought", "cinema_completed", "paired_pendant_bought", "mimes_completed" })
                variables.Set(parkVariables, id, true);
            variables.Set(parkVariables, "17ac1f87d5534776ac8743fb8e0aa992", true);
            variables.Set(parkVariables, "bouquet_given_to_lily", true);
            variables.Set(parkVariables, "cinema_purchase_unlocked", true);
            variables.Set(parkVariables, "mimes_purchase_unlocked", true);
            foreach (string id in new[] { "unlocked", "ordered", "completed" })
                variables.Set(parkVariables, id, true);
            foreach (string id in new[] { "lily_spoken", "gazebo_reached", "exit_reached", "bouquet_returned", "bouquet_discarded" })
                variables.Set(parkVariables, id, true);
            foreach (QuestItem item in parkConsumedItems) inventory.RestoreConsumed(item.Id);
            inventory.TryAdd(parkReceipt);
            string[] parkIds = { "park-boat-conversation", "park-gazebo-conversation", "park-exit-conversation" };
            for (int i = 0; i < parkIds.Length; i++) memories.Collect(parkIds[i], parkMemories[i]);
        }

        public void ApplyScene(TesterCheckpoint checkpoint, Scene scene)
        {
            if (scene.path == TestLocationLauncher.HousePath)
                RestoreHouse(checkpoint, scene);
            else if (scene.path == TestLocationLauncher.BackyardPath && HasCompletedBackyard(checkpoint))
                RestoreBackyard(LocationBindings.For<BackyardBindings>(scene));
            else if (scene.path == TestLocationLauncher.GaragePath && HasCompletedGarage(checkpoint))
                RestoreGarage(LocationBindings.For<GarageBindings>(scene));
            else if (scene.path == TestLocationLauncher.SchoolPath &&
                (checkpoint == TesterCheckpoint.SchoolCourtyardOpen || checkpoint == TesterCheckpoint.ParkExitOpen))
                RestoreSchoolCourtyard(scene);
            else if (scene.path == "Assets/_Project/Locations/Park.unity" && checkpoint == TesterCheckpoint.ParkExitOpen)
                RestoreParkExit(LocationBindings.For<ParkBindings>(scene));
            else return;

            // Чекпоинт создаёт снимки для дальнейшей обычной загрузки.
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (ObjectStateTracker tracker in root.GetComponentsInChildren<ObjectStateTracker>(true))
                    tracker.Capture();
            Physics.SyncTransforms();
        }

        private static bool HasCompletedBackyard(TesterCheckpoint checkpoint) =>
            checkpoint == TesterCheckpoint.BackyardMemoryComplete || HasCompletedGarage(checkpoint);

        private static bool HasCompletedGarage(TesterCheckpoint checkpoint) =>
            checkpoint == TesterCheckpoint.GarageCorridorOpen ||
            checkpoint == TesterCheckpoint.SchoolCourtyardOpen || checkpoint == TesterCheckpoint.ParkExitOpen;

        private static void RestoreHouse(TesterCheckpoint checkpoint, Scene scene)
        {
            bool completed = checkpoint != TesterCheckpoint.HouseEntrance;
            // Восстанавливаем результат завершённой реакции, включая привязки с локализованными названиями.
            HouseBindings house = LocationBindings.For<HouseBindings>(scene);
            house.TvStaticScreen.gameObject.SetActive(!completed);
            house.TvBaseballScreen.gameObject.SetActive(completed);
            house.RemoteInHand.gameObject.SetActive(completed);
            house.EntranceOpen.gameObject.SetActive(!completed);
            house.EntranceClosed.gameObject.SetActive(completed);
            house.StairOpen.gameObject.SetActive(!completed);
            house.StairClosed.gameObject.SetActive(completed);
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (LightingGroup group in root.GetComponentsInChildren<LightingGroup>(true))
                    group.RestoreBrightness(1);
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (ObjectStateTracker tracker in root.GetComponentsInChildren<ObjectStateTracker>(true))
                    if (checkpoint == TesterCheckpoint.HouseMemoryComplete && tracker.PersistentId == "house.tv_remote")
                        tracker.GetComponent<ReactionInteractable>().RestoreState("{\"active\":[\"remote.missing_batteries\"]}");
                    else if (tracker.PersistentId == "house.kitchen_lighting" ||
                             tracker.PersistentId == "house.remote_search_lighting")
                        tracker.GetComponent<LightingGroup>().RestoreBrightness(0);
                    else if (tracker.PersistentId == "house.remote_search_objects")
                        tracker.gameObject.SetActive(completed);
                    else if (tracker.PersistentId == "house.photo_lighting")
                        tracker.GetComponent<LightingGroup>().RestoreBrightness(completed ? 0 : 1);
                    else if (tracker.PersistentId == "house.porch_lighting")
                        tracker.GetComponent<LightingGroup>().RestoreBrightness(0);
                    else if (tracker.PersistentId == "house.porch_lighting_trigger")
                        tracker.gameObject.SetActive(false);
                    else if (tracker.PersistentId == "house.sofa_lamp")
                        tracker.GetComponent<LightingGroup>().RestoreBrightness(0);
                    else if (tracker.PersistentId == "house.living_room_ceiling" ||
                             tracker.PersistentId == "house.tv_remote_lighting")
                        tracker.GetComponent<LightingGroup>().RestoreBrightness(0);
            if (completed)
                foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (ClockHandsAnimation clock in root.GetComponentsInChildren<ClockHandsAnimation>(true))
                    {
                        ObjectStateTracker tracker = clock.GetComponent<ObjectStateTracker>();
                        if (tracker == null || tracker.PersistentId != "house.wall_clock") continue;
                        clock.StopAnimation();
                        clock.GetComponent<ReactionInteractable>().SetInteractionEnabled(false);
                    }
            if (completed)
                foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (ToyPlanePropellerAnimation plane in root.GetComponentsInChildren<ToyPlanePropellerAnimation>(true))
                    {
                        ObjectStateTracker tracker = plane.GetComponent<ObjectStateTracker>();
                        if (tracker == null || tracker.PersistentId != "house.toy_plane") continue;
                        plane.StopAnimation();
                        plane.GetComponent<ReactionInteractable>().SetInteractionEnabled(false);
                    }
        }

        private static void RestoreSchoolCourtyard(Scene scene)
        {
            // Восстанавливаем готовый этап без запуска игровых графов и воспоминаний.
            SchoolBindings bindings = LocationBindings.For<SchoolBindings>(scene);
            void State(ObjectStateTracker target, bool active, bool interactive)
            {
                target.GetComponent<ReactionInteractable>()?.SetInteractionEnabled(interactive);
                target.gameObject.SetActive(active);
            }
            State(bindings.SpectatorCommentator, true, false);
            State(bindings.Spectators, false, false);
            State(bindings.Lily, false, false);
            State(bindings.Giles, false, false);
            State(bindings.Coach, false, false);
            State(bindings.FirstAidCabinet, true, false);
            State(bindings.IceContainer, true, false);
            State(bindings.TeacherRuler, false, false);
            State(bindings.TissueBox, false, false);
            State(bindings.VendingCoin, false, false);
            State(bindings.Payphone, true, false);
            State(bindings.Ambulance, true, true);
            State(bindings.AmbulanceBeacons, true, false);
            State(bindings.YardAnimation, true, false);
            State(bindings.AmbulanceDoctor, true, false);
            State(bindings.EnvironmentInterior, true, false);
            State(bindings.EnvironmentLockerRooms, true, false);
            State(bindings.GymDoorClosed, false, false);
            State(bindings.GymDoorOpen, true, false);
            State(bindings.InteriorAnimation, true, false);
            State(bindings.CourtyardLeftClosed, false, false);
            State(bindings.CourtyardLeftOpen, true, false);
            State(bindings.CourtyardRightClosed, false, false);
            State(bindings.CourtyardRightOpen, true, false);
        }

        private static void RestoreBackyard(BackyardBindings bindings)
        {
            foreach (LightingGroup lighting in bindings.BackyardEntranceLighting.GetComponentsInChildren<LightingGroup>(true))
                lighting.RestoreBrightness(1);
            bindings.IntactBaseballWindow.SetActive(false);
            bindings.BrokenBaseballWindow.SetActive(true);
            bindings.BenPitcher.SetActive(false);
            bindings.SeatedBen.SetActive(true);
            bindings.SeatedBenLighting.RestoreBrightness(1);
        }

        private static void RestoreGarage(GarageBindings bindings)
        {
            bindings.StandingGarageFather.SetActive(false);
            bindings.KneelingGarageFather.SetActive(false);
            bindings.HoodGarageFather.SetActive(false);
            bindings.WorkingGarageFather.SetActive(false);
            bindings.FinalGarageFather.SetActive(true);
            bindings.GarageHood.RestoreState("open");
            bindings.GarageGate.RestorePose(true);
            foreach (ObjectStateTracker tracker in bindings.PickupItems)
            {
                tracker.GetComponent<ReactionInteractable>().SetInteractionEnabled(false);
                tracker.gameObject.SetActive(false);
            }
        }

        private static void RestoreParkExit(ParkBindings bindings)
        {
            ParkCinemaBindings cinema = bindings.ParkCinema;
            cinema.entranceLily.SetActive(false);
            cinema.lily.SetActive(false);
            cinema.cashier.SetActive(false);
            cinema.approachLighting.RestoreBrightness(0);
            cinema.cinemaLighting.RestoreBrightness(0);
            cinema.benchLighting.RestoreBrightness(0);

            ParkMimeBindings mimes = bindings.ParkMimes;
            mimes.lily.SetActive(false);
            mimes.suitcase.SetInteractionEnabled(false);
            mimes.lighting.RestoreBrightness(0);
            if (mimes.cafeLighting != null) mimes.cafeLighting.RestoreBrightness(0);
            if (mimes.cafeLily != null) mimes.cafeLily.SetActive(false);

            ParkCafeBindings cafe = bindings.ParkCafe;
            cafe.lily.gameObject.SetActive(false);
            cafe.lily.SetInteractionEnabled(false);
            cafe.truck.SetInteractionEnabled(false);
            cafe.table.SetInteractionEnabled(false);
            cafe.table.gameObject.SetActive(false);
            cafe.lighting.RestoreBrightness(0);
            if (cafe.lakeLighting != null) cafe.lakeLighting.RestoreBrightness(0);
            if (cafe.gazeboLighting != null) cafe.gazeboLighting.RestoreBrightness(0);
            if (cafe.exitLighting != null) cafe.exitLighting.RestoreBrightness(1);
            if (cafe.dockLily != null) cafe.dockLily.gameObject.SetActive(false);
            if (cafe.dockBoat != null) cafe.dockBoat.SetInteractionEnabled(false);
            if (cafe.gazeboLily != null) cafe.gazeboLily.gameObject.SetActive(false);
            if (cafe.exitLily != null)
            {
                cafe.exitLily.gameObject.SetActive(false);
                cafe.exitLily.SetInteractionEnabled(false);
            }
            if (cafe.exitBin != null) cafe.exitBin.SetInteractionEnabled(false);
            if (cafe.bouquetBins != null)
                foreach (ReactionInteractable bin in cafe.bouquetBins)
                    if (bin != null) bin.SetInteractionEnabled(false);
            if (cafe.discardedBouquet != null) cafe.discardedBouquet.SetActive(true);
            if (cafe.exitGate != null) cafe.exitGate.RestorePose(true);
        }
    }
}
