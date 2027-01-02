using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using TMPro;

namespace Memories.Gameplay.UI
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class StoryTextView : MonoBehaviour, IStoryTextView
    {
        [SerializeField, Min(0)] private float textFadeDuration = .15f;
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform panel;
        [SerializeField] private TextMeshProUGUI caption;
        [SerializeField] private CanvasGroup textGroup;
        private CanvasGroup panelGroup;
        private CancellationTokenSource enabledLifetime;
        private int animationVersion;
        public static bool ReticleUnlocked { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetSession()
        {
            ReticleUnlocked = false;
        }

        public static void BeginSession(bool directLocationStart)
        {
            ReticleUnlocked = directLocationStart;
        }

        public CancellationToken LifetimeToken => enabledLifetime?.Token ?? new CancellationToken(true);

        private void Awake()
        {
            panelGroup = panel.GetComponent<CanvasGroup>();
            HideImmediately();
        }

        private string currentKey, originalText;

        private void OnEnable()
        {
            enabledLifetime = new CancellationTokenSource();
            StoryLanguage.Changed += RefreshCaption;
        }

        private void OnDisable()
        {
            StoryLanguage.Changed -= RefreshCaption;
            enabledLifetime?.Cancel();
            enabledLifetime?.Dispose();
            enabledLifetime = null;
            HideImmediately();
        }

        public async UniTask ShowAsync(string text, CancellationToken token, string localizationKey = null)
        {
            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, LifetimeToken);
            token = linked.Token;
            token.ThrowIfCancellationRequested();
            int version = ++animationVersion;
            canvas.enabled = true;
            SetText(text, localizationKey);
            ReticleUnlocked = true;
            textGroup.alpha = 1;
            await Animate(textFadeDuration, t => panelGroup.alpha = t, version, token);
        }

        public async UniTask ChangeTextAsync(string text, CancellationToken token, string localizationKey = null)
        {
            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, LifetimeToken);
            token = linked.Token;
            token.ThrowIfCancellationRequested();
            int version = ++animationVersion;
            float from = textGroup.alpha;
            if (from > 0)
                await Animate(textFadeDuration, t => textGroup.alpha = Mathf.Lerp(from, 0, t), version, token);
            SetText(text, localizationKey);
            if (!string.IsNullOrEmpty(text))
                await Animate(textFadeDuration, t => textGroup.alpha = t, version, token);
        }

        public async UniTask HideAsync(CancellationToken token)
        {
            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, LifetimeToken);
            int version = ++animationVersion;
            float from = panelGroup.alpha;
            await Animate(textFadeDuration, t => panelGroup.alpha = Mathf.Lerp(from, 0, t), version, linked.Token);
            HideImmediately();
        }

        private void SetText(string text, string localizationKey = null)
        {
            originalText = text;
            currentKey = localizationKey;
            RefreshCaption();
        }

        private void RefreshCaption()
        {
            caption.text = StoryLanguage.Resolve(currentKey, originalText);
            Canvas.ForceUpdateCanvases();
        }

        private async UniTask Animate(float duration, Action<float> update, int version, CancellationToken token)
        {
            float elapsed = 0;
            while (elapsed < duration)
            {
                await UniTask.NextFrame(cancellationToken: token);
                token.ThrowIfCancellationRequested();
                if (version != animationVersion) throw new OperationCanceledException();
                elapsed += Time.deltaTime;
                update(Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / duration)));
            }
            token.ThrowIfCancellationRequested();
            if (version != animationVersion) throw new OperationCanceledException();
            update(1);
        }

        public void HideImmediately()
        {
            animationVersion++;
            if (canvas == null) return;
            canvas.enabled = false;
            panelGroup.alpha = 0;
            currentKey = null;
            originalText = string.Empty;
            caption.text = string.Empty;
            textGroup.alpha = 0;
        }
    }
}
