using Memories.Gameplay.Interaction;
using UnityEngine;
using TMPro;

namespace Memories.Gameplay.UI
{
    public sealed class InteractionHud : MonoBehaviour, IInteractionView
    {
        [SerializeField] private Canvas canvas;
        [SerializeField] private TextMeshProUGUI reticle;
        [SerializeField] private TextMeshProUGUI hint;

        private void Awake()
        {
            Show(false, false, "");
        }

        public void Show(bool visible, bool available, string prompt)
        {
            canvas.enabled = visible;
            reticle.enabled = StoryTextView.ReticleUnlocked;
            reticle.text = "•";
            reticle.color = Color.white;
            hint.text = prompt;
        }
    }
}
