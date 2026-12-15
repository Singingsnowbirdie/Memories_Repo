using Memories.Gameplay.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Memories.AmbientSoundTest
{
    // Standalone test controls: deliberately bypasses the game bootstrap and saves.
    public sealed class AmbientSoundTestPlayer : MonoBehaviour
    {
        private PlayerMotor motor;
        private float yaw;
        private float pitch;

        private void Start()
        {
            GameObject player = new GameObject("Тестовый игрок");
            player.transform.position = new Vector3(0f, 0.1f, -35f);
            motor = player.AddComponent<PlayerMotor>();
            GameObject view = new GameObject("Камера тестового игрока");
            Camera camera = view.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.15f, 0.2f);
            camera.farClipPlane = 150f;
            view.AddComponent<AudioListener>();
            motor.Initialize(new PlayerMovementSettings(), view.transform);
            Cursor.lockState = CursorLockMode.Locked;
        }

        private void Update()
        {
            if (motor == null || Keyboard.current == null) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                Cursor.lockState = CursorLockMode.Locked;
            if (Cursor.lockState == CursorLockMode.Locked && Mouse.current != null)
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                yaw += delta.x * 0.12f;
                pitch = Mathf.Clamp(pitch - delta.y * 0.12f, -85f, 85f);
                motor.SetLook(yaw, pitch);
            }
            Vector3 direction = new Vector3(
                (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                0f,
                (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f));
            float speed = keyboard.leftShiftKey.isPressed ? 8f : 4f;
            motor.Move((motor.transform.TransformDirection(direction.normalized) * speed + Vector3.down * 2f) * Time.deltaTime);
        }

        private void OnGUI()
        {
            GUI.Box(new Rect(12f, 12f, 600f, 75f),
                "WASD — движение, Shift — быстрее, мышь — обзор, Esc — курсор\n" +
                "Круг: радиус 30 м. Внутри — случайные звуки с паузой 5–15 с.\n" +
                (motor == null ? "" : "Расстояние до источника: " + motor.transform.position.magnitude.ToString("F1") + " м"));
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
        }
    }
}