using Memories.Gameplay.Interaction;
using Memories.Gameplay.Reactions;
using UnityEngine.SceneManagement;
using VContainer;

namespace Memories.Bootstrap
{
    // Однократное восстановление локации при загрузке; игровые переходы выполняются графами.
    internal static class ParkStateRestorer
    {
        // Восстанавливает кинотеатр, мимов и кафе в прежнем порядке.
        public static void Restore(Scene scene, LocationLifetimeScope scope)
        {
            if (scene.path == "Assets/_Project/Locations/Park.unity")
                RestoreParkCinema(LocationBindings.For<ParkBindings>(scene).ParkCinema,
                    scope.Container.Resolve<QuestInventory>(), scope.Container.Resolve<ObjectStateStore>());
            if (scene.path == "Assets/_Project/Locations/Park.unity")
                RestoreParkMimes(LocationBindings.For<ParkBindings>(scene).ParkMimes,
                    scope.Container.Resolve<QuestInventory>(), scope.Container.Resolve<ObjectStateStore>());
            if (scene.path == "Assets/_Project/Locations/Park.unity")
                RestoreParkCafe(LocationBindings.For<ParkBindings>(scene).ParkCafe,
                    scope.Container.Resolve<CustomVariableStore>(), scope.Container.Resolve<QuestInventory>(),
                    scope.Container.Resolve<Memories.Gameplay.Memories.MemoryCollection>());
        }

        private static void RestoreParkCafe(ParkBindings.ParkCafeBindings bindings,
            CustomVariableStore state, QuestInventory inventory, Memories.Gameplay.Memories.MemoryCollection memories)
        {
            bool arrived = bindings.lily.gameObject.activeSelf;
            bool bought = state.Get(bindings.variables, "ordered") || inventory.WasCollected(bindings.receipt.Id);
            bool coffeeRead = state.Get(bindings.variables, "coffee_read");
            bool napkinRead = state.Get(bindings.variables, "napkin_read");
            bool complete = state.Get(bindings.variables, "completed") || (coffeeRead && napkinRead);
            if (bought) state.Set(bindings.variables, "ordered", true);
            if (complete) state.Set(bindings.variables, "completed", true);
            bindings.lily.gameObject.SetActive(arrived && !bought && !complete);
            // Hidden objects stay ready for their explicit reveal graph; progress controls interaction.
            bindings.lily.SetInteractionEnabled(!bought && !complete && !state.Get(bindings.variables, "unlocked"));
            bindings.truck.SetInteractionEnabled(!bought && !complete && state.Get(bindings.variables, "unlocked"));
            bindings.order.SetActive(bought && !complete);
            bindings.coffeeOne.SetInteractionEnabled(!complete && !coffeeRead);
            bindings.coffeeTwo.SetInteractionEnabled(!complete && !coffeeRead);
            bindings.napkin.SetInteractionEnabled(!complete && !napkinRead);
            bindings.lighting.RestoreBrightness((arrived || bought) && !complete ? 1 : 0);
            bool gazeboReached = state.Get(bindings.dockVariables, "gazebo_reached") ||
                memories.Contains("park-boat-conversation");
            bool exitReached = state.Get(bindings.dockVariables, "exit_reached") ||
                memories.Contains("park-gazebo-conversation");
            bool bouquetReturned = state.Get(bindings.dockVariables, "bouquet_returned") ||
                memories.Contains("park-exit-conversation");
            bool bouquetDiscarded = state.Get(bindings.dockVariables, "bouquet_discarded") ||
                (bindings.returnedBouquet != null && inventory.IsConsumed(bindings.returnedBouquet.Id));
            exitReached |= bouquetReturned || bouquetDiscarded;
            gazeboReached |= exitReached;
            if (exitReached) state.Set(bindings.dockVariables, "exit_reached", true);
            if (bouquetReturned) state.Set(bindings.dockVariables, "bouquet_returned", true);
            if (bouquetDiscarded) state.Set(bindings.dockVariables, "bouquet_discarded", true);
            if (gazeboReached) state.Set(bindings.dockVariables, "gazebo_reached", true);
            if (bindings.lakeLighting != null) bindings.lakeLighting.RestoreBrightness(complete && !gazeboReached ? 1 : 0);
            if (bindings.gazeboLighting != null) bindings.gazeboLighting.RestoreBrightness(gazeboReached && !exitReached ? 1 : 0);
            if (bindings.gazeboLily != null)
            {
                bindings.gazeboLily.gameObject.SetActive(gazeboReached && !exitReached);
                bindings.gazeboLily.SetInteractionEnabled(true);
            }
            if (bindings.exitLighting != null) bindings.exitLighting.RestoreBrightness(exitReached ? 1 : 0);
            if (bindings.exitLily != null)
            {
                bindings.exitLily.gameObject.SetActive(exitReached && !bouquetReturned && !bouquetDiscarded);
                bindings.exitLily.SetInteractionEnabled(!bouquetReturned && !bouquetDiscarded);
            }
            if (bindings.exitBin != null) bindings.exitBin.SetInteractionEnabled(bouquetReturned && !bouquetDiscarded);
            if (bindings.bouquetBins != null)
                foreach (var bin in bindings.bouquetBins)
                    if (bin != null) bin.SetInteractionEnabled(bouquetReturned && !bouquetDiscarded);
            if (bindings.returnedBouquet != null)
            {
                if (bouquetDiscarded) inventory.TryConsume(bindings.returnedBouquet);
                else if (bouquetReturned) inventory.TryAdd(bindings.returnedBouquet);
            }
            if (bindings.discardedBouquet != null) bindings.discardedBouquet.SetActive(bouquetDiscarded);
            if (bindings.exitGate != null) bindings.exitGate.RestoreOpen(bouquetDiscarded);
            if (bindings.dockLily != null && bindings.dockBoat != null && bindings.dockVariables != null)
            {
                bool talked = state.Get(bindings.dockVariables, "lily_spoken");
                bindings.dockLily.gameObject.SetActive(complete && !gazeboReached);
                bindings.dockLily.SetInteractionEnabled(!talked && !gazeboReached);
                bindings.dockBoat.SetInteractionEnabled(complete && talked && !gazeboReached);
            }
        }

