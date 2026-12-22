using System;
using Memories.Contracts;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Memories.Infrastructure.Input
{
    public sealed class PlayerInputService : IPlayerInput, IInteractionInput, IPauseInput, IAdvanceInput, IDisposable
    {
        private readonly InputAction move = new InputAction("Move", InputActionType.Value);
        private readonly InputAction sprint = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
        private readonly InputAction look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
        private readonly InputAction release = new InputAction("ReleaseCursor", InputActionType.Button, "<Keyboard>/escape");
        private readonly InputAction capture = new InputAction("CaptureCursor", InputActionType.Button, "<Mouse>/leftButton");
        private readonly InputAction interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
        private readonly InputAction hint = new InputAction("Hint", InputActionType.Button, "<Keyboard>/q");
        private readonly InputAction advance = new InputAction("Advance", InputActionType.Button, "<Keyboard>/enter");
        public event Action AdvanceRequested;
        public bool InteractionEnabled => active && captured && Application.isFocused && Cursor.lockState == CursorLockMode.Locked;
        public bool InteractPressed => InteractionEnabled && Time.frameCount > captureFrame && interact.WasPressedThisFrame();
        public bool HintPressed => InteractionEnabled && Time.frameCount > captureFrame && hint.WasPressedThisFrame();
        private bool active;
        private bool paused;
        private bool advancePending;
        private double diagnosticLastPoll;
        public event Action PauseRequested;
        private bool captured;
        private int captureFrame;
        private CursorLockMode previousLock;
        private bool previousVisibility;

        public Vector2 Move => captured ? Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f) : Vector2.zero;
        public bool SprintHeld => captured && sprint.IsPressed();
        public Vector2 LookDelta => captured && Time.frameCount > captureFrame ? look.ReadValue<Vector2>() : Vector2.zero;

        public PlayerInputService()
        {
            advance.AddBinding("<Keyboard>/numpadEnter");
            advance.AddBinding("<Keyboard>/space");
            advance.performed += OnAdvance;
            sprint.AddBinding("<Keyboard>/rightShift");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Application.focusChanged += OnFocusChanged;
        }

        public void Enable()
        {
            TraceAdvance("Enable");
            if (active) return;
            previousLock = Cursor.lockState;
            previousVisibility = Cursor.visible;
            active = true;
            release.Enable();
            capture.Enable();
            advance.Enable();
            SetCaptured(Application.isFocused);
        }

        public void Poll()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (diagnosticLastPoll > 0 && now - diagnosticLastPoll > .25)
                TraceAdvance($"Poll gap={now - diagnosticLastPoll:F3}s focused={Application.isFocused}");
            diagnosticLastPoll = now;
            if (!active) return;
            if (!Application.isFocused)
            {
                SetCaptured(false);
                return;
            }
            if (release.WasPressedThisFrame())
            {
                PauseRequested?.Invoke();
                return;
            }
            if (advancePending)
            {
                TraceAdvance($"Dispatch subscribers={AdvanceRequested?.GetInvocationList().Length ?? 0}");
                advancePending = false;
                AdvanceRequested?.Invoke();
            }
            if (paused) return;
            if (captured && Cursor.lockState != CursorLockMode.Locked) SetCaptured(false);
            if (!captured && capture.WasPressedThisFrame()) SetCaptured(true);
        }

        private void OnAdvance(InputAction.CallbackContext context)
        {
            TraceAdvance($"Key={context.control.path} inputTime={context.time:F3} focused={Application.isFocused} accepted={active && Application.isFocused}");
            if (active && Application.isFocused) advancePending = true;
        }

        private void OnFocusChanged(bool focused)
        {
            TraceAdvance($"Focus={focused}");
            if (!focused) advancePending = false;
            if (active && !focused) SetCaptured(false);
        }

        public void SetPaused(bool value)
        {
            paused = value;
            if (active) SetCaptured(!paused && Application.isFocused);
        }

        private void SetCaptured(bool value)
        {
            captured = value;
            if (value)
            {
                captureFrame = Time.frameCount;
                move.Enable();
                sprint.Enable();
                look.Enable();
                interact.Enable();
                hint.Enable();
            }
            else
            {
                move.Disable();
                sprint.Disable();
                look.Disable();
                interact.Disable();
                hint.Disable();
            }
            Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !value;
        }

        public void Disable()
        {
            TraceAdvance("Disable");
            advancePending = false;
            if (!active) return;
            SetCaptured(false);
            release.Disable();
            capture.Disable();
            advance.Disable();
            active = false;
            paused = false;
            Cursor.lockState = previousLock;
            Cursor.visible = previousVisibility;
        }

        [System.Diagnostics.Conditional("MEMORIES_MEMORY_DIAGNOSTICS")]
        private void TraceAdvance(string message) => Debug.Log(
            $"[MemoryDiag][Input] t={Time.realtimeSinceStartupAsDouble:F3} frame={Time.frameCount} active={active} paused={paused} pending={advancePending} {message}");

        public void Dispose()
        {
            Disable();
            Application.focusChanged -= OnFocusChanged;
            advance.performed -= OnAdvance;
            move.Dispose();
            sprint.Dispose();
            look.Dispose();
            release.Dispose();
            capture.Dispose();
            interact.Dispose();
            hint.Dispose();
            advance.Dispose();
        }
    }
}
