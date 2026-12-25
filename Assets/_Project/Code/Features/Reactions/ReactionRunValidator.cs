using System;
using System.Linq;
using Memories.Contracts;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.Memories;
using Memories.Gameplay.UI;
using UnityEngine;

namespace Memories.Gameplay.Reactions
{
    // Структура проверяется при запуске, зависимости — только на исполняемом пути.
    internal sealed class ReactionRunValidator
    {
        private readonly StoryTextPresenter texts;
        private readonly MemoryPresenter memories;
        private readonly UnityEngine.Object owner;
        private readonly ILocationTransition locations;
        private readonly QuestInventory inventory;
        private readonly CustomVariableStore variables;
        private readonly PlayerLookAction playerLook;
        private readonly GameplayModeState gameplayMode;

        internal ReactionRunValidator(StoryTextPresenter texts, MemoryPresenter memories, UnityEngine.Object owner,
            ILocationTransition locations, QuestInventory inventory, CustomVariableStore variables,
            PlayerLookAction playerLook, GameplayModeState gameplayMode)
        {
            this.texts = texts;
            this.memories = memories;
            this.owner = owner;
            this.locations = locations;
            this.inventory = inventory;
            this.variables = variables;
            this.playerLook = playerLook;
            this.gameplayMode = gameplayMode;
        }

        internal bool Validate(ReactionGraph graph)
        {
            if (!graph.TryGetSequence(out _, out string error))
            {
                Debug.LogError($"Граф «{graph.name}» не запущен: {error}", owner);
                return false;
            }
            if (gameplayMode != null || !graph.nodes.OfType<ReactionStartNode>().Single().BlockControls)
                return true;
            Debug.LogError($"Граф «{graph.name}», начало: недоступна блокировка управления.", owner);
            return false;
        }

        // Привязки объектов и компонентов проверяет исполнитель непосредственно при обращении.
        internal void RequireAvailable(ReactionNode action)
        {
            switch (action.Kind)
            {
                case ReactionKind.AddInventoryItem:
                case ReactionKind.ConsumeInventoryItem:
                    if (inventory == null) throw new InvalidOperationException("Недоступен инвентарь игрока.");
                    break;
                case ReactionKind.SetCustomVariable:
                    if (variables == null) throw new InvalidOperationException("Нет хранилища переменных.");
                    break;
                case ReactionKind.RunGraph:
                    if (gameplayMode == null && action.ReactionGraph.nodes.OfType<ReactionStartNode>().Single().BlockControls)
                        throw new InvalidOperationException("Недоступна блокировка управления.");
                    break;
                case ReactionKind.LookAtObject:
                    if (playerLook == null) throw new InvalidOperationException("Нет исполнителя поворота камеры.");
                    break;
                case ReactionKind.StoryText:
                    if (texts == null) throw new InvalidOperationException("Недоступен показ текста.");
                    break;
                case ReactionKind.Memory:
                case ReactionKind.WaitForMemoryEnd:
                    if (memories == null) throw new InvalidOperationException("Недоступен показ воспоминаний.");
                    break;
                case ReactionKind.LoadSegment:
                    if (locations == null || !locations.CanLoadSegment(action.LocationScenePath))
                        throw new InvalidOperationException("Невозможно загрузить сегмент: " + action.LocationScenePath);
                    break;
                case ReactionKind.ChangeLocation:
                    if (locations == null || !locations.CanChangeLocation(action.LocationScenePath))
                        throw new InvalidOperationException("Невозможно перейти в локацию: " + action.LocationScenePath);
                    break;
                case ReactionKind.SwitchEnvironment:
                case ReactionKind.PreloadSegment:
                    if (locations == null) throw new InvalidOperationException("Недоступно управление локациями.");
                    break;
            }
        }
    }
}
