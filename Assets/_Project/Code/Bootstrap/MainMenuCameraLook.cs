using UnityEngine;
using UnityEngine.InputSystem;

namespace Memories.Bootstrap
{
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class MainMenuCameraLook : MonoBehaviour
    {
        [SerializeField, Range(0, 10)] private float horizontalDegrees = 5f;
        [SerializeField, Range(0, 8)] private float verticalDegrees = 3f;
        [SerializeField] private Vector2 travel = new Vector2(0.025f, 0.012f);
        [SerializeField, Min(0.01f)] private float smoothTime = 0.22f;

        private Camera view;
        private Vector3 origin;
        private Quaternion orientation;
        private Vector2 offset;
        private Vector2 velocity;

        private void OnEnable()
        {
            view = GetComponent<Camera>();
            origin = transform.localPosition;
            orientation = transform.localRotation;
            offset = velocity = Vector2.zero;
        }

        private void LateUpdate()
        {
            Vector2 target = Vector2.zero;
            Mouse mouse = Mouse.current;
            if (Application.isFocused && mouse != null)
            {
                Vector2 cursor = mouse.position.ReadValue();
                Rect rect = view.pixelRect;
                if (rect.Contains(cursor))
                    target = Rect.PointToNormalized(rect, cursor) * 2f - Vector2.one;
            }

            offset = Vector2.SmoothDamp(offset, target, ref velocity, smoothTime,
                Mathf.Infinity, Time.unscaledDeltaTime);
            ApplyOffset(offset);
        }

        private void ApplyOffset(Vector2 value)
        {
            Vector3 shift = new Vector3(value.x * travel.x, value.y * travel.y, 0f);
            Quaternion turn = Quaternion.Euler(-value.y * verticalDegrees, value.x * horizontalDegrees, 0f);
            transform.SetLocalPositionAndRotation(origin + orientation * shift, orientation * turn);
        }

        private void OnDisable() => transform.SetLocalPositionAndRotation(origin, orientation);
    }
}
