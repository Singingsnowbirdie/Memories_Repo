using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.UI;
using UnityEngine;

namespace Memories.Gameplay.Reactions
{
    // Выполняет одно обычное действие; порядок узлов определяет ReactionRunner.
    internal sealed class ReactionActionExecutor
    {
        private readonly StoryTextPresenter texts;
        private readonly UnityEngine.Object owner;
        private readonly QuestInventory inventory;
        private readonly CustomVariableStore variables;
        private readonly ReactionObjectBinding[] objectBindings;
        private readonly CustomReactionBinding[] customReactions;
        private readonly PlayerLookAction playerLook;

        internal ReactionActionExecutor(StoryTextPresenter texts, UnityEngine.Object owner,
            QuestInventory inventory, CustomVariableStore variables, ReactionObjectBinding[] objectBindings,
            CustomReactionBinding[] customReactions, PlayerLookAction playerLook)
        {
            this.texts = texts;
            this.owner = owner;
            this.inventory = inventory;
            this.variables = variables;
            this.objectBindings = objectBindings;
            this.customReactions = customReactions;
            this.playerLook = playerLook;
        }

        // Возвращает false для узлов, которыми управляет сам исполнитель графа.
        internal async UniTask<bool> TryExecuteAsync(ReactionNode action, CancellationToken token, bool manualHint)
        {
            switch (action.Kind)
            {
                case ReactionKind.ObjectActivity:
                {
                    if (!ReactionObjectBinding.TryResolveArray(objectBindings, action.ObjectKey,
                            out System.Collections.Generic.IReadOnlyList<GameObject> targets))
                        throw new InvalidOperationException("Объекты графа недоступны: " + action.ObjectKey);
                    System.Collections.Generic.HashSet<GameObject> visited = new System.Collections.Generic.HashSet<GameObject>();
                    foreach (GameObject target in targets)
                    {
                        if (target == null || !visited.Add(target)) continue;
                        if (action.Active && !target.activeSelf && action.RevealDuration > 0 && action.RevealShader != null)
                            ObjectReveal.Play(target, action.RevealShader, action.RevealDuration, action.RevealDelay);
                        else if (!action.Active && target.activeInHierarchy && action.RevealDuration > 0 && action.RevealShader != null)
                            await ObjectReveal.DissolveAsync(target, action.RevealShader, action.RevealDuration, action.RevealDelay, token);
                        else target.SetActive(action.Active);
                        // Под неактивным родителем изменение activeSelf не вызывает OnEnable/OnDisable.
                        if (target != null && target.TryGetComponent(out ObjectStateTracker tracker))
                            tracker.CaptureActivityChange();
                    }
                    return true;
                }
                case ReactionKind.Pause:
                {
                    if (action.PauseDuration > 0)
                        await UniTask.Delay(TimeSpan.FromSeconds(action.PauseDuration), cancellationToken: token);
                    return true;
                }
                case ReactionKind.PlayAnimation:
                {
                    if (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out GameObject animationObject) ||
                        !animationObject.TryGetComponent<SceneAnimation>(out SceneAnimation sceneAnimation) || !sceneAnimation.isActiveAndEnabled)
                        throw new InvalidOperationException("Анимация недоступна: " + action.ObjectKey);
                    sceneAnimation.Play();
                    if (action.WaitForAnimation)
                    {
                        await UniTask.WaitUntil(() => sceneAnimation == null || !sceneAnimation.isActiveAndEnabled || !sceneAnimation.IsPlaying,
                            cancellationToken: token);
                        if (sceneAnimation == null || !sceneAnimation.IsComplete)
                            throw new InvalidOperationException("Анимация прервана: " + action.ObjectKey);
                    }
                    return true;
                }
                case ReactionKind.StopAnimation:
                {
                    if (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out GameObject animationTarget) ||
                        !animationTarget.TryGetComponent<IStoppableAnimation>(out IStoppableAnimation animation))
                        throw new InvalidOperationException("Анимация недоступна: " + action.ObjectKey);
                    animation.StopAnimation();
                    return true;
                }
                case ReactionKind.ChangeLighting:
                {
                    if (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out GameObject lightingTarget) ||
                        !lightingTarget.TryGetComponent<LightingGroup>(out LightingGroup lighting) || !lighting.isActiveAndEnabled)
                        throw new InvalidOperationException("Группа освещения недоступна: " + action.ObjectKey);
                    lighting.Change(action.LightingBrightness, action.LightingDuration);
                    if (action.WaitForLighting)
                        await UniTask.WaitUntil(() => lighting == null || !lighting.IsTransitioning,
                            cancellationToken: token);
                    return true;
                }
                case ReactionKind.LookAtObject:
                {
                    if (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out GameObject lookTarget))
                        throw new InvalidOperationException("Look target is unavailable: " + action.ObjectKey);
                    await playerLook.ExecuteAsync(lookTarget.transform, action.LookDuration, action.LookMaxSpeed, token);
                    return true;
                }
                case ReactionKind.ObjectInteractivity:
                {
                    if (!TryGetInteractable(action, out ReactionInteractable interactable))
                        throw new InvalidOperationException("Интерактивный объект недоступен: " + action.ObjectKey);
                    interactable.SetInteractionEnabled(action.InteractionEnabled);
                    return true;
                }
                case ReactionKind.CustomReaction:
                {
                    if (!TryGetCustomReaction(action, out CustomReaction customReaction))
                        throw new InvalidOperationException("Компонент CustomReaction недоступен на объекте.");
                    await customReaction.ExecuteAsync(token);
                    if (customReaction is FocusCameraReaction focus)
                        await UniTask.WaitUntil(() => focus == null || !focus.IsApproaching,
                            cancellationToken: token);
                    return true;
                }
                case ReactionKind.AddInventoryItem:
                {
                    inventory.TryAdd(action.Item);
                    return true;
                }
                case ReactionKind.ConsumeInventoryItem:
                {
                    inventory.TryConsume(action.Item);
                    return true;
                }
                case ReactionKind.SetCustomVariable:
                {
                    if (action.VariableBank.Find(action.VariableId).Type == CustomVariableType.Integer)
                        variables.SetFromGraph(action.VariableBank, action.VariableId, action.AddToIntValue
                            ? checked(variables.GetInt(action.VariableBank, action.VariableId) + action.VariableIntValue)
                            : action.VariableIntValue);
                    else variables.SetFromGraph(action.VariableBank, action.VariableId, action.VariableValue);
                    return true;
                }
                case ReactionKind.StoryText:
                {
                    // Background text belongs to the presenter/location lifetime, not this graph run.
                    // The interactable is released immediately, so another item can be handed over.
                    texts.ShowAsync(action.TextGraph, manualHint: manualHint).Forget();
                    return true;
                }
                default:
                    return false;
            }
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
            else if (ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out GameObject target))
                interactable = target.GetComponent<ReactionInteractable>();
            return interactable != null;
        }

    }
}
