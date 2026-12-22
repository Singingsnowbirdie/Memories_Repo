using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memories.Gameplay.Reactions
{
    public sealed class ObjectStateStore : IDisposable
    {
        public static bool RequiresPersistence(IObjectStateParticipant participant) =>
            !(participant is IConditionalObjectStateParticipant conditional) || conditional.RequiresPersistence;

        private readonly Dictionary<string, ObjectStateSaveEntry> states = new Dictionary<string, ObjectStateSaveEntry>();
        private readonly Dictionary<string, ObjectStateTracker> trackers = new Dictionary<string, ObjectStateTracker>();
        private readonly GameSaveService save;
        private bool stopped;

        public ObjectStateStore(GameSaveService save)
        {
            this.save = save;
            foreach (ObjectStateSaveEntry entry in save.Objects) states.Add(entry.id, entry);
        }

        public void RestoreScene(Scene scene)
        {
            Dictionary<string, ObjectStateTracker> identities = new Dictionary<string, ObjectStateTracker>(StringComparer.Ordinal);
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (ObjectStateTracker tracker in root.GetComponentsInChildren<ObjectStateTracker>(true))
                {
                    string id = tracker.PersistentId;
                    ValidateIdentity(tracker.gameObject, id);
                    if (identities.TryGetValue(id, out ObjectStateTracker other))
                        throw DuplicateIdentity(id, other.gameObject, tracker.gameObject);
                    identities.Add(id, tracker);
                    if (trackers.TryGetValue(id, out ObjectStateTracker existing) && existing != null && existing != tracker)
                        throw DuplicateIdentity(id, existing.gameObject, tracker.gameObject);
                }
            // Проверяем всю сцену до применения любого сохранённого состояния.
            foreach (KeyValuePair<string, ObjectStateTracker> pair in identities) Register(pair.Value.gameObject, pair.Key);
        }

        public static void ValidateIdentity(GameObject target, string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id != id.Trim())
                throw new InvalidOperationException("Missing or invalid persistent ID on " + Describe(target));
        }

        private static string Describe(GameObject target)
        {
            string path = target.name;
            for (Transform parent = target.transform.parent; parent != null; parent = parent.parent)
                path = parent.name + "/" + path;
            return target.scene.name + ":" + path;
        }

        private static InvalidOperationException DuplicateIdentity(string id, GameObject first, GameObject second) =>
            new InvalidOperationException("Duplicate persistent object ID '" + id + "': " + Describe(first) + " and " + Describe(second));

        public void Register(GameObject target, string id)
        {
            if (stopped) return;
            ValidateIdentity(target, id);
            if (trackers.TryGetValue(id, out ObjectStateTracker existing) && existing != null)
            {
                if (existing.gameObject != target) throw DuplicateIdentity(id, existing.gameObject, target);
                return;
            }
            ObjectStateTracker tracker = target.GetComponent<ObjectStateTracker>() ?? target.AddComponent<ObjectStateTracker>();
            trackers[id] = tracker;
            states.TryGetValue(id, out ObjectStateSaveEntry saved);
            tracker.Initialize(this, id, saved?.state);
        }

        internal void Write(string id, string state)
        {
            if (stopped) return;
            if (!states.TryGetValue(id, out ObjectStateSaveEntry entry))
            {
                entry = new ObjectStateSaveEntry { id = id };
                states.Add(id, entry);
                save.Objects.Add(entry);
            }
            if (entry.state == state) return;
            entry.state = state;
            save.MarkDirty();
        }

        // После привязки учитываем восстановление освещения и применение контрольной точки.
        public void CaptureScene(Scene scene)
        {
            if (stopped) return;
            foreach (ObjectStateTracker tracker in trackers.Values)
                if (tracker != null && tracker.gameObject.scene == scene) tracker.Capture();
        }

        // Полная сверка перед выгрузкой, паузой, выходом и на контрольных точках.
        public void Flush()
        {
            if (stopped) return;
            foreach (ObjectStateTracker tracker in trackers.Values) if (tracker != null) tracker.Capture();
            save.Flush();
        }

        internal void FlushPending()
        {
            if (!stopped) save.FlushPending();
        }

        public void UnloadScene(Scene scene)
        {
            Flush();
            List<string> remove = new List<string>();
            foreach (KeyValuePair<string, ObjectStateTracker> pair in trackers)
                if (pair.Value == null || pair.Value.gameObject.scene == scene)
                {
                    if (pair.Value != null) pair.Value.Detach();
                    remove.Add(pair.Key);
                }
            foreach (string key in remove) trackers.Remove(key);
        }
        public void Dispose() { Flush(); stopped = true; }
    }
}