        private static void RestoreParkMimes(ParkBindings.ParkMimeBindings bindings,
            QuestInventory inventory, ObjectStateStore states)
        {
            int.TryParse(states.GetSavedPart("park.mimes.sequence", "park.mimes.sequence"), out int legacyStage);
            bool bought = inventory.WasCollected(bindings.pendants.Id);
            bool finished = legacyStage >= 4 || inventory.IsConsumed(bindings.pendants.Id);
            bool arrived = legacyStage > 0 || inventory.IsConsumed(bindings.tickets.Id);
            // Also completes restoration when a save was made during the preceding dissolve.
            bindings.lily.SetActive(arrived && !finished);
            bindings.lily.GetComponent<ReactionInteractable>().SetInteractionEnabled(!finished);
            if (!bindings.suitcase.GetComponent<ObjectStateTracker>().HasRestoredState || bought || finished)
                bindings.suitcase.SetInteractionEnabled(legacyStage == 2 && !bought && !finished);
            bindings.lighting.RestoreBrightness(arrived && !finished ? 1 : 0);
            if (bindings.cafeLighting) bindings.cafeLighting.RestoreBrightness(finished ? 1 : 0);
            if (bindings.cafeLily) bindings.cafeLily.SetActive(finished);
        }

        private static void RestoreParkCinema(ParkBindings.ParkCinemaBindings bindings,
            QuestInventory inventory, ObjectStateStore states)
        {
            int.TryParse(states.GetSavedPart("park.lily.bouquet", "park.cinema.sequence"), out int legacyStage);
            // Migrate the former custom reaction once, without replaying gameplay.
            bool bouquetDelivered = states.GetSavedPart("park.lily.bouquet", "park.lily.bouquet") == "1" ||
                inventory.IsConsumed(bindings.bouquetItem.Id);
            if (bouquetDelivered)
            {
                bindings.entranceLily.GetComponent<ReactionInteractable>().SetInteractionEnabled(false);
                bindings.entranceLily.SetActive(false);
                bindings.approachLighting.RestoreBrightness(0);
            }
            bool bought = inventory.WasCollected(bindings.tickets.Id);
            bool finished = legacyStage >= 4 || inventory.IsConsumed(bindings.tickets.Id);
            bool arrived = legacyStage > 0 || inventory.IsConsumed(bindings.bouquetItem.Id) || bought;
            if (!bindings.lily.GetComponent<ObjectStateTracker>().HasRestoredState || finished)
            {
                bindings.lily.SetActive(arrived && !finished);
            }
            if (!bindings.cashier.GetComponent<ObjectStateTracker>().HasRestoredState || finished)
            {
                bool revealed = legacyStage >= 2 || bought;
                bindings.cashier.SetActive(revealed && !finished);
            }
            // Hidden encounters are ready for their reveal, including old object snapshots.
            bindings.lily.GetComponent<ReactionInteractable>().SetInteractionEnabled(!finished);
            bindings.cashier.GetComponent<ReactionInteractable>().SetInteractionEnabled(!bought && !finished);
            bindings.cinemaLighting.RestoreBrightness(arrived && !finished ? 1 : 0);
            bindings.benchLighting.RestoreBrightness(bouquetDelivered || arrived || finished ? 0 : 1);
        }
    }
}
