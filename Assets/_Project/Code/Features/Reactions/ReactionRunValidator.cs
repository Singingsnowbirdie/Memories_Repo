using System.Linq;
using Memories.Contracts;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.Memories;
using Memories.Gameplay.UI;
using UnityEngine;

namespace Memories.Gameplay.Reactions
{
    // Проверяет граф и доступность его зависимостей, не запуская действий.
    internal sealed class ReactionRunValidator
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

        internal ReactionRunValidator(StoryTextPresenter texts, MemoryPresenter memories, UnityEngine.Object owner,
            ILocationTransition locations, QuestInventory inventory, CustomVariableStore variables,
            ReactionObjectBinding[] objectBindings, CustomReactionBinding[] customReactions,
            PlayerLookAction playerLook, GameplayModeState gameplayMode)
        {
            this.texts = texts;
            this.memories = memories;
            this.owner = owner;
            this.locations = locations;
            this.inventory = inventory;
            this.variables = variables;
            this.objectBindings = objectBindings;
            this.customReactions = customReactions;
            this.playerLook = playerLook;
            this.gameplayMode = gameplayMode;
        }

        // Контекст подсказки передаётся для конкретного запуска.
        internal bool Validate(ReactionGraph graph, bool isHintRun, string currentHintId)
        {
            if (!graph.TryGetSequence(out System.Collections.Generic.List<ReactionNode> actions, out string error))
            { Debug.LogWarning("Цепочка реакций не запущена: " + error, owner); return false; }
            if (gameplayMode == null && graph.nodes.OfType<ReactionStartNode>().Single().BlockControls)
                return false;
            ReactionConditionNode[] conditions = actions.Select(action => action.graph)
                .Concat(actions.Where(action => action.Kind == ReactionKind.RunGraph).Select(action => action.ReactionGraph))
                .Append(graph).Distinct()
                .SelectMany(value => value.nodes).OfType<ReactionConditionNode>().ToArray();
            if (inventory == null && actions.Any(action => action.Kind == ReactionKind.AddInventoryItem || action.Kind == ReactionKind.ConsumeInventoryItem))
            { Debug.LogWarning("Для добавления или передачи предмета нужен инвентарь игрока.", owner); return false; }
            if (variables == null && (conditions.Any(condition => condition.Kind == ReactionConditionKind.CustomVariable) ||
                actions.Any(action => action.Kind == ReactionKind.SetCustomVariable ||
                    (action.Kind == ReactionKind.Memory && action.MarkMemoryViewed))))
            { Debug.LogWarning("Хранилище кастомных переменных не подключено.", owner); return false; }
            foreach (ReactionNode action in actions)
            {
                if (action.Kind == ReactionKind.SwitchEnvironment && locations == null)
                { Debug.LogWarning("Не подключены переключение окружения или управление игроком.", owner); return false; }
                if (action.Kind == ReactionKind.PlayAnimation &&
                    (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out GameObject animatedObject) ||
                     !animatedObject.TryGetComponent<SceneAnimation>(out SceneAnimation sceneAnimation) || !sceneAnimation.isActiveAndEnabled))
                { Debug.LogWarning("Назначьте активный объект с SceneAnimation: " + action.ObjectKey, owner); return false; }
                if (action.Kind == ReactionKind.StopAnimation &&
                    (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out GameObject animationTarget) ||
                     animationTarget.GetComponent<IStoppableAnimation>() == null))
                { Debug.LogWarning("Назначьте объект с компонентом анимации: " + action.ObjectKey, owner); return false; }
                if (action.Kind == ReactionKind.RunGraph && gameplayMode == null &&
                    action.ReactionGraph.nodes.OfType<ReactionStartNode>().Single().BlockControls) return false;
                if (action.Kind == ReactionKind.ChangeLighting &&
                    (!ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out GameObject lightingTarget) ||
                     !lightingTarget.TryGetComponent<LightingGroup>(out LightingGroup lighting) || !lighting.isActiveAndEnabled))
                { Debug.LogWarning("Назначьте активный объект с LightingGroup: " + action.ObjectKey, owner); return false; }
                if (action.Kind == ReactionKind.StopHints &&
                    (!isHintRun || action.graph != graph || action.HintId != currentHintId))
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
                if (action.Kind == ReactionKind.CustomReaction && !CustomReactionBinding.TryResolve(customReactions, action.ObjectKey, out _))
                { Debug.LogWarning("Назначьте включённый компонент CustomReaction в привязках реакций: " + action.ObjectKey, owner); return false; }
                if (action.Kind == ReactionKind.PreloadSegment && locations == null) return false;
                if (action.Kind == ReactionKind.LoadSegment &&
                    (locations == null || !locations.CanLoadSegment(action.LocationScenePath) ||
                     !ReactionObjectBinding.TryResolve(objectBindings, action.ObjectKey, out _))) return false;
                if (action.Kind == ReactionKind.ChangeLocation &&
                    (locations == null || !locations.CanChangeLocation(action.LocationScenePath))) return false;
            }
            foreach (ReactionNode activity in actions.Where(action => action.Kind == ReactionKind.ObjectActivity))
                if (!ReactionObjectBinding.TryResolveArray(objectBindings, activity.ObjectKey, out _))
                { Debug.LogWarning("Не назначен объект графа или имя повторяется: " + activity.ObjectKey, owner); return false; }
            return true;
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
