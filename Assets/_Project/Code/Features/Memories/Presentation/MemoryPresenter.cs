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
        private int diagnosticFrame;

        [System.Diagnostics.Conditional("MEMORIES_MEMORY_DIAGNOSTICS")]
        private void TraceMemory(string message) => Debug.Log(
            $"[MemoryDiag][Comic] t={Time.realtimeSinceStartupAsDouble:F3} frame={Time.frameCount} id={currentId} page={diagnosticFrame} showing={showingFrame} advance={advanceRequested} holds={exitHolds} {message}");

        public IDisposable HoldExit()
        {
            CancellationTokenSource source = playback;
            if (source == null) throw new InvalidOperationException("No comic is playing.");
            exitHolds++;
            TraceMemory("HoldExit acquired");
            return new ExitHold(() => { if (playback == source) { exitHolds--; TraceMemory("HoldExit released"); } });
        }

        private sealed class ExitHold : IDisposable
        {
            private Action release;
            public ExitHold(Action release) => this.release = release;
            public void Dispose() { Action action = release; release = null; action?.Invoke(); }
        }

        public UniTask WaitForFirstFrameAsync(CancellationToken token) =>
            (firstFrame?.Task ?? UniTask.CompletedTask).AttachExternalCancellation(token);
        public UniTask WaitForCompletionAsync(CancellationToken token) =>
            (finished?.Task ?? UniTask.CompletedTask).AttachExternalCancellation(token);
        public bool IsPlaying => playback != null;
        public bool HasCollected(string id) => collection.Contains(id);
        public bool CanStartPlayback => !disposed && state.Mode == GameplayMode.Playing;

        public MemoryPresenter(MemoryCollection collection, GameplayModeState state, IMemoryView view, IPauseInput input, IMemorySound sounds, StoryTextPresenter texts = null)
        {
            this.collection = collection;
            this.state = state;
            this.view = view;
            this.input = input;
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
            foreach (MemoryCollection.FoundMemory memory in collection.Memories)
                if (memory.Id == id) return StartPlayback(id, memory.Graph, true);
            return false;
        }

        private bool StartPlayback(string id, MemoryGraph graph, bool fromPause)
        {
            if (graph == null) { Debug.LogWarning("Осколку не назначен граф воспоминания."); return false; }
            if (!graph.TryGetSequence(out List<Node> frames, out string error))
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
            // Нулевой кадр нужен только комиксу у телевизора, в том числе при повторном просмотре.
            MemoryFrameNode background = id == "house-tv-baseball"
                ? Resources.Load<MemoryFrameNode>("MemoryFrameZero")
                : null;
            diagnosticFrame = 0;
            if (background != null && background.Image != null)
            {
                frames.Insert(0, background);
                diagnosticFrame = -1;
            }
            TraceMemory($"Start graph={graph.name} advanceInput={input is IAdvanceInput}");
            PlayAsync(frames, playback).Forget();
            return true;
        }

        private async UniTask PlayAsync(List<Node> frames, CancellationTokenSource source)
        {
            UniTaskCompletionSource visible = firstFrame;
            UniTaskCompletionSource completion = finished;
            bool completed = false;
            try
            {
                view.Show();
                foreach (Node step in frames)
                {
                    source.Token.ThrowIfCancellationRequested();
                    if (step is MemoryMusicNode)
                    {
                        // Legacy music nodes do not interrupt the location soundtrack.
                        continue;
                    }
                    if (step is MemorySoundNode soundNode)
                    {
                        TraceMemory($"Sound begin wait={soundNode.WaitForCompletion}");
                        UniTask sound = sounds.PlayAsync(soundNode, source.Token);
                        if (soundNode.WaitForCompletion) await sound;
                        else sound.Forget();
                        TraceMemory("Sound node passed");
                        continue;
                    }
                    MemoryFrameNode frame = (MemoryFrameNode)step;
                    diagnosticFrame++;
                    advanceRequested = false;
                    showingFrame = true;
                    double transitionStarted = Time.realtimeSinceStartupAsDouble;
                    TraceMemory($"Transition begin type={frame.Transition} duration={frame.TransitionDuration} display={frame.DisplayDuration}");
                    await view.ShowFrameAsync(frame, source.Token);
                    TraceMemory($"Transition end elapsed={Time.realtimeSinceStartupAsDouble - transitionStarted:F3}s");
                    // Let the completed first-frame transition reach the screen before scene work starts.
                    if (visible.Task.Status == UniTaskStatus.Pending)
                    {
                        await UniTask.NextFrame(cancellationToken: source.Token);
                        TraceMemory("FirstFrame signal begin");
                        visible.TrySetResult();
                        TraceMemory("FirstFrame signal returned");
                    }
                    float elapsed = 0;
                    while (!advanceRequested && elapsed < frame.DisplayDuration)
                    {
                        double tickStarted = Time.realtimeSinceStartupAsDouble;
                        await UniTask.NextFrame(cancellationToken: source.Token);
                        double gap = Time.realtimeSinceStartupAsDouble - tickStarted;
                        if (gap > .25) TraceMemory($"Frame-loop gap={gap:F3}s focused={Application.isFocused} delta={Time.unscaledDeltaTime:F3}");
                        elapsed += Time.unscaledDeltaTime;
                    }
                    TraceMemory($"Page finished reason={(advanceRequested ? "input" : "duration")} elapsed={elapsed:F3}");
                    showingFrame = false;
                }
                source.Token.ThrowIfCancellationRequested();
                // Background graph work may delay closing, never navigation between frames.
                TraceMemory("All pages finished; waiting for exit holds");
                await UniTask.WaitUntil(() => exitHolds == 0, cancellationToken: source.Token);
                TraceMemory("Exit ready");
                completed = true;
            }
#if UNITY_EDITOR
            // При обычной отмене Cancel уже отвязал playback. Esc пропускает только показ.
            catch (OperationCanceledException) when (playback == source && source.IsCancellationRequested)
            {
                showingFrame = false;
                await UniTask.NextFrame();
                if (playback == source)
                {
                    // Даже до первого кадра нужно дать графу запустить действия за комиксом.
                    visible.TrySetResult();
                    while (playback == source && exitHolds > 0) await UniTask.NextFrame();
                    completed = playback == source;
                }
            }
#endif
            catch (OperationCanceledException) { }
            catch (Exception exception) { Debug.LogException(exception); }
            finally
            {
                TraceMemory($"Playback finally completed={completed} canceled={source.IsCancellationRequested}");
                visible.TrySetCanceled();
                showingFrame = false;
                if (playback == source)
                {
                    playback = null;
                    if (completed && !returnToPause) collection.Collect(currentId, currentGraph);
                    currentId = null;
                    currentGraph = null;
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
#if UNITY_EDITOR
            if (Application.isPlaying && IsPlaying)
            {
                playback.Cancel();
                return;
            }
#endif
            if (IsPlaying && exitHolds == 0 && collection.Contains(currentId)) Close();
        }

        private void AdvanceFrame()
        {
            TraceMemory($"Advance received accepted={IsPlaying && showingFrame}");
            if (IsPlaying && showingFrame) advanceRequested = true;
        }

        // Программная отмена остаётся доступной для завершения работы и отмены реакций.
        public void Close() => Cancel(true);

        private void Cancel(bool restoreControl)
        {
            TraceMemory("Cancel requested");
            if (playback == null) return;
            CancellationTokenSource source = playback;
            playback = null;
            currentId = null;
            currentGraph = null;
            source.Cancel();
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
