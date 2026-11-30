using Memories.Gameplay.Interaction;
using Memories.Gameplay.Reactions;
using UnityEngine.SceneManagement;
using VContainer;

namespace Memories.Bootstrap
{
    // Однократное восстановление локации при загрузке; игровые переходы выполняются графами.
    internal static class SchoolStateRestorer
    {
        [System.Serializable] private sealed class LegacyFirstAidState
        {
            public bool started = false;
            public string hints = null;
        }
        [System.Serializable] private sealed class LegacyFirstAidHints { public string[] active = null; }


        // Восстанавливает школу и совместимость старых сохранений после снимков объектов.
        public static void RestoreSavedState(Scene scene, LocationLifetimeScope scope, bool isCurrentLocation)
        {
            if (scene.path == TestLocationLauncher.SchoolPath)
            {
                var school = LocationBindings.For<SchoolBindings>(scene);
                bool legacyGymDoorOpen = scope.Container.Resolve<ObjectStateStore>()
                    .GetSavedPart("school.gym_entrance", "school-gym-entry") == "corridor-open";
                // Новые створки восстанавливаются из собственных состояний; старые сохранения — по завершённому звонку.
                bool courtyardWasOpened = scope.Container.Resolve<Memories.Gameplay.Memories.MemoryCollection>().Contains("school_call_ambulance");
                void RestoreDefault(ObjectStateTracker tracker, bool active)
                {
                    if (!tracker.HasRestoredState) tracker.gameObject.SetActive(active);
                }
                if (isCurrentLocation)
                {
                    RestoreDefault(school.GymDoorClosed, !legacyGymDoorOpen);
                    RestoreDefault(school.GymDoorOpen, legacyGymDoorOpen);
                    RestoreDefault(school.EnvironmentInterior, true);
                    RestoreDefault(school.EnvironmentLockerRooms, true);
                }
                RestoreDefault(school.AmbulanceBeacons, courtyardWasOpened);
                RestoreDefault(school.YardAnimation, courtyardWasOpened);
                RestoreDefault(school.CourtyardLeftOpen, courtyardWasOpened);
                RestoreDefault(school.CourtyardRightOpen, courtyardWasOpened);
                RestoreDefault(school.CourtyardLeftClosed, !courtyardWasOpened);
                RestoreDefault(school.CourtyardRightClosed, !courtyardWasOpened);
                if (!courtyardWasOpened)
                    school.Ambulance.GetComponent<ReactionInteractable>().SetInteractionEnabled(true);
                var giles = school.Giles;
                if (giles != null)
                {
                    var store = scope.Container.Resolve<ObjectStateStore>();
                    string legacy = store.GetSavedPart("school.gym_entrance", "school-first-aid");
                    if (!string.IsNullOrEmpty(legacy))
                    {
                        var state = UnityEngine.JsonUtility.FromJson<LegacyFirstAidState>(legacy);
                        var hints = string.IsNullOrEmpty(state.hints) ? null : UnityEngine.JsonUtility.FromJson<LegacyFirstAidHints>(state.hints);
                        if (state.started && hints?.active != null && System.Array.Exists(hints.active, id =>
                            id == "school.first-aid-kit" || id == "school.ice-pack" || id == "school.ruler" ||
                            id == "school.tissues" || id == "school.return-to-coach"))
                            giles.GetComponent<ReactionInteractable>().RestoreState("{\"active\":[\"school.first-aid-kit\"]}");
                        giles.Capture();
                        store.RemoveSavedPart("school.gym_entrance", "school-first-aid");
                    }
                }
                var interiorAnimation = school.InteriorAnimation;
                if (interiorAnimation != null && !interiorAnimation.HasRestoredState)
                    interiorAnimation.gameObject.SetActive(school.GymDoorOpen.gameObject.activeSelf);
                // До вызова скорой старые сохранения могли скрывать уже ожидающие во дворе машину и врача.
                if (!scope.Container.Resolve<Memories.Gameplay.Memories.MemoryCollection>().Contains("school_call_ambulance"))
                    foreach (var tracker in new[] { school.Ambulance, school.AmbulanceDoctor })
                        if (tracker.HasRestoredState) tracker.gameObject.SetActive(true);
                // В старых сохранениях до появления телефона и монеты интерактивность была отключена отдельно.
                if (!scope.Container.Resolve<Memories.Gameplay.Memories.MemoryCollection>().Contains("school_coach_fourth_memory"))
                    foreach (var tracker in new[] { school.Payphone, school.VendingCoin })
                        if (tracker.HasRestoredState) tracker.GetComponent<ReactionInteractable>().SetInteractionEnabled(true);
                // До первого школьного воспоминания Джайлз скрыт, но готов к взаимодействию после появления.
                if (!scope.Container.Resolve<Memories.Gameplay.Memories.MemoryCollection>().Contains("school_commentator_memory") && school.Giles.HasRestoredState)
                    school.Giles.GetComponent<ReactionInteractable>().SetInteractionEnabled(true);
                // Старые сохранения до появления тренера содержат лишнее отключение интерактивности.
                if (!scope.Container.Resolve<Memories.Gameplay.Memories.MemoryCollection>().Contains("school_giles_second_memory") && school.Coach.HasRestoredState)
                    school.Coach.GetComponent<ReactionInteractable>().SetInteractionEnabled(true);
            }
        }
    }
}
