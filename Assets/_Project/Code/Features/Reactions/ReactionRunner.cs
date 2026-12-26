using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Memories.Contracts;
using Memories.Gameplay.Memories;
using Memories.Gameplay.UI;
using UnityEngine;

namespace Memories.Gameplay.Reactions
{
    // Источник хранит состояние запуска; выполнение принадлежит игровой сессии, а не объекту сцены.
    internal sealed class ReactionRunner : IDisposable
    {
        private readonly StoryTextPresenter texts;
        private readonly MemoryPresenter memories;
        private readonly UnityEngine.Object owner;
        private readonly ILocationTransition locations;
        private readonly CustomVariableStore variables;
        private readonly ReactionObjectBinding[] objectBindings;
        private readonly GameplayModeState gameplayMode;
        private readonly ReactionManager manager;
        private readonly CancellationToken sessionToken;
        private bool controlsHeld;
        private CancellationTokenSource playback;
        private bool completed;
        private readonly ReactionActionExecutor actions;
        private readonly ReactionRunValidator validator;
        private readonly ReactionHints hints;
        private ReactionHints hintOwner;
        private string currentHintId;
        private bool isManualHint;
        private ReactionGraph runningGraph;
        internal bool ShowedHintText { get; private set; }
        public string CaptureHints() => hints.CaptureHints();
        public void RestoreHints(ReactionGraph graph, string state) => hints.RestoreHints(graph, state);

        internal void SetHintContext(ReactionHints owner, string id)
        {
            hintOwner = owner;
            currentHintId = id;
        }

        public bool IsRunning => playback != null;
        internal ReactionRunner(ReactionManager manager, CancellationToken sessionToken,
            StoryTextPresenter texts, MemoryPresenter memories, UnityEngine.Object owner,
            ILocationTransition locations, CustomVariableStore variables,
            ReactionObjectBinding[] objectBindings, CustomReactionBinding[] customReactions,
            GameplayModeState gameplayMode, ReactionActionExecutor actions, ReactionRunValidator validator)
        {
            this.manager = manager;
            this.sessionToken = sessionToken;
            this.texts = texts;
            this.memories = memories;
            this.owner = owner;
            this.locations = locations;
            this.variables = variables;
            this.objectBindings = objectBindings;
            this.gameplayMode = gameplayMode;
            this.actions = actions;
            this.validator = validator;
            hints = new ReactionHints(this, manager, sessionToken, memories, owner,
                objectBindings, customReactions);
        }

        public bool CanRun(ReactionGraph graph, bool allowDuringMemory = false) => !sessionToken.IsCancellationRequested && graph != null && !IsRunning &&
            !(graph.RunOnce && completed) && (memories == null || memories.CanStartPlayback ||
                (allowDuringMemory && memories.IsPlaying));
        public bool TryRun(ReactionGraph graph, bool allowDuringMemory = false, bool manualHint = false,
            Action onCompleted = null)
        {
            if (!CanRun(graph, allowDuringMemory)) return false;
            if (!validator.Validate(graph)) return false;
            runningGraph = graph;
            isManualHint = manualHint;
            ShowedHintText = false;
            playback = CancellationTokenSource.CreateLinkedTokenSource(sessionToken);
            manager.Started(this);
            RunAsync(graph, playback, onCompleted).Forget();
            return true;
        }
        public void Stop()
        {
            playback?.Cancel();
            if (hintOwner == null) hints.StopAll();
        }

        public void Dispose() => Stop();

        private async UniTask RunAsync(ReactionGraph graph, CancellationTokenSource source, Action onCompleted)
        {
            try
            {
                if (graph.nodes.OfType<ReactionStartNode>().Single().BlockControls)
                {
                    gameplayMode.BlockControls(this);
                    controlsHeld = true;
                }
                await RunPathAsync(ReactionGraph.Next(graph.nodes.OfType<ReactionStartNode>().Single()), source);
                source.Token.ThrowIfCancellationRequested();
                completed = true;
                onCompleted?.Invoke();
            }
            catch (OperationCanceledException) { }
            catch (ReactionNodeException) { } // Ошибка уже записана в месте выполнения узла.
            catch (Exception exception) { Debug.LogException(exception, owner); }
            finally
            {
                if (controlsHeld)
                {
                    gameplayMode.ReleaseControls(this);
                    controlsHeld = false;
                }
                if (playback == source) playback = null;
                manager.Finished(this);
                hintOwner?.Finished(this);
                source.Dispose();
            }
        }

        private async UniTask<Exception> RunHubBranchAsync(XNode.Node node, CancellationTokenSource source, bool checkedCustomCondition)
        {
            try { await RunPathAsync(node, source, checkedCustomCondition); return null; }
            catch (Exception exception)
            {
                source.Cancel();
                return exception;
            }
        }

