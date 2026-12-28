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
        [SerializeField] private bool enterOnce;
        [SerializeField] private bool exitOnce;
        [SerializeField] private GameObject[] enableOnEnter = new GameObject[0];
        [SerializeField] private GameObject[] disableOnEnter = new GameObject[0];
        [SerializeField] private GameObject[] enableOnExit = new GameObject[0];
        [SerializeField] private GameObject[] disableOnExit = new GameObject[0];
        private readonly HashSet<Collider> occupants = new HashSet<Collider>();
        private bool entered;
        private bool exited;

        [System.Serializable]
        private sealed class SavedState
        {
            public bool entered;
            public bool exited;
        }

        public string StateKey => "enter-exit-reactions";
        public bool RequiresPersistence => enterOnce || exitOnce;

        public string CaptureState() => JsonUtility.ToJson(new SavedState { entered = entered, exited = exited });

        public void RestoreState(string state)
        {
            if (string.IsNullOrEmpty(state)) return;
            SavedState saved = JsonUtility.FromJson<SavedState>(state);
            if (saved == null) return;
            entered = saved.entered;
            exited = saved.exited;
        }

        public bool TryActivateEnter() => TryActivate(enterOnce, ref entered, enableOnEnter, disableOnEnter);
        public bool TryActivateExit() => TryActivate(exitOnce, ref exited, enableOnExit, disableOnExit);

        private bool TryActivate(bool once, ref bool fired, GameObject[] enable, GameObject[] disable)
        {
            if (!isActiveAndEnabled || (once && fired)) return false;
            if (once) fired = true;
            SetObjects(enable, true);
            SetObjects(disable, false);
            if (once) GetComponent<ObjectStateTracker>()?.Capture();
            return true;
        }

        private static void SetObjects(GameObject[] targets, bool active)
        {
            foreach (GameObject target in targets)
            {
                if (target == null || target.activeSelf == active) continue;
                target.SetActive(active);
                if (target != null && target.TryGetComponent(out ObjectStateTracker tracker))
                    tracker.CaptureActivityChange();
            }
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
