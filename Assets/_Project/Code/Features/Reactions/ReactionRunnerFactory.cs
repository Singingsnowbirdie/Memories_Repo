using System.Threading;
using Memories.Contracts;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.Memories;
using Memories.Gameplay.UI;

namespace Memories.Gameplay.Reactions
{
    // Хранит сервисы сессии; каждый вызов создаёт независимое выполнение для заданного источника.
    internal sealed class ReactionRunnerFactory
    {
        private readonly ReactionManager manager;
        private readonly CancellationToken sessionToken;
        private readonly StoryTextPresenter texts;
        private readonly MemoryPresenter memories;
        private readonly ILocationTransition locations;
        private readonly QuestInventory inventory;
        private readonly CustomVariableStore variables;
        private readonly PlayerLookAction playerLook;
        private readonly GameplayModeState gameplayMode;

        internal ReactionRunnerFactory(ReactionManager manager, CancellationToken sessionToken,
            StoryTextPresenter texts, MemoryPresenter memories, ILocationTransition locations,
            QuestInventory inventory, CustomVariableStore variables, PlayerLookAction playerLook,
            GameplayModeState gameplayMode)
        {
            this.manager = manager;
            this.sessionToken = sessionToken;
            this.texts = texts;
            this.memories = memories;
            this.locations = locations;
            this.inventory = inventory;
            this.variables = variables;
            this.playerLook = playerLook;
            this.gameplayMode = gameplayMode;
        }

        internal ReactionRunner Create(UnityEngine.Object owner, ReactionObjectBinding[] objectBindings,
            CustomReactionBinding[] customReactions)
        {
            ReactionActionExecutor actions = new ReactionActionExecutor(texts, owner, inventory, variables,
                objectBindings, customReactions, playerLook);
            ReactionRunValidator validator = new ReactionRunValidator(texts, memories, owner, locations, inventory,
                variables, objectBindings, customReactions, playerLook, gameplayMode);
            return new ReactionRunner(manager, sessionToken, texts, memories, owner, locations,
                variables, objectBindings, customReactions, gameplayMode, actions, validator);
        }
    }
}
