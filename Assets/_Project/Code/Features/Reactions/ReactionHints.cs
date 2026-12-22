using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Memories.Gameplay.Memories;
using Memories.Gameplay.UI;
using UnityEngine;

namespace Memories.Gameplay.Reactions
{
    // Хранит активные подсказки источника и управляет их таймерами и запусками.
    internal sealed class ReactionHints
    {
        private readonly ReactionRunner runner;
        private readonly ReactionManager manager;
        private readonly CancellationToken sessionToken;
        private readonly StoryTextPresenter texts;
        private readonly MemoryPresenter memories;
        private readonly UnityEngine.Object owner;
        private readonly ReactionObjectBinding[] objectBindings;
        private readonly CustomReactionBinding[] customReactions;

        internal ReactionHints(ReactionRunner runner, ReactionManager manager, CancellationToken sessionToken,
            StoryTextPresenter texts, MemoryPresenter memories, UnityEngine.Object owner,
            ReactionObjectBinding[] objectBindings, CustomReactionBinding[] customReactions)
        {
            this.runner = runner;
            this.manager = manager;
            this.sessionToken = sessionToken;
            this.texts = texts;
            this.memories = memories;
            this.owner = owner;
            this.objectBindings = objectBindings;
            this.customReactions = customReactions;
        }

        private readonly Dictionary<string, CancellationTokenSource> hintTimers = new Dictionary<string, CancellationTokenSource>();
        private readonly HashSet<string> activeHints = new HashSet<string>();
        private readonly HashSet<ReactionRunner> hintRuns = new HashSet<ReactionRunner>();
        [Serializable] private sealed class HintState { public List<string> active = new List<string>(); }

        public string CaptureHints() => JsonUtility.ToJson(new HintState { active = activeHints.ToList() });

        // Возобновляем только сохранённые подсказки, без повторного запуска диалога.
        public void RestoreHints(ReactionGraph graph, string state)
        {
            if (string.IsNullOrEmpty(state) || graph == null ||
                !graph.TryGetSequence(out List<ReactionNode> actions, out _)) return;
            HintState saved = JsonUtility.FromJson<HintState>(state);
            if (saved?.active == null) return;
            foreach (ReactionNode action in actions)
                if (action.Kind == ReactionKind.StartHints && saved.active.Contains(action.HintId))
                    Start(action);
        }

        // Останавливает выполнение, сохраняя список активных подсказок для сохранения.
        public void StopAll()
        {
            manager.UnregisterHints(this);
            foreach (ReactionRunner child in hintRuns.ToArray()) child.Stop();
            StopHintTimers();
        }

        internal void Finished(ReactionRunner child) => hintRuns.Remove(child);

        private void StopHintTimers()
        {
            CancellationTokenSource[] timers = hintTimers.Values.ToArray();
            hintTimers.Clear();
            foreach (CancellationTokenSource timer in timers) timer.Cancel();
        }


        private void SetHintActive(string id, bool active)
        {
            bool changed = active ? activeHints.Add(id) : activeHints.Remove(id);
            if (!changed || !(owner is Component component) || component == null) return;
            if (component is ReactionGraphBinding binding)
            {
                Triggers.SceneEnterExitTrigger trigger = binding.GetComponentInParent<Triggers.SceneEnterExitTrigger>(true);
                if (trigger != null && trigger.OwnsBinding(binding)) component = trigger;
            }
            component.GetComponent<ObjectStateTracker>()?.Capture();
        }

        public void Stop(string id)
        {
            manager.UnregisterHints(this, id);
            SetHintActive(id, false);
            if (!hintTimers.TryGetValue(id, out CancellationTokenSource timer)) return;
            hintTimers.Remove(id);
            timer.Cancel();
        }

        public void Start(ReactionNode action)
        {
            if (sessionToken.IsCancellationRequested || hintTimers.ContainsKey(action.HintId)) return;
            if (owner is Component boundOwner && boundOwner != null && manager.HasLocationHint(boundOwner.gameObject.scene.path))
                return;
            SetHintActive(action.HintId, true);
            if (owner is Component component && component != null && component.gameObject.scene.path == manager.ManualHintScene)
            {
                manager.RegisterHint(this, action);
                return;
            }
            CancellationTokenSource timer = CancellationTokenSource.CreateLinkedTokenSource(sessionToken);
            hintTimers.Add(action.HintId, timer);
            RunHintAsync(action.HintId, action.HintGraph, action.RepeatHint, timer).Forget();
        }

        internal bool TryShowHint(ReactionNode action)
        {
            if (owner == null)
            {
                manager.UnregisterHints(this, action.HintId);
                return false;
            }
            if (runner.IsRunning || hintRuns.Count != 0 ||
                (memories != null && !memories.CanStartPlayback) || Time.timeScale <= 0) return true;

            ReactionRunner child = manager.CreateRunner(owner, objectBindings, customReactions);
            child.SetHintContext(this, action.HintId);
            hintRuns.Add(child);
            if (!child.TryRun(action.HintGraph, manualHint: true))
            {
                hintRuns.Remove(child);
                return true;
            }
            if (!activeHints.Contains(action.HintId)) return child.IsRunning || child.ShowedHintText;
            if (!action.RepeatHint) Stop(action.HintId);
            return true;
        }

        private async UniTask RunHintAsync(string id, ReactionGraph graph, bool repeat,
            CancellationTokenSource timer)
        {
            ReactionRunner child = null;
            try
            {
                do
                {
                    // Масштабируемое время останавливается в паузе и при просмотре воспоминаний.
                    float startedAt = Time.time;
                    await UniTask.WaitUntil(() => Time.time - startedAt >= manager.HintSettings.IntervalSeconds,
                        cancellationToken: timer.Token);
                    await UniTask.WaitUntil(() => !runner.IsRunning && (texts == null || !texts.IsPlaying) &&
                        (memories == null || memories.CanStartPlayback) && Time.timeScale > 0,
                        cancellationToken: timer.Token);
                    timer.Token.ThrowIfCancellationRequested();
                    child = manager.CreateRunner(owner, objectBindings, customReactions);
                    child.SetHintContext(this, id);
                    // Условия самого графа выбирают текст и завершают подсказку по кастомной переменной.
                    hintRuns.Add(child);
                    if (!child.TryRun(graph)) { hintRuns.Remove(child); return; }
                    await UniTask.WaitUntil(() => !child.IsRunning, cancellationToken: timer.Token);
                    hintRuns.Remove(child);
                    child = null;
                    if (!repeat) SetHintActive(id, false);
                } while (repeat);
            }
            catch (OperationCanceledException) { }
            catch (Exception exception) { Debug.LogException(exception, owner); }
            finally
            {
                if (hintTimers.TryGetValue(id, out CancellationTokenSource current) && current == timer) hintTimers.Remove(id);
                timer.Dispose();
            }
        }
    }
}
