using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memories.Gameplay.UI
{
    [DisallowMultipleComponent, AddComponentMenu("")]
    public sealed class AudioZoneListener : MonoBehaviour
    {
        private readonly AudioZoneMix mix = new AudioZoneMix();
        private AudioVolumeSettings settings;

        public void Register(AudioZone zone, AudioVolumeSettings audio)
        {
            settings = audio;
            mix.Add(zone);
        }

        private void LateUpdate()
        {
            if (AudioListener.pause || mix.Tracks.Count == 0) return;
            mix.Tick(transform.position, Time.unscaledDeltaTime, settings.Ambient,
                activeLocation: SceneManager.GetActiveScene());
        }

        private void OnDisable() => mix.StopPlayback();
        private void OnDestroy() => mix.Dispose();
    }
}