        private async UniTask RunPathAsync(XNode.Node node, CancellationTokenSource source, bool checkedCustomCondition = false, Stack<XNode.Node> continuationReturns = null,
            string memoryId = null)
        {
            Stack<XNode.Node> returns = continuationReturns ?? new Stack<XNode.Node>();
            try
            {
                while (true)
                {
                    source.Token.ThrowIfCancellationRequested();
                    if (node == null)
                    {
                        if (returns.Count == 0) break;
                        node = returns.Pop();
                        continue;
                    }
                    if (node is ReactionHubNode hub)
                    {
                        await RunHubAsync(hub, source, checkedCustomCondition);
                        if (returns.Count == 0) return;
                        node = returns.Pop();
                        continue;
                    }
                    if (node is ReactionRandomNode random)
                    {
                        node = ReactionGraph.Next(random, random.SelectOutput(UnityEngine.Random.value));
                        continue;
                    }
                    if (node is ReactionConditionNode condition)
                    {
                        if (condition.Kind == ReactionConditionKind.CustomVariable)
                        {
                            if (variables == null) throw new InvalidOperationException("Нет хранилища переменных.");
                            checkedCustomCondition = true;
                        }
                        node = ReactionGraph.Next(condition, condition.SelectOutput(variables));
                        continue;
                    }
                    ReactionNode action = (ReactionNode)node;
                    validator.RequireAvailable(action);
                    if (action.Kind == ReactionKind.RunBoundGraph)
                    {
                        if (!manager.TryRunGraph(action.ReactionGraph, isManualHint))
                            throw new InvalidOperationException("Не удалось вызвать граф с собственными привязками: " + action.ReactionGraph.name);
                        node = ReactionGraph.Next(node);
                        continue;
                    }
                    if (action.Kind == ReactionKind.ReleaseControls)
                    {
                        if (controlsHeld) gameplayMode.ReleaseControls(this);
                        controlsHeld = false;
                        node = ReactionGraph.Next(node);
                        continue;
                    }
                    if (action.Kind == ReactionKind.RunGraph)
                    {
                        if (action.ReactionGraph.nodes.OfType<ReactionStartNode>().Single().BlockControls && !controlsHeld)
                        {
                            gameplayMode.BlockControls(this);
                            controlsHeld = true;
                        }
                        // Вложенное выполнение использует привязки и отмену текущего запуска.
                        returns.Push(ReactionGraph.Next(node));
                        node = ReactionGraph.Next(action.ReactionGraph.nodes.OfType<ReactionStartNode>().Single());
                        continue;
                    }
                    if (await actions.TryExecuteAsync(action, source.Token, isManualHint))
                    {
                        if (isManualHint && action.Kind == ReactionKind.StoryText) ShowedHintText = true;
                        node = ReactionGraph.Next(node);
                        continue;
                    }
                    if (action.Kind == ReactionKind.WaitForMemoryEnd)
                    {
                        await memories.WaitForCompletionAsync(source.Token);
                        if (memoryId != null && !memories.HasCollected(memoryId)) throw new OperationCanceledException();
                    }
                    else if (action.Kind == ReactionKind.SwitchEnvironment)
                    {
                        if (!locations.CanSwitchEnvironment(action.LocationScenePath))
                            throw new InvalidOperationException("Окружение не загружено или переход недоступен: " + action.LocationScenePath);
                        await locations.SwitchEnvironmentAsync(action.LocationScenePath);
                    }
                    else if (action.Kind == ReactionKind.StartHints)
                        (hintOwner ?? hints).Start(action);
                    else if (action.Kind == ReactionKind.StopHints)
                    {
                        StopHint(action, checkedCustomCondition);
                    }
                    else if (action.Kind == ReactionKind.PreloadSegment)
                        locations.PreloadSegment(action.LocationScenePath);
                    else if (action.Kind == ReactionKind.LoadSegment)
                    {
                        await LoadSegmentAsync(action, source.Token);
                    }
                    else if (action.Kind == ReactionKind.ChangeLocation)
                    {
                        await locations.ChangeLocationAsync(action.LocationScenePath);
                        return;
                    }
                    else if (action.Kind == ReactionKind.Memory)
                    {
                        await RunMemoryAsync(action, source, checkedCustomCondition, returns);
                        return;
                    }
                    else
                        throw new InvalidOperationException("Неподдержанный тип действия реакции: " + action.Kind);
                    node = ReactionGraph.Next(node);
                }
            }
            catch (Exception error) when (!(error is OperationCanceledException) && !(error is ReactionNodeException))
            {
                string kind = node is ReactionNode action ? action.Kind.ToString() : node.GetType().Name;
                string key = node is ReactionNode target && !string.IsNullOrEmpty(target.ObjectKey)
                    ? $" ({target.ObjectKey})" : "";
                ReactionNodeException failure = new ReactionNodeException(
                    $"Граф «{node.graph.name}», узел {node.graph.nodes.IndexOf(node) + 1} {kind}{key}: {error.Message}", error);
                Debug.LogException(failure, owner);
                throw failure;
            }
        }

