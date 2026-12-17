using Memories.Contracts;
using Memories.Gameplay.Reactions;
using UnityEngine;

namespace Memories.Gameplay.Interaction
{
    public sealed class InteractionPresenter
    {
        private readonly IInteractionInput input;
        private readonly InteractionProbe probe;
        private readonly IInteractionView view;
        private readonly UI.StoryTextPresenter texts;
        private readonly UI.GameplayModeState gameplayState;
        private readonly ReactionManager reactions;
        private float hintPromptRemaining = 5f;

        public InteractionPresenter(IInteractionInput input, InteractionProbe probe, IInteractionView view,
            ReactionManager reactions, UI.StoryTextPresenter texts = null, UI.GameplayModeState gameplayState = null)
        {
            this.input = input;
            this.reactions = reactions;
            this.probe = probe;
            this.view = view;
            this.texts = texts;
            this.gameplayState = gameplayState;
        }

        public void Tick()
        {
            if (!input.InteractionEnabled || texts?.BlocksInteractions == true || gameplayState?.ControlsBlocked == true)
            {
                view.Show(false, false, "");
                return;
            }
            ReactionInteractable target = probe.FindTarget();
            if (target != null && input.InteractPressed)
            {
                target.Interact();
                if (texts?.BlocksInteractions == true || gameplayState?.ControlsBlocked == true)
                {
                    view.Show(false, false, "");
                    return;
                }
                // Взаимодействие может уничтожить, отключить или переместить цель.
                target = probe.FindTarget();
            }
            string prompt = target != null ? "[E] " + target.Prompt : "";
            if (!input.InteractPressed && texts?.IsPlaying != true && gameplayState?.Mode == UI.GameplayMode.Playing &&
                Time.timeScale > 0 && (input.HintPressed || (target == null && hintPromptRemaining > 0)) &&
                reactions.CanRequestHint)
            {
                if (input.HintPressed)
                {
                    hintPromptRemaining = 0;
                    reactions.RequestHint();
                }
                else
                {
                    prompt = "Нажмите Q, чтобы получить подсказку";
                    hintPromptRemaining -= Time.deltaTime;
                }
            }
            view.Show(true, target != null, prompt);
        }
    }
}
