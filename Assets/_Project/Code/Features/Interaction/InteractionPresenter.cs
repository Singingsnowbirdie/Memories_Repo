using Memories.Contracts;
using Memories.Gameplay.Reactions;
using UnityEngine;

namespace Memories.Gameplay.Interaction
{
    public sealed class InteractionPresenter
    {
        private readonly IInteractionInput input;
        private readonly InteractionProbe probe;
        private readonly InteractionOutline outline;
        private readonly IInteractionView view;
        private readonly UI.StoryTextPresenter texts;
        private readonly UI.GameplayModeState gameplayState;
        private readonly ReactionManager reactions;

        public InteractionPresenter(IInteractionInput input, InteractionProbe probe, IInteractionView view,
            ReactionManager reactions, UI.StoryTextPresenter texts = null, UI.GameplayModeState gameplayState = null)
        {
            this.input = input;
            this.reactions = reactions;
            this.probe = probe;
            if (probe.PlayerCamera != null)
                outline = probe.PlayerCamera.gameObject.AddComponent<InteractionOutline>();
            this.view = view;
            this.texts = texts;
            this.gameplayState = gameplayState;
        }

        public void Tick()
        {
            if (!input.InteractionEnabled || texts?.BlocksInteractions == true || gameplayState?.ControlsBlocked == true)
            {
                outline?.Show(null);
                view.Show(false, false, "");
                return;
            }
            ReactionInteractable target = probe.FindTarget();
            if (target != null && input.InteractPressed)
            {
                target.Interact();
                if (texts?.BlocksInteractions == true || gameplayState?.ControlsBlocked == true)
                {
                    outline?.Show(null);
                    view.Show(false, false, "");
                    return;
                }
                // Взаимодействие может уничтожить, отключить или переместить цель.
                target = probe.FindTarget();
            }
            string prompt = target != null
                ? "[E] " + UI.StoryLanguage.ResolveInteraction(target.PromptLocalizationKey, target.Prompt)
                : "";
            if (!input.InteractPressed && gameplayState?.Mode == UI.GameplayMode.Playing &&
                Time.timeScale > 0 && input.HintPressed && reactions.CanRequestHint)
            {
                reactions.RequestHint();
            }
            outline?.Show(target);
            view.Show(true, target != null, prompt);
        }
    }
}
