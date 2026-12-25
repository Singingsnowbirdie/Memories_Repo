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
        [SerializeField, Min(0)] private float slideDuration = 1.5f;
        [SerializeField, Min(0)] private float initialTextDelay = .7f;
        [SerializeField, Min(0)] private float textFadeDuration = .15f;
        [SerializeField] private Canvas canvas;
        [SerializeField] private RectTransform panel;
        [SerializeField] private TextMeshProUGUI caption;
        [SerializeField] private CanvasGroup textGroup;
        private CancellationTokenSource enabledLifetime;
        private int animationVersion;
        private Vector2 visiblePosition;
        private static bool shownThisSession;
        private bool hasAppeared;
        private static bool immediateReticle;
        private static GameSaveService save;
        public static bool ReticleUnlocked => shownThisSession || immediateReticle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetSession()
        {
            save = null;
            shownThisSession = false;
            immediateReticle = false;
        }

        public static void BeginSession(bool directLocationStart, GameSaveService progress)
        {
            ResetSession();
            save = progress;
            shownThisSession = directLocationStart || progress.StoryPanelShown;
            immediateReticle = directLocationStart;
        }

        public CancellationToken LifetimeToken => enabledLifetime?.Token ?? new CancellationToken(true);

        private void Awake()
        {
            visiblePosition = panel.anchoredPosition;
            hasAppeared = shownThisSession;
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
            if (hasAppeared)
            {
                await ChangeTextAsync(text, token, localizationKey);
                return;
            }
            hasAppeared = shownThisSession = true;
            save?.MarkStoryPanelShown();
            int version = ++animationVersion;
            canvas.enabled = true;
            SetText(text, localizationKey);
            textGroup.alpha = 0;
            Vector2 hidden = HiddenPosition;
            panel.anchoredPosition = hidden;
            await Animate(slideDuration, t => panel.anchoredPosition = Vector2.Lerp(hidden, visiblePosition, t), version, token);
            await Animate(initialTextDelay, _ => { }, version, token);
            await Animate(textFadeDuration, t => textGroup.alpha = t, version, token);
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

        public UniTask HideAsync(CancellationToken token) => ChangeTextAsync(string.Empty, token);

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
            canvas.enabled = hasAppeared;
            currentKey = null;
            originalText = string.Empty;
            caption.text = string.Empty;
            textGroup.alpha = 0;
            panel.anchoredPosition = hasAppeared ? visiblePosition : HiddenPosition;
        }

        // Верхний край панели уходит за нижнюю границу родителя.
        private Vector2 HiddenPosition => new Vector2(visiblePosition.x,
            -((RectTransform)panel.parent).rect.height * Mathf.Lerp(panel.anchorMin.y, panel.anchorMax.y, panel.pivot.y)
            - panel.rect.height * (1 - panel.pivot.y));
    }
}
