using Memories.Gameplay.Interaction;
using UnityEngine;
using TMPro;

namespace Memories.Gameplay.UI
{
    public sealed class InteractionHud : MonoBehaviour, IInteractionView
    {
        [SerializeField] private TextMeshProUGUI reticle;
        [SerializeField] private TextMeshProUGUI hint;

        private void Awake()
        {
            Show(false, false, "");
        }

        public void Show(bool visible, bool available, string prompt)
        {
            reticle.enabled = visible && StoryTextView.ReticleUnlocked;
            hint.enabled = visible;
            reticle.text = "•";
            reticle.color = Color.white;
            hint.text = prompt;
        }
    }
}
