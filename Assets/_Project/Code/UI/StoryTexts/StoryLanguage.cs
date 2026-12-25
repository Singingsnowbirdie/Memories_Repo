using System;
using System.Collections.Generic;
using UnityEngine;

namespace Memories.Gameplay.UI
{
    internal static class StoryLanguage
    {
        private const string Preference = "Memories.Language";
        private static Dictionary<string, Entry> entries, memoryEntries, interactionEntries, uiEntries;
        private static int selectedIndex = -1;
        internal static event Action Changed;
        private static readonly (string Code, string Name, Func<Entry, string> Read)[] Languages =
        {
            ("ru", "Русский", entry => entry.LocalizationValue_RU),
            ("en", "English", entry => entry.LocalizationValue_EN)
        };

        internal static string[] Names => Array.ConvertAll(Languages, language => language.Name);
        internal static int SelectedIndex
        {
            get
            {
                if (selectedIndex >= 0) return selectedIndex;
                string code = PlayerPrefs.GetString(Preference, Languages[0].Code);
                int index = Array.FindIndex(Languages, language => language.Code == code);
                selectedIndex = index < 0 ? 0 : index;
                return selectedIndex;
            }
        }

        [Serializable]
        private sealed class Catalog
        {
            public Entry[] rows = null;
        }

        [Serializable]
        private sealed class Entry
        {
            public string TechName = null;
            public string LocalizationValue_RU = null;
            public string LocalizationValue_EN = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            entries = null;
            memoryEntries = null;
            interactionEntries = null;
            uiEntries = null;
            selectedIndex = -1;
            Changed = null;
        }

        internal static void Apply(int index)
        {
            if (index < 0 || index >= Languages.Length || index == SelectedIndex) return;
            selectedIndex = index;
            PlayerPrefs.SetString(Preference, Languages[index].Code);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        internal static string Resolve(string key, string fallback) =>
            ResolveFrom(key, fallback, "StoryTexts", ref entries);

        internal static string ResolveMemory(string key, string fallback) =>
            ResolveFrom(key, fallback, "Memories", ref memoryEntries);

        internal static string ResolveInteraction(string key, string fallback) =>
            ResolveFrom(key, fallback, "Interactions", ref interactionEntries);

        internal static string ResolveUI(string key, string fallback) =>
            ResolveFrom(key, fallback, "UI", ref uiEntries);

        private static string ResolveFrom(string key, string fallback, string resource, ref Dictionary<string, Entry> table)
        {
            if (string.IsNullOrEmpty(key)) return fallback;
            table ??= Load(resource);
            if (!table.TryGetValue(key, out Entry entry)) return fallback;
            string translated = Languages[SelectedIndex].Read(entry);
            return string.IsNullOrWhiteSpace(translated) ? fallback : translated;
        }

        private static Dictionary<string, Entry> Load(string resource)
        {
            Dictionary<string, Entry> result = new Dictionary<string, Entry>(StringComparer.Ordinal);
            TextAsset asset = Resources.Load<TextAsset>(resource);
            if (asset == null) return result;
            try
            {
                Catalog catalog = JsonUtility.FromJson<Catalog>("{\"rows\":" + asset.text + "}");
                if (catalog?.rows != null)
                    foreach (Entry entry in catalog.rows)
                        if (!string.IsNullOrEmpty(entry?.TechName)) result[entry.TechName] = entry;
            }
            catch (ArgumentException error)
            {
                Debug.LogError(resource + ".json: " + error.Message);
            }
            return result;
        }
    }
}
