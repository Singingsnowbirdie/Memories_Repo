using UnityEngine;

namespace Memories.Gameplay.Player
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : MonoBehaviour, IPlayerView
    {
        private CharacterController controller;
        private Transform cameraTransform;
        private PlayerFootsteps footsteps;
        public void InitializeFootsteps(PlayerMovementSettings settings, UI.AudioVolumeSettings volume, FootstepSoundsConfig sounds) =>
            footsteps = new PlayerFootsteps(transform, settings, volume, sounds);
        public Transform CameraTransform => cameraTransform;
        public bool CameraPoseControlled { get; set; }
        public float InitialYaw { get; private set; }
        public Vector3 InitialPosition { get; private set; }
        public bool IsGrounded => controller.isGrounded;

        public void Initialize(PlayerMovementSettings settings, Transform viewCamera)
        {
            settings.Validate();
            controller = GetComponent<CharacterController>();
            controller.height = settings.Height;
            controller.radius = settings.Radius;
            controller.center = Vector3.up * (settings.Height / 2f);
            controller.stepOffset = settings.StepOffset;
            controller.slopeLimit = settings.SlopeLimit;
            controller.skinWidth = settings.Radius * 0.1f;
            controller.minMoveDistance = 0;
            InitialYaw = transform.eulerAngles.y;
            InitialPosition = transform.position;
            cameraTransform = viewCamera;
            cameraTransform.SetParent(transform, false);
            cameraTransform.localPosition = Vector3.up * settings.EyeHeight;
            cameraTransform.localRotation = Quaternion.identity;
        }

        public void SetLook(float yaw, float pitch)
        {
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (!CameraPoseControlled) cameraTransform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        public void Teleport(Vector3 position, float yaw)
        {
            footsteps?.ResetStride();
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            transform.position = position;
            SetLook(yaw, 0);
            Physics.SyncTransforms();
            controller.enabled = wasEnabled;
        }

        public CollisionFlags Move(Vector3 displacement)
        {
            Vector3 before = transform.position;
            CollisionFlags flags = controller.Move(displacement);
            FootstepSurfaceKind? groundSurface = null;
            bool footstepSupported = controller.isGrounded;
            // Descending steps briefly lose controller contact; nearby walkable ground still supports footsteps.
            if (Physics.Raycast(transform.position + Vector3.up * .2f,
                    Vector3.down, out RaycastHit ground, .2f + controller.stepOffset + controller.skinWidth,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                groundSurface = ground.collider.GetComponentInParent<FootstepSurface>()?.kind;
                footstepSupported |= displacement.y <= 0 && ground.normal.y >= Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad);
            }
            footsteps?.Moved(transform.position - before, footstepSupported && new Vector2(displacement.x, displacement.z).sqrMagnitude > .000001f, groundSurface, Time.deltaTime);
            return flags;
        }

    }
}
