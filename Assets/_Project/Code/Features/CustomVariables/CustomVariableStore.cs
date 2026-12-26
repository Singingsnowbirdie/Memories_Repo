using System;
using System.Collections.Generic;

namespace Memories.Gameplay.Reactions
{
    public sealed class CustomVariableStore
    {
        [Serializable] internal sealed class Entry { public string id; public bool value; public CustomVariableType type; public int intValue; }
        private readonly Dictionary<string, Entry> values = new Dictionary<string, Entry>();
        private readonly GameSaveService save;

        private readonly AchievementManager achievements;

        public CustomVariableStore(GameSaveService save, AchievementManager achievements = null)
        {
            this.save = save;
            this.achievements = achievements;
            foreach (Entry entry in save.Variables) values.Add(entry.id, entry);
        }

        internal void SetFromGraph(CustomVariableBank bank, string id, bool value)
        {
            Set(bank, id, value);
            achievements?.Record(bank, id, value ? 1 : 0);
        }

        internal void SetFromGraph(CustomVariableBank bank, string id, int value)
        {
            Set(bank, id, value);
            achievements?.Record(bank, id, value);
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
            if (values.TryGetValue(entry.id, out Entry current))
            {
                if (current.type == entry.type && current.value == entry.value && current.intValue == entry.intValue) return;
                current.type = entry.type;
                current.value = entry.value;
                current.intValue = entry.intValue;
            }
            else
            {
                values.Add(entry.id, entry);
                save.Variables.Add(entry);
            }
            save.MarkDirty();
        }

        private static CustomVariableBank.Variable RequireVariable(CustomVariableBank bank, string id)
        {
            CustomVariableBank.Variable variable = bank != null ? bank.Find(id) : null;
            return variable ?? throw new ArgumentException("Кастомная переменная не найдена в банке.");
        }
    }
}
