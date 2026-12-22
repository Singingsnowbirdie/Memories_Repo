using Memories.Gameplay.Player;
using Memories.Gameplay.Reactions;
using System.Collections.Generic;
using UnityEngine;

namespace Memories.Gameplay.Triggers
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody), typeof(ReactionGraphBinding))]
    [AddComponentMenu("Memories/Triggers/Scene Trigger")]
    public sealed class SceneTrigger : MonoBehaviour, IConditionalObjectStateParticipant
    {
        private ReactionGraphBinding graphBinding;
        [SerializeField] private bool activateOnExit;
        [SerializeField] private bool runOnce;
        [SerializeField, HideInInspector] private TriggerEvent triggerEvent;
        [SerializeField, HideInInspector] private bool triggerOnce = true;
        private readonly HashSet<Collider> occupants = new HashSet<Collider>();
        private bool fired;
        private ReactionManager reactions;
        public ReactionGraphBinding GraphBinding => graphBinding != null
            ? graphBinding : graphBinding = GetComponent<ReactionGraphBinding>();
        private ReactionGraph Graph => GraphBinding != null ? GraphBinding.Graph : null;
        [System.Serializable] private sealed class SavedState
        {
            public bool fired;
            public string hints;
        }
        public string StateKey => "reactionHints";
        public bool RequiresPersistence => Graph != null && (runOnce || Graph.nodes.Exists(node =>
            node is ReactionNode action && action.Kind == ReactionKind.StartHints));
        public string CaptureState() => JsonUtility.ToJson(new SavedState { fired = fired, hints = reactions?.CaptureHints(this) });
        public void RestoreState(string state)
        {
            if (string.IsNullOrEmpty(state)) return;
            SavedState saved = JsonUtility.FromJson<SavedState>(state);
            // Older reminder objects stored only the active hint list after interaction.
            fired = saved.hints == null || saved.fired;
            reactions?.RestoreHints(this, saved.hints ?? state);
        }
        public bool IsRunning => reactions != null && reactions.IsRunning(this);
        public void Initialize(ReactionManager reactions)
        {
            this.reactions = reactions;
            if (GraphBinding != null) GraphBinding.BindSource(reactions, this);
        }
        public bool TryActivate()
        {
            if (!isActiveAndEnabled) return false;
            if (GraphBinding != null)
            {
                if (!graphBinding.isActiveAndEnabled || Graph == null || reactions == null || (fired && (runOnce || Graph.RunOnce))) return false;
                return reactions.TryRun(this, onCompleted: MarkCompleted);
            }
            if (triggerOnce && fired) return false;
            if (triggerEvent == null || !triggerEvent.isActiveAndEnabled || !triggerEvent.TryExecute()) return false;
            fired = true;
            return true;
        }
        private void MarkCompleted()
        {
            if (this == null) return;
            fired = true;
            GetComponent<ObjectStateTracker>()?.Capture();
        }

        private void Awake()
        {
            graphBinding = GetComponent<ReactionGraphBinding>();
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            if (triggerEvent == null) triggerEvent = GetComponent<TriggerEvent>();
            Collider volume = GetComponent<Collider>();
            if (volume == null || !volume.isTrigger)
                Debug.LogWarning("Scene Trigger requires a Collider with Is Trigger enabled.", this);
        }
        private void OnTriggerEnter(Collider other)
        {
            if (!isActiveAndEnabled || other.GetComponentInParent<PlayerMotor>() == null) return;
            occupants.RemoveWhere(item => item == null || !item.enabled || !item.gameObject.activeInHierarchy);
            if (!occupants.Add(other) || occupants.Count != 1) return;
            if (!activateOnExit) TryActivate();
        }
        private void OnTriggerExit(Collider other)
        {
            if (!occupants.Remove(other)) return;
            occupants.RemoveWhere(item => item == null || !item.enabled || !item.gameObject.activeInHierarchy);
            if (activateOnExit && occupants.Count == 0) TryActivate();
        }
        private void OnDisable()
        {
            occupants.Clear();
        }
    }
}
