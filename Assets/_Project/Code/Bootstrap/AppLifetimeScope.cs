using UnityEngine;
using Memories.Gameplay.UI;
using Memories.Contracts;
using Memories.Gameplay.Player;
using Memories.Infrastructure.Input;
using VContainer;
using VContainer.Unity;

namespace Memories.Bootstrap
{
    public sealed class AppLifetimeScope : LifetimeScope
    {
        public const string DefaultLocationPath = "Assets/_Project/Locations/Highway.unity";
        [SerializeField] private string initialLocationPath = DefaultLocationPath;
        [SerializeField] private string[] additionalLocationScenes = System.Array.Empty<string>();
        [SerializeField] private bool startAutomatically = true;
        [SerializeField] private PlayerMovementSettings playerMovement = new PlayerMovementSettings();

#if UNITY_EDITOR
        public bool UseOpenLocationForEditorPlay { get; set; }
#endif

        public bool StartAutomatically { get => startAutomatically; set => startAutomatically = value; }
        internal bool IsTesterSession { get; set; }
        public bool PersistProgress
        {
            get
            {
                if (IsTesterSession) return true;
#if UNITY_EDITOR
                return !UseOpenLocationForEditorPlay;
#else
                return true;
#endif
            }
        }
        internal TestLocationLauncher TestLauncher => GetComponent<TestLocationLauncher>();
        public System.Collections.Generic.IReadOnlyList<string> AdditionalLocationScenes =>
            TestLauncher == null ? additionalLocationScenes :
            TestLauncher.SelectedLocation == TestLocationLauncher.Location.Highway
                ? new[] { TestLocationLauncher.HousePath } : System.Array.Empty<string>();

        private static void ResetIncompatibleProgress()
        {
            const string versionKey = "Memories.Progress.FormatVersion";
            const int currentVersion = 2;
            if (PlayerPrefs.GetInt(versionKey, 0) >= currentVersion) return;

            new LocationProgressStore().Reset();
            StoryTextView.ClearProgress();
            Memories.Gameplay.Interaction.QuestInventorySave.Clear();
            Memories.Gameplay.Reactions.CustomVariableStore.Clear();
            Memories.Gameplay.Memories.MemoryCollection.Clear();
            new Memories.Gameplay.Reactions.ObjectStateStore().Reset();
            PlayerPrefs.SetInt(versionKey, currentVersion);
            PlayerPrefs.Save();
        }

        protected override void Configure(IContainerBuilder builder)
        {
            ResetIncompatibleProgress();
            builder.RegisterInstance(gameObject.AddComponent<FpsCounter>());
            Instantiate(Resources.Load<GameObject>("SharedSky"), transform);
            builder.Register<ApplicationContext>(Lifetime.Singleton);
            builder.Register<AudioVolumeSettings>(Lifetime.Singleton);
            builder.Register<LocationMusicManager>(container =>
            {
                LocationMusicConfig config = Resources.Load<LocationMusicConfig>("LocationMusicConfig");
                if (config == null) throw new System.InvalidOperationException("LocationMusicConfig is missing.");
                GameObject audio = new GameObject("Location music");
                audio.transform.SetParent(transform, false);
                LocationMusicManager music = audio.AddComponent<LocationMusicManager>();
                music.Initialize(config, container.Resolve<AudioVolumeSettings>());
                return music;
            }, Lifetime.Singleton);
            builder.Register<HintFrequencySettings>(Lifetime.Singleton);
            builder.Register<DisplaySettings>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<BrightnessSettings>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<BrightnessCalibrationView>(container =>
            {
                BrightnessCalibrationView prefab = Resources.Load<BrightnessCalibrationView>("BrightnessCalibrationView");
                if (prefab == null) throw new System.InvalidOperationException("BrightnessCalibrationView prefab is missing.");
                return Instantiate(prefab, transform, false);
            }, Lifetime.Singleton);
            builder.Register<BrightnessCalibration>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<CursorSettings>(Lifetime.Singleton);
            builder.RegisterBuildCallback(container => container.Resolve<AudioVolumeSettings>());
            builder.RegisterBuildCallback(container => container.Resolve<DisplaySettings>());
            builder.RegisterBuildCallback(container => container.Resolve<BrightnessSettings>());
            playerMovement.Validate();
            builder.RegisterInstance(playerMovement);
            builder.Register<PlayerInputService>(Lifetime.Singleton).As<IPlayerInput>().As<IInteractionInput>().As<IPauseInput>();
            builder.Register<GameSession>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.RegisterBuildCallback(container => gameObject.AddComponent<TesterCheckpointUI>().Initialize(container.Resolve<GameSession>()));
            builder.RegisterEntryPoint<HouseCheckpointEntryPoint>();
            if (startAutomatically)
                builder.RegisterEntryPoint<BootstrapEntryPoint>().WithParameter(
                    TestLauncher != null ? TestLauncher.ScenePath : initialLocationPath);
        }
    }
}
