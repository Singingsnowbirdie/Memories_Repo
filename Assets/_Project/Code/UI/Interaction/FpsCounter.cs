using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Memories.Gameplay.UI
{
    public sealed class FpsCounter : MonoBehaviour
    {
        private const double SampleInterval = 0.5;
        private TextMeshProUGUI label;
        private double sampleStart;
        private int frames;

        private void Awake()
        {
            GameObject overlay = new GameObject("FPS overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            overlay.transform.SetParent(transform, false);
            Canvas canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            CanvasScaler scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject panel = new GameObject("FPS", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(overlay.transform, false);
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0, 1);
            panelRect.pivot = new Vector2(0, 1);
            panelRect.anchoredPosition = new Vector2(12, -12);
            panelRect.sizeDelta = new Vector2(260, 38);
            Image background = panel.GetComponent<Image>();
            background.color = new Color(0, 0, 0, 0.7f);
            background.raycastTarget = false;

            GameObject text = new GameObject("Value", typeof(RectTransform), typeof(TextMeshProUGUI));
            text.transform.SetParent(panel.transform, false);
            label = text.GetComponent<TextMeshProUGUI>();
            label.font = Resources.Load<TMP_FontAsset>("InteractionHudFont");
            label.fontSize = 22;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.raycastTarget = false;
            label.text = "FPS: —";
            RectTransform textRect = label.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(10, 0);
            textRect.offsetMax = new Vector2(-10, 0);
            sampleStart = Time.realtimeSinceStartupAsDouble;
        }

        private void Update()
        {
            frames++;
            double now = Time.realtimeSinceStartupAsDouble;
            double elapsed = now - sampleStart;
            if (elapsed < SampleInterval) return;
            label.SetText("FPS: {0:0} | {1:1} ms", (float)(frames / elapsed), (float)(elapsed * 1000 / frames));
            frames = 0;
            sampleStart = now;
        }
    }
}
