using System.Collections.Generic;
using Memories.Gameplay.Player;
using Memories.Gameplay.Reactions;
using UnityEngine;

namespace Memories.Gameplay.Triggers
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody))]
    [AddComponentMenu("Memories/Triggers/Scene Enter Exit Trigger")]
    public sealed class SceneEnterExitTrigger : MonoBehaviour, IConditionalObjectStateParticipant
    {
        [SerializeField, InspectorName("При входе")] private ReactionGraphBinding enterBinding;
        [SerializeField, InspectorName("При выходе")] private ReactionGraphBinding exitBinding;
        [SerializeField] private bool enterOnce;
        [SerializeField] private bool exitOnce;
        [SerializeField] private GameObject[] enableOnEnter = new GameObject[0];
        [SerializeField] private GameObject[] disableOnEnter = new GameObject[0];
        [SerializeField] private GameObject[] enableOnExit = new GameObject[0];
        [SerializeField] private GameObject[] disableOnExit = new GameObject[0];
        public bool OwnsBinding(ReactionGraphBinding binding) => binding != null && (binding == enterBinding || binding == exitBinding);
        private readonly HashSet<Collider> occupants = new HashSet<Collider>();
        private ReactionManager reactions;
        private bool entered;
        private bool exited;

        [System.Serializable]
        private sealed class SavedState
        {
            public bool entered;
            public bool exited;
            public string enterHints;
            public string exitHints;
        }

        public string StateKey => "enter-exit-reactions";
        public bool RequiresPersistence => NeedsPersistence(enterBinding, enterOnce) || NeedsPersistence(exitBinding, exitOnce);

        private static bool NeedsPersistence(ReactionGraphBinding binding, bool once) => binding != null && binding.Graph != null &&
            (once || binding.Graph.RunOnce || binding.Graph.nodes.Exists(node =>
                node is ReactionNode action && action.Kind == ReactionKind.StartHints));

        public void Initialize(ReactionManager manager)
        {
            reactions = manager;
            Bind(enterBinding, enableOnEnter, disableOnEnter);
            Bind(exitBinding, enableOnExit, disableOnExit);
        }

        private void Bind(ReactionGraphBinding binding, GameObject[] enable, GameObject[] disable)
        {
            if (binding == null || binding.Graph == null) return;
            binding.BindSource(reactions, binding, new[]
            {
                ReactionObjectBinding.ForArray("objects_to_enable", enable),
                ReactionObjectBinding.ForArray("objects_to_disable", disable)
            });
        }

        public string CaptureState() => JsonUtility.ToJson(new SavedState
        {
            entered = entered,
            exited = exited,
            enterHints = enterBinding != null ? reactions?.CaptureHints(enterBinding) : null,
            exitHints = exitBinding != null ? reactions?.CaptureHints(exitBinding) : null
        });

        public void RestoreState(string state)
        {
            if (string.IsNullOrEmpty(state)) return;
            SavedState saved = JsonUtility.FromJson<SavedState>(state);
            if (saved == null) return;
            entered = saved.entered;
            exited = saved.exited;
            if (enterBinding != null) reactions?.RestoreHints(enterBinding, saved.enterHints);
            if (exitBinding != null) reactions?.RestoreHints(exitBinding, saved.exitHints);
        }

        public bool TryActivateEnter() => TryActivate(enterBinding, enterOnce, entered, MarkEntered);
        public bool TryActivateExit() => TryActivate(exitBinding, exitOnce, exited, MarkExited);

        private bool TryActivate(ReactionGraphBinding binding, bool once, bool fired, System.Action onCompleted)
        {
            if (!isActiveAndEnabled || reactions == null || binding == null || !binding.isActiveAndEnabled ||
                binding.Graph == null || (fired && (once || binding.Graph.RunOnce))) return false;
            return reactions.TryRun(binding, onCompleted: onCompleted);
        }

        private void MarkEntered()
        {
            if (this == null) return;
            entered = true;
            GetComponent<ObjectStateTracker>()?.Capture();
        }

        private void MarkExited()
        {
            if (this == null) return;
            exited = true;
            GetComponent<ObjectStateTracker>()?.Capture();
        }

        private void Awake()
        {
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            Collider volume = GetComponent<Collider>();
            if (volume == null || !volume.isTrigger)
                Debug.LogWarning("Scene Enter Exit Trigger requires a Collider with Is Trigger enabled.", this);
            if (enterBinding != null && enterBinding == exitBinding)
                Debug.LogWarning("Назначьте отдельные привязки графов для входа и выхода.", this);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!isActiveAndEnabled || other.GetComponentInParent<PlayerMotor>() == null) return;
            occupants.RemoveWhere(item => item == null || !item.enabled || !item.gameObject.activeInHierarchy);
            if (occupants.Add(other) && occupants.Count == 1) TryActivateEnter();
        }

        private void OnTriggerExit(Collider other)
        {
            if (!occupants.Remove(other)) return;
            occupants.RemoveWhere(item => item == null || !item.enabled || !item.gameObject.activeInHierarchy);
            if (occupants.Count == 0) TryActivateExit();
        }

        private void OnDisable() => occupants.Clear();
    }
}
