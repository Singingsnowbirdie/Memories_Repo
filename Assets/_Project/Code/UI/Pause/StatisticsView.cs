using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Memories.Gameplay.UI
{
    public sealed class StatisticsView : MonoBehaviour
    {
        [SerializeField] private Button open, back, previous, next;
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text title, status, count, pageNumber, row;
        [SerializeField] private RectTransform fill;
        [SerializeField] private GameObject check;
        private const int Rows = 13;
        private const int Capacity = Rows * 2;
        private readonly List<(AchievementConfig config, Button button, TMP_Text caption)> tabs = new();
        private readonly List<(TMP_Text label, GameObject mark)> entries = new();
        private AchievementManager manager;
        private PausePresenter pause;
        private int selectedTab, page;

        public void Bind(PausePresenter presenter, AchievementManager achievements)
        {
            pause = presenter;
            manager = achievements;
            List<AchievementConfig> configs = new List<AchievementConfig>(manager.Configs);
            int house = configs.FindIndex(config => config.achievementId == "HOUSE_100");
            if (house > 0) (configs[0], configs[house]) = (configs[house], configs[0]);
            open.gameObject.SetActive(configs.Count > 0);
            if (configs.Count == 0) return;

            float slot = Mathf.Min(270f, 690f / configs.Count);
            foreach (AchievementConfig config in configs)
            {
                int index = tabs.Count;
                Button button = Instantiate(previous, previous.transform.parent, false);
                button.name = config.achievementId + " tab";
                RectTransform rect = (RectTransform)button.transform;
                rect.sizeDelta = new Vector2(slot - 12f, 58f);
                rect.anchoredPosition = new Vector2(561f - (configs.Count - index - 0.5f) * slot, 398f);
                TMP_Text caption = button.GetComponentInChildren<TMP_Text>(true);
                caption.rectTransform.sizeDelta = rect.sizeDelta - new Vector2(20f, 0f);
                caption.enableAutoSizing = true;
                caption.fontSizeMax = 26f;
                button.onClick.AddListener(() => SelectTab(index));
                tabs.Add((config, button, caption));
            }

            open.onClick.AddListener(Open);
            back.onClick.AddListener(Close);
            previous.onClick.AddListener(() => SelectPage(page - 1));
            next.onClick.AddListener(() => SelectPage(page + 1));
        }

        private void Open()
        {
            if (!pause.OpenPage(Close)) return;
            panel.SetActive(true);
            SelectTab(selectedTab);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(back.gameObject);
        }

        private void Close()
        {
            panel.SetActive(false);
            pause.ClosePage();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(open.gameObject);
        }

        private void SelectTab(int index)
        {
            selectedTab = index;
            for (int i = 0; i < tabs.Count; i++)
            {
                (AchievementConfig config, Button button, TMP_Text caption) = tabs[i];
                string key = "UI.Statistics." + config.achievementId;
                caption.text = StoryLanguage.ResolveUI(key + ".Tab", StoryLanguage.ResolveUI(key, config.title));
                button.targetGraphic.color = i == index ? new Color(0.55f, 0.9f, 0.78f) : previous.targetGraphic.color;
                caption.color = i == index ? new Color(0.08f, 0.12f, 0.15f) : Color.white;
            }
            SelectPage(0);
        }

        private void SelectPage(int index)
        {
            AchievementConfig config = tabs[selectedTab].config;
            int pages = (config.conditions.Length + Capacity - 1) / Capacity;
            page = (index + pages) % pages;
            previous.gameObject.SetActive(pages > 1);
            next.gameObject.SetActive(pages > 1);
            pageNumber.gameObject.SetActive(pages > 1);
            pageNumber.text = $"{page + 1} / {pages}";
            int start = page * Capacity;
            string id = config.achievementId;
            (int done, int total) = manager.GetProgress(id);
            float progress = (float)done / total;
            UiLocalization.SetHeading(title, StoryLanguage.ResolveUI("UI.Statistics." + id, config.title));
            status.text = manager.IsUnlocked(id)
                ? StoryLanguage.ResolveUI("UI.Statistics.Unlocked", "Получено")
                : StoryLanguage.ResolveUI("UI.Statistics.Active", "В процессе");
            count.text = $"{done} / {total}     {Mathf.FloorToInt(progress * 100f)}%";
            fill.anchorMax = new Vector2(progress, 1f);

            int amount = Mathf.Min(Capacity, total - start);
            while (entries.Count < amount)
            {
                int i = entries.Count;
                TMP_Text label = Instantiate(row, row.transform.parent, false);
                entries.Add((label, label.transform.GetChild(check.transform.GetSiblingIndex()).gameObject));
            }
            int rows = (amount + 1) / 2;
            float spacing = Mathf.Min(44f, 456f / Mathf.Max(1, rows - 1));
            for (int i = 0; i < entries.Count; i++)
            {
                (TMP_Text label, GameObject mark) = entries[i];
                label.gameObject.SetActive(i < amount);
                if (i >= amount) continue;
                label.rectTransform.anchoredPosition = row.rectTransform.anchoredPosition +
                    new Vector2(i / rows * 516f, -(i % rows) * spacing);
                string variable = config.conditions[start + i].variableId;
                bool earned = manager.IsCompleted(id, start + i);
                label.text = StoryLanguage.ResolveUI("UI.Statistics." + id + "." + variable, config.bank.Find(variable).Name);
                label.color = earned ? new Color(0.55f, 0.9f, 0.78f) : Color.white;
                mark.SetActive(earned);
            }
        }
    }
}
