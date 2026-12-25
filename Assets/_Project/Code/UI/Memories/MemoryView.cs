using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Memories.Gameplay.Memories;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Memories.Gameplay.UI
{
    public sealed class MemoryView : MonoBehaviour, IMemoryView
    {
        [System.Serializable]
        private sealed class Layer
        {
            public CanvasGroup Group = null;
            public RawImage Image = null;
            public TextMeshProUGUI Text = null;
        }
        [SerializeField] private GameObject panel;
        [SerializeField] private Layer front, back;
        private readonly List<RawImage> overlays = new List<RawImage>();
        private int overlayCount;
        private TextMeshProUGUI previousCaption;
        private bool hasFrame;

        private void Awake() => Hide();

        public void Show()
        {
            ResetLayers();
            panel.SetActive(true);
        }

        public async UniTask ShowFrameAsync(MemoryFrameNode frame, CancellationToken token)
        {
            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, this.GetCancellationTokenOnDestroy());
            token = linked.Token;
            token.ThrowIfCancellationRequested();
            float duration = frame.TransitionDuration;
            if (frame.Transition == MemoryFrameTransition.FadeThroughBackground && hasFrame)
            {
                if (overlayCount > 0)
                {
                    duration *= .5f;
                    await FadeOutOverlaysAsync(duration, token);
                }
                await ShowOverlayAsync(frame, duration, token);
                return;
            }
            if (frame.Transition == MemoryFrameTransition.FadeOverPrevious && hasFrame)
            {
                await ShowOverlayAsync(frame, duration, token);
                return;
            }
            SetContent(back.Image, back.Text, frame);
            back.Group.transform.SetAsLastSibling();
            back.Group.alpha = 0;
            if (frame.Transition == MemoryFrameTransition.Instant || duration <= 0)
            {
                front.Group.alpha = 0;
                back.Group.alpha = 1;
            }
            else if (frame.Transition == MemoryFrameTransition.FadeThroughBlack)
            {
                if (hasFrame) await Fade(front.Group, 1, 0, duration * .5f, token);
                await Fade(back.Group, 0, 1, hasFrame ? duration * .5f : duration, token);
            }
            else
            {
                await Fade(back.Group, 0, 1, duration, token);
            }
            token.ThrowIfCancellationRequested();
            ClearOverlays();
            front.Group.alpha = 0;
            back.Group.alpha = 1;
            Layer old = front;
            front = back;
            back = old;
            back.Image.texture = null;
            back.Text.text = "";
            hasFrame = true;
        }

        private static void SetContent(RawImage image, TextMeshProUGUI caption, MemoryFrameNode frame)
        {
            image.texture = frame.Image;
            float scale = Mathf.Min(1760f / frame.Image.width, 800f / frame.Image.height);
            image.rectTransform.sizeDelta = new Vector2(frame.Image.width * scale, frame.Image.height * scale);
            caption.text = StoryLanguage.ResolveMemory(frame.LocalizationKey, frame.Text);
            caption.gameObject.SetActive(!string.IsNullOrEmpty(frame.Text));
            caption.color = Color.white;
        }

        // Рисунок остаётся в том же слое и после окончания фейда.
        private async UniTask ShowOverlayAsync(MemoryFrameNode frame, float duration, CancellationToken token)
        {
            if (overlayCount == overlays.Count)
                overlays.Add(Instantiate(front.Image, front.Image.transform.parent, false));
            RawImage image = overlays[overlayCount++];
            image.transform.SetParent(front.Image.transform.parent, false);
            image.transform.SetAsLastSibling();
            image.enabled = true;
            if (previousCaption == null)
                previousCaption = Instantiate(front.Text, front.Text.transform.parent, false);
            previousCaption.transform.SetParent(front.Text.transform.parent, false);
            previousCaption.text = front.Text.text;
            previousCaption.gameObject.SetActive(front.Text.gameObject.activeSelf);
            SetContent(image, front.Text, frame);
            float elapsed = 0;
            while (elapsed < duration)
            {
                float t = elapsed / duration;
                image.color = new Color(1, 1, 1, t);
                front.Text.alpha = t;
                previousCaption.alpha = 1f - t;
                await UniTask.NextFrame(cancellationToken: token);
                elapsed += Time.unscaledDeltaTime;
            }
            image.color = Color.white;
            front.Text.alpha = 1;
            previousCaption.gameObject.SetActive(false);
        }

        private static async UniTask Fade(CanvasGroup group, float from, float to, float duration, CancellationToken token)
        {
            float elapsed = 0;
            group.alpha = from;
            while (elapsed < duration)
            {
                await UniTask.NextFrame(cancellationToken: token);
                elapsed += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, elapsed / duration);
            }
        }

        private async UniTask FadeOutOverlaysAsync(float duration, CancellationToken token)
        {
            float elapsed = 0;
            while (elapsed < duration)
            {
                await UniTask.NextFrame(cancellationToken: token);
                elapsed += Time.unscaledDeltaTime;
                float alpha = 1f - Mathf.Clamp01(elapsed / duration);
                for (int i = 0; i < overlayCount; i++)
                    overlays[i].color = new Color(1, 1, 1, alpha);
                front.Text.alpha = alpha;
            }
            ClearOverlays();
            front.Text.gameObject.SetActive(false);
        }

        private void ClearOverlays()
        {
            for (int i = 0; i < overlayCount; i++)
            {
                overlays[i].enabled = false;
                overlays[i].texture = null;
            }
            overlayCount = 0;
            if (previousCaption != null) previousCaption.gameObject.SetActive(false);
        }

        private void ResetLayers()
        {
            ClearOverlays();
            hasFrame = false;
            foreach (Layer layer in new[] { front, back })
            {
                layer.Group.alpha = 0;
                layer.Image.texture = null;
                layer.Text.text = "";
                layer.Text.color = Color.white;
            }
        }

        public void Hide()
        {
            panel.SetActive(false);
            ResetLayers();
        }
    }
}
