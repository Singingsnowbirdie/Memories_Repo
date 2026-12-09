using System;
using System.Collections.Generic;
using UnityEngine;

namespace Memories.Gameplay.Reactions
{
    public sealed class CustomVariableStore
    {
        public const string DefaultKey = "Memories.Progress.CustomVariables.v1";
        [Serializable] private sealed class Entry { public string id; public bool value; public CustomVariableType type; public int intValue; }
        [Serializable] private sealed class SaveData { public List<Entry> entries = new List<Entry>(); }
        private readonly Dictionary<string, Entry> values = new Dictionary<string, Entry>();
        private readonly string saveKey;
        public bool PersistProgress { get; }

        public CustomVariableStore(string saveKey = DefaultKey, bool persistProgress = true)
        {
            this.saveKey = saveKey;
            PersistProgress = persistProgress;
            if (!persistProgress) return;
            if (!PlayerPrefs.HasKey(saveKey)) return;
            try
            {
                SaveData data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(saveKey));
                if (data?.entries != null)
                    foreach (Entry entry in data.entries)
                        if (entry != null && !string.IsNullOrEmpty(entry.id)) values[entry.id] = entry;
                MigrateParkBanks();
            }
            catch (ArgumentException) { Debug.LogWarning("Не удалось прочитать сохранение кастомных переменных."); }
        }

        public bool HasSavedValue(CustomVariableBank bank, string id)
        {
            CustomVariableBank.Variable variable = RequireVariable(bank, id);
            return values.TryGetValue(bank.Id + ":" + id, out Entry entry) && entry.type == variable.Type;
        }

        public bool Get(CustomVariableBank bank, string id)
        {
            CustomVariableBank.Variable variable = RequireVariable(bank, id);
            RequireType(variable, CustomVariableType.Boolean);
            return values.TryGetValue(bank.Id + ":" + id, out Entry value) && value.type == variable.Type ? value.value : variable.InitialValue;
        }

        public void Set(CustomVariableBank bank, string id, bool value)
        {
            RequireType(RequireVariable(bank, id), CustomVariableType.Boolean);
            Save(new Entry { id = bank.Id + ":" + id, value = value, type = CustomVariableType.Boolean });
        }

        public int GetInt(CustomVariableBank bank, string id)
        {
            CustomVariableBank.Variable variable = RequireVariable(bank, id);
            RequireType(variable, CustomVariableType.Integer);
            return values.TryGetValue(bank.Id + ":" + id, out Entry entry) && entry.type == variable.Type ? entry.intValue : variable.InitialIntValue;
        }

        public void Set(CustomVariableBank bank, string id, int value)
        {
            RequireType(RequireVariable(bank, id), CustomVariableType.Integer);
            Save(new Entry { id = bank.Id + ":" + id, intValue = value, type = CustomVariableType.Integer });
        }

        private static void RequireType(CustomVariableBank.Variable variable, CustomVariableType type)
        {
            if (variable.Type != type) throw new ArgumentException("Тип кастомной переменной не соответствует операции.");
        }

        private void Save(Entry entry)
        {
            values[entry.id] = entry;
            Persist();
        }

        private void MigrateParkBanks()
        {
            const string parkBank = "1dcea12b710dce4458e07062ae7209ad";
            bool migrated = false;
            foreach (KeyValuePair<string, Entry> pair in new Dictionary<string, Entry>(values))
            {
                int separator = pair.Key.IndexOf(':');
                if (separator < 0) continue;
                string bank = pair.Key.Substring(0, separator);
                bool legacy = bank == "ab17b0cadc75c9c4e852e852c4f0a3b3" ||
                    bank == "a1f2b1d2798eb89428af4d9666b24bde" ||
                    bank == "b859341c2b5a7a247adacf526e1e6d3b" ||
                    bank == "74c975403849c0c4b8db68fe6d323840";
                if (!legacy) continue;
                string key = parkBank + pair.Key.Substring(separator);
                migrated |= MigrateSavedKey(pair.Key, key);
            }
            // The oldest Lily bank had an empty ID; a later GUID-based save takes precedence.
            migrated |= MigrateSavedKey(":17ac1f87d5534776ac8743fb8e0aa992", parkBank + ":17ac1f87d5534776ac8743fb8e0aa992");
            if (migrated) Persist();
        }

        private bool MigrateSavedKey(string oldKey, string key)
        {
            if (!values.TryGetValue(oldKey, out Entry entry)) return false;
            // A value already written by the merged bank takes precedence, including false.
            if (!values.ContainsKey(key))
                values.Add(key, new Entry { id = key, value = entry.value, type = entry.type, intValue = entry.intValue });
            values.Remove(oldKey);
            return true;
        }

        private void Persist()
        {
            if (!PersistProgress) return;
            SaveData data = new SaveData();
            foreach (KeyValuePair<string, Entry> pair in values) data.entries.Add(pair.Value);
            PlayerPrefs.SetString(saveKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        private static CustomVariableBank.Variable RequireVariable(CustomVariableBank bank, string id)
        {
            CustomVariableBank.Variable variable = bank != null ? bank.Find(id) : null;
            return variable ?? throw new ArgumentException("Кастомная переменная не найдена в банке.");
        }

        public static void Clear(string saveKey = DefaultKey)
        { PlayerPrefs.DeleteKey(saveKey); PlayerPrefs.Save(); }
    }
}
