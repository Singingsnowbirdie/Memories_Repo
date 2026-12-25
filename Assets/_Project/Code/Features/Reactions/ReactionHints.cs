using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Memories.Gameplay.Memories;
using UnityEngine;

namespace Memories.Gameplay.Reactions
{
    // Хранит активные подсказки источника и запускает их по запросу игрока.
    internal sealed class ReactionHints
    {
        private readonly ReactionRunner runner;
        private readonly ReactionManager manager;
        private readonly CancellationToken sessionToken;
        private readonly MemoryPresenter memories;
        private readonly UnityEngine.Object owner;
        private readonly ReactionObjectBinding[] objectBindings;
        private readonly CustomReactionBinding[] customReactions;

        internal ReactionHints(ReactionRunner runner, ReactionManager manager, CancellationToken sessionToken,
            MemoryPresenter memories, UnityEngine.Object owner,
            ReactionObjectBinding[] objectBindings, CustomReactionBinding[] customReactions)
        {
            this.runner = runner;
            this.manager = manager;
            this.sessionToken = sessionToken;
            this.memories = memories;
            this.owner = owner;
            this.objectBindings = objectBindings;
            this.customReactions = customReactions;
        }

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
        }

        internal void Finished(ReactionRunner child) => hintRuns.Remove(child);

        internal bool BelongsTo(string path) =>
            owner is Component component && component != null && component.gameObject.scene.path == path;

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
        }

        public void Start(ReactionNode action)
        {
            if (sessionToken.IsCancellationRequested || !(owner is Component component) || component == null ||
                manager.HasLocationHint(component.gameObject.scene.path)) return;
            SetHintActive(action.HintId, true);
            manager.RegisterHint(this, action);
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

    }
}