        private sealed class ReactionNodeException : InvalidOperationException
        {
            public ReactionNodeException(string message, Exception cause) : base(message, cause) { }
        }

        // Запускает все ветки хаба и передаёт ошибку после их завершения.
        private async UniTask RunHubAsync(ReactionHubNode hub, CancellationTokenSource source, bool checkedCustomCondition)
        {
            UniTask<Exception>[] tasks = new UniTask<Exception>[hub.Branches.Count];
            for (int i = 0; i < tasks.Length; i++)
                tasks[i] = RunHubBranchAsync(ReactionGraph.Next(hub, hub.Branches[i]), source, checkedCustomCondition);
            Exception[] errors = await UniTask.WhenAll(tasks);
            Exception failure = errors.FirstOrDefault(e => e != null && !(e is OperationCanceledException));
            if (failure != null) throw failure;
            source.Token.ThrowIfCancellationRequested();
        }

        // Проверяет право текущей подсказки на завершение и останавливает её.
        private void StopHint(ReactionNode action, bool checkedCustomCondition)
        {
            if (!checkedCustomCondition || hintOwner == null || action.graph != runningGraph || action.HintId != currentHintId)
                throw new InvalidOperationException("Завершение подсказки требует проверки кастомной переменной в её графе.");
            hintOwner.Stop(currentHintId);
        }

        // Загружает сегмент, удерживая выход из воспоминания до готовности.
        private async UniTask LoadSegmentAsync(ReactionNode action, CancellationToken token)
        {
            if (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out GameObject connection))
                throw new InvalidOperationException("Точка соединения недоступна: " + action.ObjectKey);
            using IDisposable exitHold = memories != null && memories.IsPlaying ? memories.HoldExit() : null;
            await locations.LoadSegmentAsync(action.LocationScenePath, connection.transform, action.ArrivalMarker)
                .AttachExternalCancellation(token);
        }

        // Показывает воспоминание параллельно продолжению графа и освобождает владение при завершении.
        private async UniTask RunMemoryAsync(ReactionNode action, CancellationTokenSource source,
            bool checkedCustomCondition, Stack<XNode.Node> returns)
        {
            bool ownsMemory = false;
            try
            {
                // Другие триггеры уже могут показывать воспоминание; сохраняем порядок последовательности.
                if (!memories.CanOpen(action.MemoryId, true))
                    await UniTask.WaitUntil(() => memories.CanOpen(action.MemoryId, true), cancellationToken: source.Token);
                bool alreadyCollected = memories.HasCollected(action.MemoryId);
                if (!memories.Open(action.MemoryId, action.MemoryGraph, true))
                    throw new InvalidOperationException("Не удалось открыть воспоминание: " + action.MemoryId);
                ownsMemory = true;
                UniTask memoryFinished = memories.WaitForCompletionAsync(source.Token);
                await memories.WaitForFirstFrameAsync(source.Token);
                // Ошибка продолжения не должна закрывать уже запущенный комикс.
                // Отмена сессии по-прежнему прерывает обе задачи.
                using CancellationTokenSource branch = CancellationTokenSource.CreateLinkedTokenSource(source.Token);
                ReactionNodeException failure = null;
                async UniTask ContinueAsync()
                {
                    try
                    {
                        await RunPathAsync(ReactionGraph.Next(action), branch, checkedCustomCondition, returns, action.MemoryId);
                    }
                    catch (ReactionNodeException error) { failure = error; }
                }
                async UniTask ReleaseMemoryAsync()
                {
                    await memoryFinished;
                    ownsMemory = false;
                    if (action.MarkMemoryViewed && memories.HasCollected(action.MemoryId))
                    {
                        if (variables == null) throw new InvalidOperationException("Нет хранилища переменных.");
                        variables.SetFromGraph(action.VariableBank, action.VariableId, true);
                    }
                }
                await UniTask.WhenAll(ReleaseMemoryAsync(), ContinueAsync());
                // Прерванный первый просмотр тоже завершает ожидание, но не добавляет воспоминание.
                if (!memories.HasCollected(action.MemoryId)) throw new OperationCanceledException();
                if (!alreadyCollected && action.FirstCompletionText != null)
                {
                    if (texts == null) throw new InvalidOperationException("Недоступен показ текста после воспоминания.");
                    await texts.ShowAsync(action.FirstCompletionText, source.Token);
                }
                if (failure != null) throw failure;
                return;
            }
            finally
            {
                if (ownsMemory) memories.Close();
            }
        }

    }
}
