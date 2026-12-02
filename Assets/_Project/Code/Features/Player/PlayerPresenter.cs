using System;
using Memories.Contracts;
using UnityEngine;

namespace Memories.Gameplay.Player
{
    public sealed class PlayerPresenter : IDisposable
    {
        private readonly IPlayerInput input;
        private readonly PlayerMovementModel model;
        private readonly IPlayerView view;
        private readonly PlayerMovementSettings settings;
        private bool started;
        private readonly CursorSettings cursor;
        private readonly UI.GameplayModeState gameplayState;
        public bool ControlsEnabled { get; set; } = true;

        public PlayerPresenter(IPlayerInput input, PlayerMovementModel model, IPlayerView view, PlayerMovementSettings settings,
            UI.GameplayModeState gameplayState = null, CursorSettings cursor = null)
        {
            this.input = input;
            this.model = model;
            this.view = view;
            this.settings = settings;
            this.gameplayState = gameplayState;
            this.cursor = cursor;
        }

        public void Start()
        {
            if (started) return;
            model.SetInitialYaw(view.InitialYaw);
            input.Enable();
            started = true;
        }

        public void Tick(float deltaTime)
        {
            if (!started) return;
            input.Poll();
            if (deltaTime <= 0) return;
            bool controlsEnabled = ControlsEnabled && gameplayState?.ControlsBlocked != true;
            Vector2 look = controlsEnabled ? input.LookDelta : Vector2.zero;
            // Изменение позиции мыши уже является смещением; не умножаем его на deltaTime.
            if (cursor != null) look = cursor.Apply(look);
            model.Look(look.x, look.y);
            view.SetLook(model.Yaw, model.Pitch);
            Vector2 move = controlsEnabled ? Vector2.ClampMagnitude(input.Move, 1f) : Vector2.zero;
            float speed = controlsEnabled && input.SprintHeld ? settings.RunSpeed : settings.WalkSpeed;
            Vector3 velocity = Quaternion.Euler(0, model.Yaw, 0) * new Vector3(move.x, 0, move.y) * speed;
            model.ApplyGravity(view.IsGrounded, deltaTime);
            velocity.y = model.VerticalSpeed;
            if ((view.Move(velocity * deltaTime) & CollisionFlags.Above) != 0) model.OnCeilingHit();
        }

        public void Dispose()
        {
            if (!started) return;
            started = false;
            input.Disable();
        }
    }
}
