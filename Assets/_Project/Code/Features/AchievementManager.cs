using System;
using System.Collections.Generic;
using System.IO;
using Memories.Gameplay.Reactions;
using UnityEngine;

namespace Memories.Gameplay
{
    public sealed class AchievementManager
    {
        [Serializable]
        private sealed class Progress
        {
            public List<string> completed = new List<string>();
        }

        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "achievements.json");
        private readonly string path;
        private readonly HashSet<string> completed = new HashSet<string>();
        private readonly Dictionary<string, List<string>> goals = new Dictionary<string, List<string>>();
        private readonly List<AchievementConfig> configs = new List<AchievementConfig>();
        internal IReadOnlyList<AchievementConfig> Configs => configs;
        private readonly Dictionary<string, List<string>> byValue = new Dictionary<string, List<string>>();

        public AchievementManager(IEnumerable<AchievementConfig> configs, string path)
        {
            this.path = path;
            foreach (AchievementConfig config in configs) Register(config);
            try
            {
                if (!File.Exists(path)) return;
                Progress saved = JsonUtility.FromJson<Progress>(File.ReadAllText(path));
                if (saved?.completed == null) throw new InvalidDataException("Нет списка условий достижений.");
                completed.UnionWith(saved.completed);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                          error is ArgumentException || error is InvalidDataException)
            {
                Debug.LogError("Не удалось прочитать достижения: " + error.Message);
                this.path = null;
            }
        }

        private static string Key(CustomVariableBank bank, string id, int value) =>
            $"{bank.Id}:{id}:{(int)bank.Find(id).Type}:{value}";

        private void Register(AchievementConfig config)
        {
            string id = config.achievementId;
            if (string.IsNullOrWhiteSpace(id) || goals.ContainsKey(id) || !config.bank || config.conditions.Length == 0)
            {
                Debug.LogError("Проверьте ID, банк и условия достижения.", config);
                return;
            }

            List<string> keys = new List<string>();
            foreach (AchievementConfig.Condition condition in config.conditions)
            {
                CustomVariableBank.Variable variable = config.bank.Find(condition.variableId);
                if (variable == null)
                {
                    Debug.LogError("Не найдена переменная " + condition.variableId, config);
                    return;
                }
                int value = variable.Type == CustomVariableType.Integer ? condition.requiredInt : (condition.requiredValue ? 1 : 0);
                string key = Key(config.bank, variable.Id, value);
                if (keys.Contains(key))
                {
                    Debug.LogError("Повтор условия: " + variable.Name, config);
                    return;
                }
                keys.Add(key);
            }
            List<string> conditions = new List<string>();
            goals.Add(id, conditions);
            configs.Add(config);
            foreach (string key in keys)
            {
                string conditionId = id + ":" + key;
                conditions.Add(conditionId);
                if (!byValue.TryGetValue(key, out List<string> matches))
                    byValue.Add(key, matches = new List<string>());
                matches.Add(conditionId);
            }
        }

        public (int completed, int total) GetProgress(string id)
        {
            List<string> conditions = goals[id];
            int count = 0;
            foreach (string condition in conditions)
                if (completed.Contains(condition)) count++;
            return (count, conditions.Count);
        }

        public bool IsUnlocked(string id) => goals[id].TrueForAll(completed.Contains);

        internal bool IsCompleted(string id, int index) => completed.Contains(goals[id][index]);

        // Only explicit graph writes count. Loading a checkpoint must never award conditions.
        internal void Record(CustomVariableBank bank, string id, int value)
        {
            if (!byValue.TryGetValue(Key(bank, id, value), out List<string> matches)) return;
            bool changed = false;
            foreach (string match in matches) changed |= completed.Add(match);
            if (!changed || path == null) return;
            try
            {
                string temporary = path + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(new Progress { completed = new List<string>(completed) }));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is NotSupportedException)
            {
                Debug.LogError("Не удалось сохранить достижения: " + error.Message);
            }
        }
    }
}
