using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memories.Gameplay.UI
{
    [DisallowMultipleComponent, AddComponentMenu("")]
    public sealed class AudioZoneListener : MonoBehaviour
    {
        private readonly AudioZoneMix mix = new AudioZoneMix();
        private AudioVolumeSettings settings;
        private bool refreshSources;

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            refreshSources = true;
            if (settings != null) settings.SoundCreated += mix.RegisterSource;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => refreshSources = true;

        public void Register(AudioZone zone, AudioVolumeSettings audio)
        {
            if (settings != audio)
            {
                if (settings != null) settings.SoundCreated -= mix.RegisterSource;
                settings = audio;
                if (isActiveAndEnabled) settings.SoundCreated += mix.RegisterSource;
            }
            refreshSources = true;
            mix.Add(zone);
        }

        private void LateUpdate()
        {
            if (AudioListener.pause || mix.Tracks.Count == 0) return;
#if !UNITY_WEBGL || UNITY_EDITOR
            if (refreshSources)
            {
                refreshSources = false;
                foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    mix.RegisterSource(source);
            }
#endif
            mix.Tick(transform.position, Time.unscaledDeltaTime, settings.Ambient);
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (settings != null) settings.SoundCreated -= mix.RegisterSource;
            mix.StopPlayback();
        }
        private void OnDestroy() => mix.Dispose();
    }
}
