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
            SetContent(back, frame);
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
                await CrossFade(duration, token);
            }
            token.ThrowIfCancellationRequested();
            front.Group.alpha = 0;
            back.Group.alpha = 1;
            Layer old = front;
            front = back;
            back = old;
            back.Image.texture = null;
            back.Text.text = "";
            hasFrame = true;
        }

        private static void SetContent(Layer layer, MemoryFrameNode frame)
        {
            layer.Image.texture = frame.Image;
            float scale = Mathf.Min(1760f / frame.Image.width, 800f / frame.Image.height);
            layer.Image.rectTransform.sizeDelta = new Vector2(frame.Image.width * scale, frame.Image.height * scale);
            layer.Text.text = frame.Text;
            layer.Text.gameObject.SetActive(!string.IsNullOrEmpty(frame.Text));
            layer.Text.color = Color.white;
        }

        private async UniTask CrossFade(float duration, CancellationToken token)
        {
            float elapsed = 0;
            while (elapsed < duration)
            {
                await UniTask.NextFrame(cancellationToken: token);
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                back.Group.alpha = t;
            }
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

        private void ResetLayers()
        {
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
