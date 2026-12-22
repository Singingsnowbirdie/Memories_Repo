using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Memories.Contracts;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.Memories;
using Memories.Gameplay.UI;
using UnityEngine;

namespace Memories.Gameplay.Reactions
{
    // Lives in Bootstrap for the whole gameplay session, independently of loaded locations.
    public sealed class ReactionManager : IDisposable
    {
        private sealed class Binding
        {
            public ReactionGraph Graph;
            public ReactionRunner Runner;
        }

        private readonly Dictionary<UnityEngine.Object, Binding> bindings = new();
        private readonly HashSet<ReactionRunner> executions = new();
        private readonly Dictionary<ReactionGraph, ReactionGraphBinding> registeredGraphs = new();
        private readonly CancellationTokenSource shutdown = new();
        private readonly CancellationToken sessionToken;
        private readonly ReactionRunnerFactory runnerFactory;
        private readonly List<(ReactionHints Source, ReactionNode Action)> manualHints = new();
        private readonly Func<string> currentHintScene;
        internal string ManualHintScene { get; }
        private bool disposed;

        public int ActiveExecutionCount => executions.Count;
        internal HintFrequencySettings HintSettings { get; }

        public ReactionManager(StoryTextPresenter texts, MemoryPresenter memories, ILocationTransition locations,
            QuestInventory inventory, CustomVariableStore variables, PlayerLookAction playerLook, GameplayModeState gameplayMode,
            HintFrequencySettings hintSettings, string manualHintScene, Func<string> currentHintScene)
        {
            ManualHintScene = manualHintScene;
            this.currentHintScene = currentHintScene;
            HintSettings = hintSettings;
            sessionToken = shutdown.Token;
            runnerFactory = new ReactionRunnerFactory(this, sessionToken, texts, memories, locations,
                inventory, variables, playerLook, gameplayMode);
        }

        internal void RegisterHint(ReactionHints source, ReactionNode action)
        {
            UnregisterHints(source, action.HintId);
            manualHints.Add((source, action));
        }

        internal void UnregisterHints(ReactionHints source, string id = null) =>
            manualHints.RemoveAll(entry => entry.Source == source && (id == null || entry.Action.HintId == id));

        private readonly Dictionary<string, Component> locationHints = new();

        internal bool HasLocationHint(string path) =>
            path != null && locationHints.TryGetValue(path, out Component source) && source != null;

        public void BindLocationHint(Component source, ReactionGraph graph)
        {
            if (graph == null) return;
            Bind(source, graph);
            locationHints[source.gameObject.scene.path] = source;
        }

        internal bool CanRequestHint
        {
            get
            {
                if (disposed) return false;
                string path = currentHintScene();
                return HasLocationHint(path) || (path == ManualHintScene && manualHints.Count > 0);
            }
        }

        internal void RequestHint()
        {
            if (!CanRequestHint) return;
            if (locationHints.TryGetValue(currentHintScene(), out Component locationHint) && locationHint != null)
            {
                TryRun(locationHint, manualHint: true);
                return;
            }
            // Завершённая цель может сразу выполнить StopHints. В этом случае пробуем предыдущую.
            for (int i = manualHints.Count - 1; i >= 0; i--)
            {
                (ReactionHints source, ReactionNode action) = manualHints[i];
                if (source.TryShowHint(action)) return;
            }
        }

        public void Bind(UnityEngine.Object source, ReactionGraph graph,
            ReactionObjectBinding[] objects = null, CustomReactionBinding[] customReactions = null)
        {
            if (disposed) throw new ObjectDisposedException(nameof(ReactionManager));
            if (ReferenceEquals(source, null)) throw new ArgumentNullException(nameof(source));
            if (bindings.TryGetValue(source, out Binding existing))
            {
                if (existing.Graph != graph) throw new InvalidOperationException("A reaction source is already bound to another graph.");
                return;
            }
            bindings.Add(source, new Binding { Graph = graph, Runner = CreateRunner(source, objects, customReactions) });
        }

        public bool CanRun(UnityEngine.Object source) => !disposed && TryGet(source, out Binding binding) && binding.Runner.CanRun(binding.Graph);
        public void RegisterGraph(ReactionGraphBinding source, ReactionGraph graph,
            ReactionObjectBinding[] objects = null, CustomReactionBinding[] customReactions = null)
        {
            if (disposed) throw new ObjectDisposedException(nameof(ReactionManager));
            if (source == null || graph == null) throw new ArgumentException("Назначьте граф и его привязки.");
            if (registeredGraphs.TryGetValue(graph, out ReactionGraphBinding existing) && existing != null && existing != source)
                throw new InvalidOperationException("Несколько наборов привязок вызываемого графа: " + graph.name);
            Bind(source, graph, objects, customReactions);
            registeredGraphs[graph] = source;
        }

        public bool TryRunGraph(ReactionGraph graph, bool manualHint = false)
        {
            if (disposed || graph == null || !registeredGraphs.TryGetValue(graph, out ReactionGraphBinding source) ||
                source == null || !source.isActiveAndEnabled) return false;
            return TryRun(source, allowDuringMemory: true, manualHint: manualHint);
        }
        public bool TryRun(UnityEngine.Object source, bool allowDuringMemory = false, bool manualHint = false,
            Action onCompleted = null) =>
            !disposed && TryGet(source, out Binding binding) &&
            binding.Runner.TryRun(binding.Graph, allowDuringMemory, manualHint, onCompleted);
        public bool IsRunning(UnityEngine.Object source) => TryGet(source, out Binding binding) && binding.Runner.IsRunning;
        public string CaptureHints(UnityEngine.Object source) => TryGet(source, out Binding binding) ? binding.Runner.CaptureHints() : "";
        public void RestoreHints(UnityEngine.Object source, string state)
        {
            if (!disposed && TryGet(source, out Binding binding)) binding.Runner.RestoreHints(binding.Graph, state);
        }
        public void Stop(UnityEngine.Object source)
        {
            if (TryGet(source, out Binding binding)) binding.Runner.Stop();
        }
        public void StopAll()
        {
            foreach (Binding binding in bindings.Values.ToArray()) binding.Runner.Stop();
            foreach (ReactionRunner execution in executions.ToArray()) execution.Stop();
        }

        private bool TryGet(UnityEngine.Object source, out Binding binding)
        {
            binding = null;
            // Destroyed Unity objects remain valid invocation IDs until this session ends.
            return !ReferenceEquals(source, null) && bindings.TryGetValue(source, out binding);
        }

        internal ReactionRunner CreateRunner(UnityEngine.Object source, ReactionObjectBinding[] objects, CustomReactionBinding[] customReactions) =>
            runnerFactory.Create(source, objects, customReactions);
        internal void Started(ReactionRunner execution) => executions.Add(execution);
        internal void Finished(ReactionRunner execution) => executions.Remove(execution);

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            try { shutdown.Cancel(); StopAll(); }
            finally { shutdown.Dispose(); bindings.Clear(); registeredGraphs.Clear(); }
        }
    }
}
