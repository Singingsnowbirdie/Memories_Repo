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

        public const string DefaultKey = "Memories.Progress.Objects.v1";
        private readonly Dictionary<string, string> states = new Dictionary<string, string>();
        private readonly Dictionary<string, ObjectStateTracker> trackers = new Dictionary<string, ObjectStateTracker>();
        private readonly string saveKey;
        private readonly bool persist;
        private bool dirty, stopped;

        public ObjectStateStore(bool persistProgress = true, string saveKey = DefaultKey)
        {
            persist = persistProgress;
            this.saveKey = saveKey;
            if (!persist || !PlayerPrefs.HasKey(saveKey)) return;
            try
            {
                ObjectStateSaveData data = JsonUtility.FromJson<ObjectStateSaveData>(PlayerPrefs.GetString(saveKey));
                if (data?.entries != null)
                    foreach (ObjectStateSaveEntry entry in data.entries)
                        if (!string.IsNullOrEmpty(entry.id)) states[entry.id] = entry.state;
            }
            catch (ArgumentException) { Debug.LogWarning("Не удалось прочитать состояния объектов."); }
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
            states.TryGetValue(id, out string saved);
            tracker.Initialize(this, id, saved);
        }

        internal void Write(string id, string state)
        {
            if (stopped || (states.TryGetValue(id, out string old) && old == state)) return;
            states[id] = state;
            dirty = true;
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
            FlushPending();
        }

        internal void FlushPending()
        {
            if (!dirty || stopped || !persist) return;
            ObjectStateSaveData data = new ObjectStateSaveData();
            foreach (KeyValuePair<string, string> pair in states) data.entries.Add(new ObjectStateSaveEntry { id = pair.Key, state = pair.Value });
            PlayerPrefs.SetString(saveKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
            dirty = false;
        }

        public void Reset()
        {
            stopped = true;
            states.Clear();
            if (persist) { PlayerPrefs.DeleteKey(saveKey); PlayerPrefs.Save(); }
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
