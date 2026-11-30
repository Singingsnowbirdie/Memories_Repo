using Memories.Gameplay.Memories;
using System.Linq;
using Cysharp.Threading.Tasks;
using Memories.Contracts;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.Reactions;

namespace Memories.Bootstrap
{
    // Однократное восстановление локации при загрузке; игровые переходы выполняются графами.
    internal static class HouseStateRestorer
    {
        // Восстанавливает двери и двор после применения чекпоинта.
        public static void RestoreDoorsAndCourtyard(HouseBindings house, MemoryCollection memories,
            TesterCheckpoint? testerCheckpoint, ILocationTransition locations)
        {
            // One-time restoration also covers old saves and tester checkpoints without object snapshots.
            bool doorsClosed = memories
                .Contains("house-tv-baseball");
            foreach (var tracker in new[] { house.EntranceOpen, house.StairOpen })
                if (!tracker.HasRestoredState || testerCheckpoint.HasValue)
                    tracker.gameObject.SetActive(!doorsClosed);
            foreach (var tracker in new[] { house.EntranceClosed, house.StairClosed })
                if (!tracker.HasRestoredState || testerCheckpoint.HasValue)
                    tracker.gameObject.SetActive(doorsClosed);
            bool courtyardOpen = memories
                .Contains("house-tv-baseball");
            house.CourtyardOpen.gameObject.SetActive(false);
            house.CourtyardClosed.gameObject.SetActive(true);
            house.CourtyardPlaceholders.gameObject.SetActive(true);
            house.CourtyardCoverRoot.SetActive(true);
            if (courtyardOpen) RestoreCourtyardAsync(house, locations).Forget();
        }

        // Восстанавливает освещение дома после подготовки неба.
        public static void RestoreLighting(HouseBindings house, HighwayBindings highway, CustomVariableStore variables,
            bool isCurrentLocation)
        {
            // Starting directly in the house (save/checkpoint) skips the highway introduction.
            if (isCurrentLocation)
                foreach (var root in house.gameObject.scene.GetRootGameObjects())
                    foreach (var group in root.GetComponentsInChildren<LightingGroup>(true))
                        group.RestoreBrightness(1);
            // Legacy saves could deactivate the graph binding together with the house light.
            // Restore the group's brightness first, then keep its graph available for explicit calls.
            bool complete = isCurrentLocation || (highway != null &&
                variables
                    .Get(highway.HighwayVariables, "lighting_complete"));
            var tracker = house.Lighting;
            tracker.GetComponent<LightingGroup>().RestoreBrightness(complete ? 1 : 0);
            tracker.gameObject.SetActive(true);
            // These rooms unlock with the first sofa conversation, independently of the highway lighting.
            // The props' visibility has already been restored from its variable, including tester checkpoints.
            var houseTrackers = house.gameObject.scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<ObjectStateTracker>(true)).ToArray();
            var roomLighting = houseTrackers.FirstOrDefault(value => value.PersistentId == "house.remote_search_lighting");
            var remoteProps = houseTrackers.FirstOrDefault(value => value.PersistentId == "house.remote_search_objects");
            if (roomLighting != null && remoteProps != null)
                roomLighting.GetComponent<LightingGroup>().RestoreBrightness(remoteProps.gameObject.activeSelf ? 1 : 0);
        }

        private static async UniTask RestoreCourtyardAsync(HouseBindings house, ILocationTransition locations)
        {
            await UniTask.NextFrame();
            if (house == null) return;
            await locations.LoadSegmentAsync(TestLocationLauncher.BackyardPath, house.CourtyardConnection, "Вход из дома");
            if (house == null) return;
            house.CourtyardOpen.gameObject.SetActive(true);
            house.CourtyardClosed.gameObject.SetActive(false);
            house.CourtyardPlaceholders.gameObject.SetActive(false);
            house.CourtyardCoverRoot.SetActive(false);
        }
    }
}
