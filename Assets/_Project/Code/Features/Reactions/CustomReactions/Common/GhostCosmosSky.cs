using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using Memories.Gameplay.Reactions;

namespace Memories.Gameplay
{
    /// <summary>
    /// Execute вызывается явной нодой графа после включения фонарей.
    /// Плавно проявляет сначала звёзды, затем туманности. LateUpdate выполняет анимацию и отрисовку,
    /// но не отслеживает игровой прогресс. ShowImmediately показывает небо без ожидания этой последовательности.
    /// </summary>
    public sealed class GhostCosmosSky : CustomReaction
    {
        [SerializeField] private Material skyMaterial;
        [SerializeField, Range(0, 0.1f)] private float shimmer = 0.025f;
        [SerializeField, Min(0.1f)] private float starsFadeDuration = 6f;
        [SerializeField, Min(0.1f)] private float nebulaFadeDuration = 10f;
        [SerializeField] private Mesh[] asteroidMeshes;
        [SerializeField] private Material asteroidMaterial;
        [SerializeField, Range(16, 400)] private int asteroidCount = 180;
        private AsteroidBelt asteroidBelt;
        private static GhostCosmosSky shared;
        private static readonly int SkyBlackout = Shader.PropertyToID("_MemoriesSkyBlackout");
        private readonly List<Camera> cameras = new List<Camera>();
        private Material instance;
        private Color tint;
        private bool sequenceActive = true;
        private bool revealing;
        private float revealElapsed;
        private float starIntensity;
        private float blueIntensity;
        private float redIntensity;
        private AmbientLightingConfig ambientConfig;
        private string ambientLocation;
        private bool ambientMinimumOnly;
        private (Color min, Color max) ambientFrom;
        private (Color min, Color max) ambientTarget;
        private float ambientProgress = 1f;
        private (Color min, Color max) CurrentAmbient
        {
            get
            {
                float t = Mathf.SmoothStep(0f, 1f, ambientProgress);
                return (Color.Lerp(ambientFrom.min, ambientTarget.min, t), Color.Lerp(ambientFrom.max, ambientTarget.max, t));
            }
        }

        private void Awake()
        {
            if (skyMaterial == null) return;
            shared = this;
            ambientConfig = Resources.Load<AmbientLightingConfig>("AmbientLightingConfig");
            instance = new Material(skyMaterial);
            tint = instance.GetColor("_Color");
            starIntensity = instance.GetFloat("_D2I");
            blueIntensity = instance.GetFloat("_BlueIntensity");
            redIntensity = instance.GetFloat("_RedIntensity");
            // Prepare the private material before any camera can render it.
            Apply();
            asteroidBelt = new AsteroidBelt(asteroidMeshes, asteroidMaterial, asteroidCount);
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                OnSceneLoaded(SceneManager.GetSceneAt(i), LoadSceneMode.Additive);
            RenderSettings.skybox = instance;
            Apply();
        }

        public static void SetAmbientLocation(string location, bool immediate = false, bool minimumOnly = false)
        {
            if (shared == null || (!immediate && shared.ambientLocation == location &&
                shared.ambientMinimumOnly == minimumOnly)) return;
            shared.ambientFrom = shared.CurrentAmbient;
            (Color min, Color max) range = shared.ambientConfig.LinearRange(location);
            shared.ambientTarget = minimumOnly ? (range.min, range.min) : range;
            shared.ambientMinimumOnly = minimumOnly;
            shared.ambientProgress = immediate || shared.ambientConfig.TransitionSeconds <= 0f ? 1f : 0f;
            shared.ambientLocation = location;
            shared.Apply();
        }

        public static void Bind(Camera camera)
        {
            if (shared == null || shared.instance == null || camera == null) return;
            Skybox sky = camera.GetComponent<Skybox>();
            if (sky == null) sky = camera.gameObject.AddComponent<Skybox>();
            sky.enabled = true;
            sky.material = shared.instance;
            camera.clearFlags = CameraClearFlags.Skybox;
            if (!shared.cameras.Contains(camera)) shared.cameras.Add(camera);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                    if (camera.CompareTag("MainCamera")) Bind(camera);
            }
        }

        private void OnActiveSceneChanged(Scene previous, Scene current)
        {
            if (instance != null) RenderSettings.skybox = instance;
            Apply();
        }

        private void LateUpdate()
        {
            if (revealing) revealElapsed += Time.deltaTime;
            if (ambientProgress < 1f)
            {
                float duration = ambientConfig.TransitionSeconds;
                ambientProgress = duration > 0f ? Mathf.Min(1f, ambientProgress + Time.deltaTime / duration) : 1f;
            }
            Apply();
            for (int i = cameras.Count - 1; i >= 0; i--)
            {
                if (cameras[i] == null) cameras.RemoveAt(i);
                else asteroidBelt?.Draw(cameras[i]);
            }
        }

        private void Apply()
        {
            if (instance == null) return;
            float pulse = 1 + shimmer * (0.7f * Mathf.Sin(Time.time * 0.47f)
                + 0.3f * Mathf.Sin(Time.time * 0.83f));
            float starsDuration = Mathf.Max(0.1f, starsFadeDuration);
            float stars = !sequenceActive ? 1 : Mathf.SmoothStep(0, 1,
                Mathf.Clamp01(revealElapsed / starsDuration));
            float nebula = !sequenceActive ? 1 : Mathf.SmoothStep(0, 1,
                Mathf.Clamp01((revealElapsed - starsDuration) / Mathf.Max(0.1f, nebulaFadeDuration)));
            // Zero outside the intro so editor previews and restored locations show full mist.
            Shader.SetGlobalFloat(SkyBlackout, 1f - stars);
            instance.SetColor("_Color", tint * pulse);
            instance.SetFloat("_D2I", starIntensity * stars);
            instance.SetFloat("_BlueIntensity", blueIntensity * nebula);
            instance.SetFloat("_RedIntensity", redIntensity * nebula);
            float ambient = !sequenceActive ? 1 : Mathf.SmoothStep(0, 1,
                Mathf.Clamp01(revealElapsed / (starsDuration + Mathf.Max(0.1f, nebulaFadeDuration))));
            (Color min, Color max) range = CurrentAmbient;
            Color linearAmbient = Color.Lerp(range.min, range.max, UI.BrightnessSettings.AmbientLevel) * ambient;
            linearAmbient.a = 1f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientIntensity = 1;
            RenderSettings.ambientLight = linearAmbient.gamma;
            UnityEngine.Rendering.SphericalHarmonicsL2 probe = new UnityEngine.Rendering.SphericalHarmonicsL2();
            probe.AddAmbientLight(linearAmbient);
            RenderSettings.ambientProbe = probe;
        }

        private void OnDisable() => revealElapsed = 0;

        public void Prepare()
        {
            sequenceActive = true;
            revealing = false;
            revealElapsed = 0;
            Apply();
        }

        public override void Execute() => revealing = true;

        public void ShowImmediately()
        {
            sequenceActive = false;
            revealing = false;
            Apply();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            if (shared == this)
            {
                Shader.SetGlobalFloat(SkyBlackout, 0f);
                shared = null;
            }
            if (RenderSettings.skybox == instance) RenderSettings.skybox = null;
            if (instance != null)
            {
                if (Application.isPlaying) Destroy(instance);
                else DestroyImmediate(instance);
            }
        }
    }
}
