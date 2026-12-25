using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Memories.Gameplay.Story;
using UnityEngine;

namespace Memories.Gameplay.UI
{
    public sealed class StoryTextPresenter : IDisposable
    {
        private sealed class Request
        {
            public StoryTextFragment[] Fragments;
            public float Pause;
            public bool Uninterruptible;
            public CancellationTokenSource Cancellation;
            public CancellationTokenRegistration Registration;
            public readonly UniTaskCompletionSource Completion = new UniTaskCompletionSource();
        }

        private readonly IStoryTextView view;
        private readonly Queue<Request> pending = new Queue<Request>();
        private readonly Queue<Request> manualHints = new Queue<Request>();
        private bool HasPending => manualHints.Count > 0 || pending.Count > 0;
        private Request Dequeue() => manualHints.Count > 0 ? manualHints.Dequeue() : pending.Dequeue();
        private readonly HashSet<Request> requests = new HashSet<Request>();
        private Request current;
        private bool pumping, disposed;
        private bool panelVisible;
        private const float MinimumReadTimeBeforeInterruption = 2f;

        public bool IsPlaying
        {
            get
            {
                foreach (Request request in requests)
                    if (!request.Cancellation.IsCancellationRequested) return true;
                return false;
            }
        }
        public bool BlocksInteractions => current != null && !current.Cancellation.IsCancellationRequested && current.Uninterruptible;

        public StoryTextPresenter(IStoryTextView view) => this.view = view;

        public UniTask ShowAsync(StoryTextGraph graph, CancellationToken token = default, bool manualHint = false)
        {
            if (disposed) throw new ObjectDisposedException(nameof(StoryTextPresenter));
            if (graph == null) throw new ArgumentNullException(nameof(graph));
            if (!graph.TryGetSequence(out List<StoryTextFragment> fragments, out string error))
                throw new ArgumentException(error, nameof(graph));
            return ShowAsync(fragments, token, graph.PauseBetweenFragments, graph.BlockInteractionsForWholeSequence, manualHint);
        }

        public UniTask ShowAsync(string text, float duration = 3f, CancellationToken token = default)
            => ShowAsync(new[] { new StoryTextFragment(text, duration) }, token);

        public UniTask ShowAsync(IReadOnlyList<StoryTextFragment> fragments, CancellationToken token = default,
            float pauseBetweenFragments = 0, bool blockInteractionsForWholeSequence = false, bool manualHint = false)
        {
            if (disposed) throw new ObjectDisposedException(nameof(StoryTextPresenter));
            if (float.IsNaN(pauseBetweenFragments) || float.IsInfinity(pauseBetweenFragments) || pauseBetweenFragments < 0)
                throw new ArgumentOutOfRangeException(nameof(pauseBetweenFragments));
            if (fragments == null) throw new ArgumentNullException(nameof(fragments));
            if (fragments.Count == 0) throw new ArgumentException("The sequence must contain at least one fragment.", nameof(fragments));
            StoryTextFragment[] snapshot = new StoryTextFragment[fragments.Count];
            for (int i = 0; i < snapshot.Length; i++)
            {
                StoryTextFragment fragment = fragments[i] ?? throw new ArgumentException("A fragment cannot be null.", nameof(fragments));
                fragment.Validate();
                snapshot[i] = new StoryTextFragment(fragment.Text, fragment.Duration, fragment.LocalizationKey);
            }
            token.ThrowIfCancellationRequested();
            view.LifetimeToken.ThrowIfCancellationRequested();
            Request request = new Request
            {
                Fragments = snapshot, Pause = pauseBetweenFragments,
                Uninterruptible = blockInteractionsForWholeSequence,
                Cancellation = CancellationTokenSource.CreateLinkedTokenSource(token, view.LifetimeToken)
            };
            // Получаем задачу до того, как обработчик очереди завершит синхронную операцию представления.
            UniTask task = request.Completion.Task.AttachExternalCancellation(request.Cancellation.Token);
            request.Registration = request.Cancellation.Token.Register(() =>
            {
                if (ReferenceEquals(current, request)) HideImmediately();
            });
            requests.Add(request);
            (manualHint ? manualHints : pending).Enqueue(request);
            if (!pumping) PumpAsync().Forget();
            return task;
        }

        private async UniTask PumpAsync()
        {
            pumping = true;
            try
            {
                while (HasPending) await PlayAsync(Dequeue());
            }
            finally
            {
                pumping = false;
                current = null;
                HideImmediately();
            }
        }

        private async UniTask PlayAsync(Request request)
        {
            Request parent = current;
            current = request;
            CancellationToken token = request.Cancellation.Token;
            Exception failure = null;
            try
            {
                token.ThrowIfCancellationRequested();
                for (int i = 0; i < request.Fragments.Length; i++)
                {
                    if (panelVisible) await view.ChangeTextAsync(request.Fragments[i].Text, token, request.Fragments[i].LocalizationKey);
                    else await view.ShowAsync(request.Fragments[i].Text, token, request.Fragments[i].LocalizationKey);
                    panelVisible = true;
                    float elapsed = 0;
                    while (elapsed < request.Fragments[i].Duration)
                    {
                        token.ThrowIfCancellationRequested();
                        if (!request.Uninterruptible && (manualHints.Count > 0 ||
                            (pending.Count > 0 && elapsed >= MinimumReadTimeBeforeInterruption))) break;
                        await UniTask.NextFrame(cancellationToken: token);
                        elapsed += Time.deltaTime;
                    }
                    // Передаём существующую панель без анимации скрытия и повторного появления.
                    while (i < request.Fragments.Length - 1 && !request.Uninterruptible && HasPending)
                    {
                        token.ThrowIfCancellationRequested();
                        await PlayAsync(Dequeue());
                    }
                    if (i == request.Fragments.Length - 1) continue;
                    if (request.Pause <= 0 && (request.Uninterruptible || !HasPending)) continue;
                    await view.ChangeTextAsync(string.Empty, token);
                    float remaining = request.Pause;
                    while (remaining > 0 || (!request.Uninterruptible && HasPending))
                    {
                        token.ThrowIfCancellationRequested();
                        if (!request.Uninterruptible && HasPending)
                        {
                            // Только одно воспроизведение управляет представлением. Приостанавливаем оставшуюся задержку родительского воспроизведения.
                            await PlayAsync(Dequeue());
                            token.ThrowIfCancellationRequested();
                            await view.ChangeTextAsync(string.Empty, token);
                            continue;
                        }
                        await UniTask.NextFrame(cancellationToken: token);
                        remaining -= Time.deltaTime;
                    }
                }
                if (parent == null && !HasPending)
                {
                    await view.HideAsync(token);
                    panelVisible = false;
                }
            }
            catch (Exception exception) { failure = exception; }
            finally
            {
                if (failure != null) HideImmediately();
                requests.Remove(request);
                request.Registration.Dispose();
                request.Cancellation.Dispose();
                current = parent;
            }
            if (failure is OperationCanceledException) request.Completion.TrySetCanceled(token);
            else if (failure != null) request.Completion.TrySetException(failure);
            else request.Completion.TrySetResult();
        }

        public void Stop()
        {
            // Отменяет активные, приостановленные и ожидающие запросы, включая ожидающие их исполнители реакций.
            foreach (Request request in new List<Request>(requests)) request.Cancellation.Cancel();
            HideImmediately();
        }

        private void HideImmediately()
        {
            panelVisible = false;
            view.HideImmediately();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Stop();
        }
    }
}
