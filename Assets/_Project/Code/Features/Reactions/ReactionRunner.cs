using System;
using System.Collections.Generic;
using System.Linq;
using Memories.Gameplay.Interaction;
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
        private readonly QuestInventory inventory;
        private readonly CustomVariableStore variables;
        private readonly ReactionObjectBinding[] objectBindings;
        private readonly CustomReactionBinding[] customReactions;
        private readonly PlayerLookAction playerLook;
        private readonly GameplayModeState gameplayMode;
        private readonly ReactionManager manager;
        private readonly CancellationToken sessionToken;
        private bool controlsHeld;
        private CancellationTokenSource playback;
        private bool fired;
        private ReactionRunner hintOwner;
        private string currentHintId;
        private readonly Dictionary<string, CancellationTokenSource> hintTimers = new Dictionary<string, CancellationTokenSource>();
        private readonly HashSet<string> activeHints = new HashSet<string>();
        private readonly HashSet<ReactionRunner> hintRuns = new HashSet<ReactionRunner>();
        [Serializable] private sealed class HintState { public List<string> active = new List<string>(); }

        public string CaptureHints() => JsonUtility.ToJson(new HintState { active = activeHints.ToList() });

        // Возобновляем только сохранённые таймеры. Не повторяем диалог и не проверяем прогресс задания здесь.
        public void RestoreHints(ReactionGraph graph, string state)
        {
            if (string.IsNullOrEmpty(state) || graph == null ||
                !graph.TryGetSequence(out var actions, out _)) return;
            var saved = JsonUtility.FromJson<HintState>(state);
            if (saved?.active == null) return;
            foreach (var action in actions)
                if (action.Kind == ReactionKind.StartHints && saved.active.Contains(action.HintId))
                    StartHint(action);
        }
        public bool IsRunning => playback != null;
        internal ReactionRunner(ReactionManager manager, CancellationToken sessionToken, StoryTextPresenter texts, MemoryPresenter memories, UnityEngine.Object owner,
            ILocationTransition locations = null, QuestInventory inventory = null, CustomVariableStore variables = null, ReactionObjectBinding[] objectBindings = null, CustomReactionBinding[] customReactions = null, PlayerLookAction playerLook = null, GameplayModeState gameplayMode = null)
        { this.manager = manager; this.sessionToken = sessionToken; this.texts = texts; this.memories = memories; this.owner = owner; this.locations = locations; this.inventory = inventory; this.variables = variables; this.objectBindings = objectBindings; this.customReactions = customReactions; this.playerLook = playerLook; this.gameplayMode = gameplayMode; hintOwner = this; }
        public bool CanRun(ReactionGraph graph, bool allowDuringMemory = false) => !sessionToken.IsCancellationRequested && graph != null && !IsRunning &&
            !(graph.RunOnce && fired) && (memories == null || memories.CanStartPlayback ||
                (allowDuringMemory && memories.IsPlaying));
        public bool TryRun(ReactionGraph graph, bool allowDuringMemory = false)
        {
            if (!CanRun(graph, allowDuringMemory)) return false;
            if (!graph.TryGetSequence(out var actions, out var error))
            { Debug.LogWarning("Цепочка реакций не запущена: " + error, owner); return false; }
            if (gameplayMode == null && graph.nodes.OfType<ReactionStartNode>().Single().BlockControls)
                return false;
            var conditions = actions.Select(action => action.graph)
                .Concat(actions.Where(action => action.Kind == ReactionKind.RunGraph).Select(action => action.ReactionGraph))
                .Append(graph).Distinct()
                .SelectMany(value => value.nodes).OfType<ReactionConditionNode>().ToArray();
            if (inventory == null && actions.Any(action => action.Kind == ReactionKind.AddInventoryItem || action.Kind == ReactionKind.ConsumeInventoryItem))
            { Debug.LogWarning("Для добавления или передачи предмета нужен инвентарь игрока.", owner); return false; }
            if (variables == null && (conditions.Any(condition => condition.Kind == ReactionConditionKind.CustomVariable) ||
                actions.Any(action => action.Kind == ReactionKind.SetCustomVariable)))
            { Debug.LogWarning("Хранилище кастомных переменных не подключено.", owner); return false; }
            foreach (var action in actions)
            {
                if (action.Kind == ReactionKind.SwitchEnvironment && locations == null)
                { Debug.LogWarning("Не подключены переключение окружения или управление игроком.", owner); return false; }
                if (action.Kind == ReactionKind.StopAnimation &&
                    (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out var animationTarget) ||
                     animationTarget.GetComponent<IStoppableAnimation>() == null))
                { Debug.LogWarning("Назначьте объект с компонентом анимации: " + action.ObjectKey, owner); return false; }
                if (action.Kind == ReactionKind.RunGraph && gameplayMode == null &&
                    action.ReactionGraph.nodes.OfType<ReactionStartNode>().Single().BlockControls) return false;
                if (action.Kind == ReactionKind.ChangeLighting &&
                    (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out var lightingTarget) ||
                     !lightingTarget.TryGetComponent<LightingGroup>(out var lighting) || !lighting.isActiveAndEnabled))
                { Debug.LogWarning("Назначьте активный объект с LightingGroup: " + action.ObjectKey, owner); return false; }
                if (action.Kind == ReactionKind.StopHints &&
                    (hintOwner == this || action.graph != graph || action.HintId != currentHintId))
                { Debug.LogWarning("Остановить подсказку можно только из её собственного графа.", owner); return false; }
                if (action.Kind == ReactionKind.LookAtObject && (playerLook == null ||
                    !ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out _)))
                { Debug.LogWarning("Не назначены исполнитель поворота или объект взгляда: " + action.ObjectKey, owner); return false; }
                if (action.Kind == ReactionKind.ObjectInteractivity && !TryGetInteractable(action, out _))
                { Debug.LogWarning("На выбранном объекте нужен компонент ReactionInteractable: " + action.ObjectKey, owner); return false; }
                if (action.Kind == ReactionKind.StoryText && texts == null) return false;
                if (action.Kind == ReactionKind.Memory && memories == null) return false;
                if (action.Kind == ReactionKind.Memory && action.FirstCompletionText != null && texts == null) return false;
                if (action.Kind == ReactionKind.Memory && !string.IsNullOrEmpty(action.MemoryStartedReactionKey) &&
                    !CustomReactionBinding.TryResolve(customReactions, action.MemoryStartedReactionKey, out _)) return false;
                if (action.Kind == ReactionKind.CustomReaction && !TryGetCustomReaction(action, out _))
                { Debug.LogWarning("Назначьте включённый компонент CustomReaction в привязках реакций: " + action.ObjectKey, owner); return false; }
                if (action.Kind == ReactionKind.LoadSegment &&
                    (locations == null || !locations.CanLoadSegment(action.LocationScenePath) ||
                     !ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out _))) return false;
                if (action.Kind == ReactionKind.ChangeLocation &&
                    (locations == null || !locations.CanChangeLocation(action.LocationScenePath))) return false;
            }
            foreach (var activity in actions.Where(action => action.Kind == ReactionKind.ObjectActivity))
                if (!ReactionObjectBinding.TryResolve(objectBindings, activity.ObjectKey, out _))
                { Debug.LogWarning("Не назначен объект графа или имя повторяется: " + activity.ObjectKey, owner); return false; }
            fired = true;
            playback = CancellationTokenSource.CreateLinkedTokenSource(sessionToken);
            manager.Started(this);
            RunAsync(graph, playback).Forget();
            return true;
        }
        private bool TryGetCustomReaction(ReactionNode action, out CustomReaction reaction)
        {
            return CustomReactionBinding.TryResolve(customReactions, action.ObjectKey, out reaction);
        }

        private bool TryGetInteractable(ReactionNode action, out ReactionInteractable interactable)
        {
            interactable = null;
            if (string.IsNullOrEmpty(action.ObjectKey))
                interactable = owner as ReactionInteractable;
            else if (ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out var target))
                interactable = target.GetComponent<ReactionInteractable>();
            return interactable != null;
        }

        public void Stop()
        {
            playback?.Cancel();
            if (hintOwner != this) return;
            foreach (var child in hintRuns.ToArray()) child.Stop();
            StopHintTimers();
        }

        private void StopHintTimers()
        {
            var timers = hintTimers.Values.ToArray();
            hintTimers.Clear();
            foreach (var timer in timers) timer.Cancel();
        }
        public void Dispose() => Stop();

        private void StopHint(string id)
        {
            activeHints.Remove(id);
            if (owner is Component component && component != null) component.GetComponent<ObjectStateTracker>()?.Capture();
            if (!hintTimers.TryGetValue(id, out var timer)) return;
            hintTimers.Remove(id);
            timer.Cancel();
        }

        private void StartHint(ReactionNode action)
        {
            if (sessionToken.IsCancellationRequested || hintTimers.ContainsKey(action.HintId)) return;
            activeHints.Add(action.HintId);
            var timer = CancellationTokenSource.CreateLinkedTokenSource(sessionToken);
            hintTimers.Add(action.HintId, timer);
            RunHintAsync(action.HintId, action.HintGraph, action.HintTimeout, action.RepeatHint, timer).Forget();
        }

        private async UniTask RunHintAsync(string id, ReactionGraph graph, float timeout, bool repeat,
            CancellationTokenSource timer)
        {
            ReactionRunner child = null;
            try
            {
                do
                {
                    // Масштабируемое время останавливается в паузе и при просмотре воспоминаний.
                    await UniTask.Delay(TimeSpan.FromSeconds(timeout), cancellationToken: timer.Token);
                    await UniTask.WaitUntil(() => !IsRunning && (texts == null || !texts.IsPlaying) &&
                        (memories == null || memories.CanStartPlayback) && Time.timeScale > 0,
                        cancellationToken: timer.Token);
                    timer.Token.ThrowIfCancellationRequested();
                    child = manager.CreateRunner(owner, objectBindings, customReactions);
                    child.hintOwner = this;
                    child.currentHintId = id;
                    // Условия самого графа выбирают текст и завершают подсказку по кастомной переменной.
                    hintRuns.Add(child);
                    if (!child.TryRun(graph)) { hintRuns.Remove(child); return; }
                    await UniTask.WaitUntil(() => !child.IsRunning, cancellationToken: timer.Token);
                    hintRuns.Remove(child);
                    child = null;
                    if (!repeat) activeHints.Remove(id);
                } while (repeat);
            }
            catch (OperationCanceledException) { }
            catch (Exception exception) { Debug.LogException(exception, owner); }
            finally
            {
                if (hintTimers.TryGetValue(id, out var current) && current == timer) hintTimers.Remove(id);
                timer.Dispose();
            }
        }
        private async UniTask RunAsync(ReactionGraph graph, CancellationTokenSource source)
        {
            try
            {
                if (graph.nodes.OfType<ReactionStartNode>().Single().BlockControls)
                {
                    gameplayMode.BlockControls(this);
                    controlsHeld = true;
                }
                await RunPathAsync(ReactionGraph.Next(graph.nodes.OfType<ReactionStartNode>().Single()), source);
            }
            catch (OperationCanceledException) { }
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
                if (hintOwner != this) hintOwner.hintRuns.Remove(this);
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

        private async UniTask RunPathAsync(XNode.Node node, CancellationTokenSource source, bool checkedCustomCondition = false, Stack<XNode.Node> continuationReturns = null)
        {
            bool ownsMemory = false;
            try
            {
                var returns = continuationReturns ?? new Stack<XNode.Node>();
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
                        var tasks = new UniTask<Exception>[hub.Branches.Count];
                        for (int i = 0; i < tasks.Length; i++)
                            tasks[i] = RunHubBranchAsync(ReactionGraph.Next(hub, hub.Branches[i]), source, checkedCustomCondition);
                        var errors = await UniTask.WhenAll(tasks);
                        var failure = errors.FirstOrDefault(e => e != null && !(e is OperationCanceledException));
                        if (failure != null) throw failure;
                        source.Token.ThrowIfCancellationRequested();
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
                        if (condition.Kind == ReactionConditionKind.CustomVariable) checkedCustomCondition = true;
                        node = ReactionGraph.Next(condition, condition.SelectOutput(variables));
                        continue;
                    }
                    var action = (ReactionNode)node;
                    if (action.Kind == ReactionKind.RunBoundGraph)
                    {
                        if (!manager.TryRunGraph(action.ReactionGraph))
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
                    if (action.Kind == ReactionKind.ObjectActivity)
                    {
                        if (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out var target))
                            throw new InvalidOperationException("Объект графа недоступен: " + action.ObjectKey);
                        if (action.Active && !target.activeSelf && action.RevealDuration > 0 && action.RevealShader != null)
                            ObjectReveal.Play(target, action.RevealShader, action.RevealDuration, action.RevealDelay);
                        else if (!action.Active && target.activeInHierarchy && action.RevealDuration > 0 && action.RevealShader != null)
                            await ObjectReveal.DissolveAsync(target, action.RevealShader, action.RevealDuration, action.RevealDelay, source.Token);
                        else target.SetActive(action.Active);
                        node = ReactionGraph.Next(node);
                        continue;
                    }
                    if (action.Kind == ReactionKind.Pause)
                    {
                        if (action.PauseDuration > 0)
                            await UniTask.Delay(TimeSpan.FromSeconds(action.PauseDuration), cancellationToken: source.Token);
                    }
                    else if (action.Kind == ReactionKind.SwitchEnvironment)
                    {
                        if (!locations.CanSwitchEnvironment(action.LocationScenePath))
                            throw new InvalidOperationException("Окружение не загружено или переход недоступен: " + action.LocationScenePath);
                        await locations.SwitchEnvironmentAsync(action.LocationScenePath);
                    }
                    else if (action.Kind == ReactionKind.StopAnimation)
                    {
                        if (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out var animationTarget) ||
                            !animationTarget.TryGetComponent<IStoppableAnimation>(out var animation))
                            throw new InvalidOperationException("Анимация недоступна: " + action.ObjectKey);
                        animation.StopAnimation();
                    }
                    else if (action.Kind == ReactionKind.ChangeLighting)
                    {
                        if (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out var lightingTarget) ||
                            !lightingTarget.TryGetComponent<LightingGroup>(out var lighting) || !lighting.isActiveAndEnabled)
                            throw new InvalidOperationException("Группа освещения недоступна: " + action.ObjectKey);
                        lighting.Change(action.LightingBrightness, action.LightingDuration);
                        if (action.WaitForLighting)
                            await UniTask.WaitUntil(() => lighting == null || !lighting.IsTransitioning,
                                cancellationToken: source.Token);
                    }
                    else if (action.Kind == ReactionKind.LookAtObject)
                    {
                        if (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out var lookTarget))
                            throw new InvalidOperationException("Look target is unavailable: " + action.ObjectKey);
                        await playerLook.ExecuteAsync(lookTarget.transform, action.LookDuration, action.LookMaxSpeed, source.Token);
                    }
                    else if (action.Kind == ReactionKind.ObjectInteractivity)
                    {
                        if (!TryGetInteractable(action, out var interactable))
                            throw new InvalidOperationException("Интерактивный объект недоступен: " + action.ObjectKey);
                        interactable.SetInteractionEnabled(action.InteractionEnabled);
                    }
                    else if (action.Kind == ReactionKind.StartHints)
                        hintOwner.StartHint(action);
                    else if (action.Kind == ReactionKind.StopHints)
                    {
                        if (!checkedCustomCondition || hintOwner == this || action.HintId != currentHintId)
                            throw new InvalidOperationException("Завершение подсказки требует проверки кастомной переменной в её графе.");
                        hintOwner.StopHint(currentHintId);
                    }
                    else if (action.Kind == ReactionKind.CustomReaction)
                    {
                        if (!TryGetCustomReaction(action, out var customReaction))
                            throw new InvalidOperationException("Компонент CustomReaction недоступен на объекте.");
                        await customReaction.ExecuteAsync(source.Token);
                        if (customReaction is FocusCameraReaction focus)
                            await UniTask.WaitUntil(() => focus == null || !focus.IsApproaching,
                                cancellationToken: source.Token);
                    }
                    else if (action.Kind == ReactionKind.AddInventoryItem)
                        inventory.TryAdd(action.Item);
                    else if (action.Kind == ReactionKind.ConsumeInventoryItem)
                        inventory.TryConsume(action.Item);
                    else if (action.Kind == ReactionKind.SetCustomVariable)
                    {
                        if (action.VariableBank.Find(action.VariableId).Type == CustomVariableType.Integer)
                            variables.Set(action.VariableBank, action.VariableId, action.AddToIntValue
                                ? checked(variables.GetInt(action.VariableBank, action.VariableId) + action.VariableIntValue)
                                : action.VariableIntValue);
                        else variables.Set(action.VariableBank, action.VariableId, action.VariableValue);
                    }
                    else if (action.Kind == ReactionKind.StoryText)
                    {
                        // Background text belongs to the presenter/location lifetime, not this graph run.
                        // The interactable is released immediately, so another item can be handed over.
                        texts.ShowAsync(action.TextGraph).Forget();
                    }
                    else if (action.Kind == ReactionKind.LoadSegment)
                    {
                        if (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out var connection))
                            throw new InvalidOperationException("Точка соединения недоступна: " + action.ObjectKey);
                        using var exitHold = memories.IsPlaying ? memories.HoldExit() : null;
                        await locations.LoadSegmentAsync(action.LocationScenePath, connection.transform, action.ArrivalMarker)
                            .AttachExternalCancellation(source.Token);
                    }
                    else if (action.Kind == ReactionKind.ChangeLocation)
                    {
                        await locations.ChangeLocationAsync(action.LocationScenePath);
                        return;
                    }
                    else
                    {
                        // Другие триггеры уже могут показывать воспоминание; сохраняем порядок последовательности.
                        if (!memories.CanOpen(action.MemoryId, true))
                            await UniTask.WaitUntil(() => memories.CanOpen(action.MemoryId, true), cancellationToken: source.Token);
                        bool alreadyCollected = memories.HasCollected(action.MemoryId);
                        if (!memories.Open(action.MemoryId, action.MemoryGraph, true)) return;
                        ownsMemory = true;
                        var memoryFinished = memories.WaitForCompletionAsync(source.Token);
                        await memories.WaitForFirstFrameAsync(source.Token);
                        if (!string.IsNullOrEmpty(action.MemoryStartedReactionKey))
                        {
                            if (!CustomReactionBinding.TryResolve(customReactions, action.MemoryStartedReactionKey, out var started))
                                throw new InvalidOperationException("Missing memory start reaction: " + action.MemoryStartedReactionKey);
                            started.Execute();
                            if (started.TransfersMemoryOwnership)
                            {
                                ownsMemory = false;
                                await RunPathAsync(ReactionGraph.Next(node), source, checkedCustomCondition, returns);
                                return;
                            }
                        }
                        // Continue the explicit graph behind the comic; navigation remains independent.
                        async UniTask ReleaseMemoryAsync()
                        {
                            await memoryFinished;
                            ownsMemory = false;
                        }
                        await UniTask.WhenAll(ReleaseMemoryAsync(),
                            RunPathAsync(ReactionGraph.Next(node), source, checkedCustomCondition, returns));
                        if (!alreadyCollected && memories.HasCollected(action.MemoryId) && action.FirstCompletionText != null)
                            await texts.ShowAsync(action.FirstCompletionText, source.Token);
                        return;
                    }
                    node = ReactionGraph.Next(node);
                }
            }
            finally
            {
                if (ownsMemory) memories.Close();
            }
        }

    }
}
