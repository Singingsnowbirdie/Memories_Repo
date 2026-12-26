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
        private const int Rows = 11;
        private const int Capacity = Rows * 2;
        private readonly List<(AchievementConfig config, int start)> pages = new();
        private readonly List<(TMP_Text label, GameObject mark)> entries = new();
        private AchievementManager manager;
        private PausePresenter pause;
        private int page;

        public void Bind(PausePresenter presenter, AchievementManager achievements)
        {
            pause = presenter;
            manager = achievements;
            foreach (AchievementConfig config in manager.Configs)
                for (int start = 0; start < config.conditions.Length; start += Capacity)
                    pages.Add((config, start));

            open.gameObject.SetActive(pages.Count > 0);
            open.onClick.AddListener(Open);
            back.onClick.AddListener(Close);
            previous.onClick.AddListener(() => SelectPage(page - 1));
            next.onClick.AddListener(() => SelectPage(page + 1));
            previous.gameObject.SetActive(pages.Count > 1);
            next.gameObject.SetActive(pages.Count > 1);
            pageNumber.gameObject.SetActive(pages.Count > 1);
        }

        private void Open()
        {
            if (!pause.OpenPage(Close)) return;
            panel.SetActive(true);
            SelectPage(0);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(back.gameObject);
        }

        private void Close()
        {
            panel.SetActive(false);
            pause.ClosePage();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(open.gameObject);
        }

        private void SelectPage(int index)
        {
            page = (index + pages.Count) % pages.Count;
            pageNumber.text = $"{page + 1} / {pages.Count}";
            (AchievementConfig config, int start) = pages[page];
            string id = config.achievementId;
            (int done, int total) = manager.GetProgress(id);
            float progress = (float)done / total;
            title.text = StoryLanguage.ResolveUI("UI.Statistics." + id, config.title);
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
                label.rectTransform.anchoredPosition += new Vector2(i / Rows * 516, -(i % Rows) * 44);
                entries.Add((label, label.transform.GetChild(check.transform.GetSiblingIndex()).gameObject));
            }
            for (int i = 0; i < entries.Count; i++)
            {
                (TMP_Text label, GameObject mark) = entries[i];
                label.gameObject.SetActive(i < amount);
                if (i >= amount) continue;
                string variable = config.conditions[start + i].variableId;
                bool earned = manager.IsCompleted(id, start + i);
                label.text = StoryLanguage.ResolveUI("UI.Statistics." + id + "." + variable, config.bank.Find(variable).Name);
                label.color = earned ? new Color(0.55f, 0.9f, 0.78f) : Color.white;
                mark.SetActive(earned);
            }
        }
    }
}
