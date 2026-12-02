using R3;
using System;
using System.Collections.Generic;
using Memories.Gameplay.Interaction;
using UnityEngine;
using UnityEngine.UI;

namespace Memories.Gameplay.UI
{
    public sealed class InventoryHud : MonoBehaviour
    {
        private IDisposable subscription;
        private QuestInventory inventory;
        private GameplayModeState mode;
        [SerializeField] private RectTransform panel;
        private const float SlideDuration = .8f;
        private float slideProgress;
        private readonly List<GameObject> rows = new List<GameObject>();

        public void Initialize(QuestInventory inventory, GameplayModeState mode)
        {
            this.inventory = inventory;
            this.mode = mode;
            panel.anchoredPosition = new Vector2(-panel.sizeDelta.x, 0);
            subscription?.Dispose();
            subscription = Observable.FromEvent(h => inventory.Changed += h, h => inventory.Changed -= h)
                .Subscribe(_ => Refresh());
            Refresh();
        }

        private void LateUpdate()
        {
            if (inventory == null || mode == null) return;
            panel.gameObject.SetActive(inventory.Items.Count > 0 && mode.Mode == GameplayMode.Playing);
            if (!panel.gameObject.activeSelf) return;
            slideProgress = Mathf.Min(1, slideProgress + Time.deltaTime / SlideDuration);
            panel.anchoredPosition = new Vector2(
                Mathf.Lerp(-panel.sizeDelta.x, 24, Mathf.SmoothStep(0, 1, slideProgress)), 0);
        }

        private void Refresh()
        {
            foreach (GameObject row in rows) { row.SetActive(false); Destroy(row); }
            rows.Clear();
            panel.gameObject.SetActive(inventory.Items.Count > 0 && mode.Mode == GameplayMode.Playing);
            if (inventory.Items.Count == 0)
            {
                slideProgress = 0;
                panel.anchoredPosition = new Vector2(-panel.sizeDelta.x, 0);
                return;
            }
            float rowHeight = Mathf.Min(136, 816f / Mathf.Max(1, inventory.Items.Count));
            panel.sizeDelta = new Vector2(120, inventory.Items.Count * rowHeight);
            for (int i = 0; i < inventory.Items.Count; i++)
            {
                QuestItem item = inventory.Items[i];
                float y = -i * rowHeight;
                float iconSize = Mathf.Min(120, rowHeight - 16);
                RectTransform icon = Rect(panel, "Item icon", new Vector2(iconSize, iconSize));
                icon.anchoredPosition = new Vector2(0, y - (rowHeight - iconSize) * .5f);
                Image image = icon.gameObject.AddComponent<Image>();
                image.sprite = item.Icon;
                image.preserveAspect = true;
                image.color = item.Icon != null ? Color.white : Color.clear;
                image.raycastTarget = false;
                rows.Add(icon.gameObject);
            }
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 size)
        {
            RectTransform rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = size;
            return rect;
        }

        private void OnDestroy()
        {
            subscription?.Dispose();
        }
    }
}
