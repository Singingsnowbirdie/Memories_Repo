using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Memories.Contracts;
using Memories.Gameplay.UI;
using UnityEngine;
using XNode;

namespace Memories.Gameplay.Memories
{
    public sealed class MemoryPresenter : IDisposable
    {
        private readonly MemoryCollection collection;
        private readonly GameplayModeState state;
        private readonly IMemoryView view;
        private readonly IPauseInput input;
        private readonly IMemoryMusic music;
        private readonly IMemorySound sounds;
        private readonly StoryTextPresenter texts;
        private CancellationTokenSource playback;
        private string currentId;
        private MemoryGraph currentGraph;
        private bool returnToPause;
        public event Action Closed;
        private bool disposed;
        private bool showingFrame, advanceRequested;
        private UniTaskCompletionSource firstFrame;
        private UniTaskCompletionSource finished;
        private int exitHolds;

        public IDisposable HoldExit()
        {
            var source = playback;
            if (source == null) throw new InvalidOperationException("No comic is playing.");
            exitHolds++;
            return new ExitHold(() => { if (playback == source) exitHolds--; });
        }

        private sealed class ExitHold : IDisposable
        {
            private Action release;
            public ExitHold(Action release) => this.release = release;
            public void Dispose() { var action = release; release = null; action?.Invoke(); }
        }

        public UniTask WaitForFirstFrameAsync(CancellationToken token) =>
            (firstFrame?.Task ?? UniTask.CompletedTask).AttachExternalCancellation(token);
        public UniTask WaitForCompletionAsync(CancellationToken token) =>
            (finished?.Task ?? UniTask.CompletedTask).AttachExternalCancellation(token);
        public bool IsPlaying => playback != null;
        public bool HasCollected(string id) => collection.Contains(id);
        public bool CanStartPlayback => !disposed && state.Mode == GameplayMode.Playing;

        public MemoryPresenter(MemoryCollection collection, GameplayModeState state, IMemoryView view, IPauseInput input, IMemoryMusic music, IMemorySound sounds, StoryTextPresenter texts = null)
        {
            this.collection = collection;
            this.state = state;
            this.view = view;
            this.input = input;
            this.music = music;
            this.sounds = sounds;
            this.texts = texts;
            input.PauseRequested += OnEscape;
            if (input is IAdvanceInput advanceInput) advanceInput.AdvanceRequested += AdvanceFrame;
            view.Hide();
        }

        public bool CanOpen(string id, bool allowReplay = false) => CanStartPlayback && !string.IsNullOrWhiteSpace(id)
            && (allowReplay || !collection.Contains(id));

        public bool Open(string id, MemoryGraph graph, bool allowReplay = false)
        {
            if (!CanOpen(id, allowReplay)) return false;
            return StartPlayback(id, graph, false);
        }

        public bool ReplayFromCollection(string id)
        {
            if (disposed || IsPlaying || state.Mode != GameplayMode.Paused) return false;
            foreach (var memory in collection.Memories)
                if (memory.Id == id) return StartPlayback(id, memory.Graph, true);
            return false;
        }

        private bool StartPlayback(string id, MemoryGraph graph, bool fromPause)
        {
            if (graph == null) { Debug.LogWarning("Осколку не назначен граф воспоминания."); return false; }
            if (!graph.TryGetSequence(out var frames, out var error))
            { Debug.LogWarning("Воспоминание не запущено: " + error, graph); return false; }
            if (fromPause ? !state.TrySwitch(GameplayMode.Paused, GameplayMode.Reading) : !state.TryEnter(GameplayMode.Reading)) return false;
            if (!fromPause) texts?.Stop();
            currentId = id;
            currentGraph = graph;
            returnToPause = fromPause;
            playback = new CancellationTokenSource();
            exitHolds = 0;
            firstFrame = new UniTaskCompletionSource();
            finished = new UniTaskCompletionSource();
            PlayAsync(frames, playback).Forget();
            return true;
        }

        private async UniTask PlayAsync(List<Node> frames, CancellationTokenSource source)
        {
            var visible = firstFrame;
            var completion = finished;
            bool completed = false;
            try
            {
                view.Show();
                foreach (var step in frames)
                {
                    source.Token.ThrowIfCancellationRequested();
                    if (step is MemoryMusicNode musicNode)
                    {
                        music.Execute(musicNode);
                        continue;
                    }
                    if (step is MemorySoundNode soundNode)
                    {
                        var sound = sounds.PlayAsync(soundNode, source.Token);
                        if (soundNode.WaitForCompletion) await sound;
                        else sound.Forget();
                        continue;
                    }
                    var frame = (MemoryFrameNode)step;
                    advanceRequested = false;
                    showingFrame = true;
                    await view.ShowFrameAsync(frame, source.Token);
                    // Let the completed first-frame transition reach the screen before scene work starts.
                    if (visible.Task.Status == UniTaskStatus.Pending)
                    {
                        await UniTask.NextFrame(cancellationToken: source.Token);
                        visible.TrySetResult();
                    }
                    float elapsed = 0;
                    while (!advanceRequested && elapsed < frame.DisplayDuration)
                    {
                        await UniTask.NextFrame(cancellationToken: source.Token);
                        elapsed += Time.unscaledDeltaTime;
                    }
                    showingFrame = false;
                }
                source.Token.ThrowIfCancellationRequested();
                // Background graph work may delay closing, never navigation between frames.
                await UniTask.WaitUntil(() => exitHolds == 0, cancellationToken: source.Token);
                completed = true;
            }
            catch (OperationCanceledException) { }
            catch (Exception exception) { Debug.LogException(exception); }
            finally
            {
                visible.TrySetCanceled();
                showingFrame = false;
                if (playback == source)
                {
                    playback = null;
                    if (completed && !returnToPause) collection.Collect(currentId, currentGraph);
                    currentId = null;
                    currentGraph = null;
                    music.StopImmediately();
                    sounds.StopAll();
                    view.Hide();
                    RestoreMode(true);
                    Closed?.Invoke();
                }
                source.Dispose();
                completion.TrySetResult();
            }
        }

        private void OnEscape()
        {
            if (IsPlaying && exitHolds == 0 && collection.Contains(currentId)) Close();
        }

        private void AdvanceFrame()
        {
            if (IsPlaying && showingFrame) advanceRequested = true;
        }

        // Программная отмена остаётся доступной для завершения работы и отмены реакций.
        public void Close() => Cancel(true);

        private void Cancel(bool restoreControl)
        {
            if (playback == null) return;
            var source = playback;
            playback = null;
            currentId = null;
            currentGraph = null;
            source.Cancel();
            music.StopImmediately();
            sounds.StopAll();
            view.Hide();
            RestoreMode(restoreControl);
            if (!disposed) Closed?.Invoke();
        }

        private void RestoreMode(bool restoreControl)
        {
            if (returnToPause && !disposed) state.TrySwitch(GameplayMode.Reading, GameplayMode.Paused);
            else state.Exit(GameplayMode.Reading, restoreControl);
            returnToPause = false;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            input.PauseRequested -= OnEscape;
            if (input is IAdvanceInput advanceInput) advanceInput.AdvanceRequested -= AdvanceFrame;
            Cancel(false);
        }
    }
}
