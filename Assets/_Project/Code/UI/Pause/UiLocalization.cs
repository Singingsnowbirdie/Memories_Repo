using System;
using TMPro;
using UnityEngine;

namespace Memories.Gameplay.UI
{
    [Serializable]
    internal sealed class UiLocalization
    {
        [Serializable]
        private sealed class Label
        {
            public TMP_Text target = null;
            public string key = null;
            public bool heading = false;
            [NonSerialized] public string original;
        }

        [Serializable]
        private sealed class OptionList
        {
            public TMP_Dropdown target = null;
            public string[] keys = null;
            [NonSerialized] public string[] originals;
        }

        [SerializeField] private Label[] labels = Array.Empty<Label>();
        [SerializeField] private OptionList[] lists = Array.Empty<OptionList>();

        internal static void SetHeading(TMP_Text target, string text)
        {
            bool cyrillic = false;
            foreach (char character in text ?? string.Empty)
            {
                if (character >= '\u0400' && character <= '\u04FF')
                {
                    cyrillic = true;
                    break;
                }
            }

            target.font = Resources.Load<TMP_FontAsset>(cyrillic ? "CormorantSC" : "Cinzel");
            target.text = text;
        }

        internal void Refresh()
        {
            foreach (Label label in labels)
            {
                label.original ??= label.target.text;
                string text = StoryLanguage.ResolveUI(label.key, label.original);
                if (label.heading) SetHeading(label.target, text);
                else label.target.text = text;
            }

            foreach (OptionList list in lists)
            {
                TMP_Dropdown dropdown = list.target;
                list.originals ??= dropdown.options.ConvertAll(option => option.text).ToArray();
                for (int i = 0; i < list.keys.Length && i < dropdown.options.Count; i++)
                {
                    if (!string.IsNullOrEmpty(list.keys[i]))
                        dropdown.options[i].text = StoryLanguage.ResolveUI(list.keys[i], list.originals[i]);
                }
                dropdown.RefreshShownValue();
            }
        }
    }
}
