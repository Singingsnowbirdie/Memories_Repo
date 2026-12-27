using UnityEngine;

namespace Memories.Gameplay.Interaction
{
    public sealed class InteractionProbe
    {
        public const float Reach = 3f;
        private readonly Camera camera;
        internal Camera PlayerCamera => camera;
        private readonly Transform playerRoot;
        private RaycastHit[] hits = new RaycastHit[16];
        public InteractionProbe(Camera camera)
        {
            this.camera = camera;
            CharacterController controller = camera != null ? camera.GetComponentInParent<CharacterController>() : null;
            playerRoot = controller != null ? controller.transform : null;
        }

        public ReactionInteractable FindTarget()
        {
            if (camera == null || !camera.isActiveAndEnabled)
                return null;
            Ray ray = camera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            // Пускаем луч от позиции камеры, чтобы не пропустить препятствие перед ближней плоскостью отсечения.
            ray.origin = camera.transform.position;
            if (!FindNearestHit(ray, out RaycastHit hit))
                return null;
            ReactionInteractable target = hit.collider.GetComponentInParent<ReactionInteractable>();
            bool available = target != null && target.CanInteract;
            return available ? target : null;
        }

        private bool FindNearestHit(Ray ray, out RaycastHit nearest)
        {
            int count;
            // Заполненный буфер может не содержать ближайшее препятствие: увеличиваем его и повторяем запрос до фильтрации.
            while ((count = Physics.RaycastNonAlloc(ray, hits, Reach, Physics.DefaultRaycastLayers,
                       QueryTriggerInteraction.Ignore)) == hits.Length)
                System.Array.Resize(ref hits, hits.Length * 2);

            nearest = default;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (playerRoot != null && hit.collider.transform.IsChildOf(playerRoot)) continue;
                if (hit.distance >= distance) continue;
                nearest = hit;
                distance = hit.distance;
            }
            return nearest.collider != null;
        }
    }
}
