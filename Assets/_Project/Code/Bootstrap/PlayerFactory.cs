using System;
using Memories.Gameplay.Player;
using UnityEngine;
using VContainer;

namespace Memories.Bootstrap
{
    internal static class PlayerFactory
    {
        public static PlayerMotor Create(LocationLifetimeScope scope, PlayerMovementSettings settings)
        {
            settings.Validate();
            Transform spawn = scope.SpawnPoint;
            Camera viewCamera = null;
            foreach (GameObject root in scope.InitialScene.GetRootGameObjects())
            {
                foreach (Camera candidate in root.GetComponentsInChildren<Camera>())
                    if (candidate.CompareTag("MainCamera"))
                    {
                        if (viewCamera != null) throw new InvalidOperationException("Multiple MainCamera cameras in location.");
                        viewCamera = candidate;
                    }
            }
            if (spawn == null || viewCamera == null)
                throw new InvalidOperationException("Location requires one PlayerSpawn and one active MainCamera.");

            // Камера локации служит только шаблоном для настройки. Рабочую камеру создаём
            // непосредственно в области Bootstrap; никогда не переносим её из локации.
            Camera template = viewCamera;
            template.enabled = false;
            AudioListener templateListener = template.GetComponent<AudioListener>();
            if (templateListener != null) templateListener.enabled = false;
            viewCamera = UnityEngine.Object.Instantiate(template, scope.transform);
            viewCamera.name = "Player camera";
            viewCamera.enabled = true;
            Memories.Gameplay.GhostCosmosSky.Bind(viewCamera);
            AudioListener listener = viewCamera.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = true;

            GameObject player = new GameObject("Player");
            player.SetActive(false);
            player.transform.SetParent(scope.transform, false);
            player.transform.SetPositionAndRotation(spawn.position, Quaternion.Euler(0, spawn.eulerAngles.y, 0));
            PlayerMotor motor = player.AddComponent<PlayerMotor>();
            motor.Initialize(settings, viewCamera.transform);
            player.SetActive(true);
            FootstepSoundsConfig footstepSounds = Resources.Load<FootstepSoundsConfig>("FootstepSoundsConfig");
            if (footstepSounds == null) throw new InvalidOperationException("FootstepSoundsConfig is missing.");
            motor.InitializeFootsteps(settings, scope.Container.Resolve<Memories.Gameplay.UI.AudioVolumeSettings>(), footstepSounds);
            return motor;
        }
    }
}
