using Memories.Gameplay.Reactions;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Memories.Contracts;
using Memories.Gameplay.Interaction;
using Memories.Gameplay.Player;
using VContainer;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Memories.Bootstrap.LocationTransitions;

namespace Memories.Bootstrap
{
    // Только сборка зависимостей и управление сценами. Игровая логика зависит от собственных контрактов.
    public sealed class GameSession : IDisposable, ILocationTransition
    {
        private readonly AppLifetimeScope applicationScope;
        private readonly ApplicationContext application;
        private readonly Memories.Gameplay.UI.LocationMusicManager music;
        private readonly Memories.Gameplay.UI.AudioVolumeSettings audio;
        private Memories.Gameplay.UI.AudioZoneListener zoneListener;
        private readonly CancellationTokenSource shutdown = new CancellationTokenSource();
        private readonly LocationTransitions transitions;
        private readonly LocationBinder binder;
        private Scene locationScene => transitions.CurrentScene;

        private bool lifecycleBusy;
        private bool busy { get => lifecycleBusy || transitions.IsBusy; set => lifecycleBusy = value; }
        private bool disposed;
        private readonly TesterCheckpointRunner checkpoints;
        private LocationProgressStore progress;
        private bool trackHouseCheckpoint;
        private bool saveLocationProgress;
        private Transform houseEntrance;
        private Vector3 previousEntrancePosition;

        public UniTask StartSavedGameAsync(string scenePath, CancellationToken cancellationToken = default)
        {
            bool useProgress = applicationScope.TestLauncher == null && scenePath == TestLocationLauncher.HighwayPath;
#if UNITY_EDITOR
            useProgress &= !applicationScope.UseOpenLocationForEditorPlay;
#endif
            LocationProgressStore loaded = new LocationProgressStore(applicationScope.PersistProgress);
            string savedScene = useProgress ? loaded.ScenePath : string.Empty;
            bool resume = !string.IsNullOrEmpty(savedScene) && Application.CanStreamedLevelBeLoaded(savedScene);
            if (useProgress && !resume)
            {
                if (!string.IsNullOrEmpty(savedScene))
                    loaded.Save.DisableSaving("Сохранённая сцена недоступна: " + savedScene);
                loaded.Save.BeginIntro();
            }
            saveLocationProgress = useProgress;
            checkpoints.ResumeCheckpoint = resume ? loaded.Checkpoint : null;
            trackHouseCheckpoint = useProgress && !resume;
            return StartAsync(resume ? savedScene : scenePath, loaded, cancellationToken,
                resume && savedScene == TestLocationLauncher.HousePath, resume);
        }

        public void UpdateHouseCheckpoint()
        {
            if (!trackHouseCheckpoint || busy || disposed || !IsRunning) return;
            Scene house = SceneManager.GetSceneByPath(TestLocationLauncher.HousePath);
            if (!house.isLoaded) return;
            PlayerMotor player = LocationScope.Container.Resolve<PlayerMotor>();
            if (houseEntrance == null)
            {
                houseEntrance = LocationBindings.For<HouseBindings>(house).EntranceFrame;
                if (houseEntrance == null) return;
                previousEntrancePosition = houseEntrance.InverseTransformPoint(player.transform.position);
                return;
            }
            Vector3 current = houseEntrance.InverseTransformPoint(player.transform.position);
            if (HouseCheckpointEntryPoint.CrossedEntrance(previousEntrancePosition, current))
            {
                progress.SaveHouse();
                trackHouseCheckpoint = false;
            }
            previousEntrancePosition = current;
        }

        // Дом и шоссе одновременно загружены и используют одного игрока.
        private bool insideHouseFromHighway;
        internal string CurrentHintScene()
        {
            if (disposed || !IsRunning || IsTransitioning) return null;
            string path = locationScene.path;
            return path == TestLocationLauncher.HighwayPath && insideHouseFromHighway
                ? TestLocationLauncher.HousePath : path;
        }

        public void UpdateLocationMusic()
        {
            insideHouseFromHighway = false;
            if (disposed || busy || !IsRunning || locationScene.path != TestLocationLauncher.HighwayPath) return;
            Scene house = SceneManager.GetSceneByPath(TestLocationLauncher.HousePath);
            if (!house.isLoaded) return;
            Transform entrance = LocationBindings.For<HouseBindings>(house).EntranceFrame;
            if (entrance == null) return;
            PlayerMotor player = LocationScope.Container.Resolve<PlayerMotor>();
            Vector3 position = player.transform.position;
            insideHouseFromHighway = entrance.InverseTransformPoint(position).z > 0;
            // Start the ambient fade before the last streetlights, about 25 m from the door.
            const float approachRadius = 35f;
            bool approachingHouse = !insideHouseFromHighway &&
                (position - entrance.position).sqrMagnitude <= approachRadius * approachRadius;
            Gameplay.GhostCosmosSky.SetAmbientLocation(
                insideHouseFromHighway || approachingHouse ? house.name : locationScene.name,
                minimumOnly: approachingHouse);
            music.SetLocation(insideHouseFromHighway ? TestLocationLauncher.HousePath : TestLocationLauncher.HighwayPath);
            zoneListener.SetLocation(insideHouseFromHighway ? house : locationScene);
        }

        private void SelectLocationAudio(string path)
        {
            music.SetLocation(path);
            zoneListener.SetLocation(locationScene);
        }

        public SessionLifetimeScope SessionScope { get; private set; }
        public LocationLifetimeScope LocationScope { get; private set; }
        public Scene CurrentLocationScene => locationScene;
        public bool IsRunning => LocationScope != null;
        public bool IsTransitioning => busy || checkpoints.IsJumping;

        public async UniTask JumpToCheckpointAsync(TesterCheckpoint checkpoint)
        {
            await checkpoints.JumpToCheckpointAsync(checkpoint);
            // RestoreConsumed при подготовке контрольной точки не вызывает Changed.
            SessionScope.Container.Resolve<QuestInventorySave>().Capture();
            progress.SaveCheckpoint(locationScene.path, checkpoint);
            SessionScope.Container.Resolve<ObjectStateStore>().Flush();
            saveLocationProgress = true;
        }

        private async UniTask PrepareTesterSessionAsync()
        {
            saveLocationProgress = false;
            busy = true;
            try { await CleanupAsync(); }
            finally { busy = false; }
            applicationScope.IsTesterSession = true;
            trackHouseCheckpoint = false;
        }
        public bool RestartGame()
        {
            const string bootstrap = "Assets/_Project/Scenes/Bootstrap.unity";
            if (disposed || busy || !IsRunning || !Application.CanStreamedLevelBeLoaded(bootstrap)) return false;
            busy = true;
            RestartGameAsync(bootstrap).Forget();
            return true;
        }

        private async UniTask RestartGameAsync(string bootstrap)
        {
            try
            {
                // A preload with deferred activation blocks Unity's scene-operation queue.
                // Release and clean it up before queuing the Bootstrap reload.
                await transitions.DiscardPreloadsAsync();
                if (disposed) return;
                trackHouseCheckpoint = false;
                saveLocationProgress = false;
                progress.Save.StopAndClear();
                AsyncOperation loading = SceneManager.LoadSceneAsync(bootstrap, LoadSceneMode.Single);
                if (loading == null) busy = false;
            }
            catch
            {
                busy = false;
                throw;
            }
        }

        public bool ReturnToLocationStart()
        {
            if (disposed || busy || !IsRunning) return false;
            PlayerMotor player = LocationScope.Container.Resolve<PlayerMotor>();
            Transform spawn = locationScene == LocationScope.InitialScene ? LocationScope.SpawnPoint : PlayerSpawnPoint.Find(locationScene);
            Vector3 position = spawn != null ? spawn.position : player.InitialPosition;
            float yaw = spawn != null ? spawn.eulerAngles.y : player.InitialYaw;
            // Дом и шоссе используют одного игрока до следующего перехода через дверной проём.
            Scene house = SceneManager.GetSceneByPath(TestLocationLauncher.HousePath);
            if (house.isLoaded && (locationScene == house ||
                (locationScene.path == TestLocationLauncher.HighwayPath && player.transform.position.z >= 300f)))
            {
                Transform houseSpawn = house == LocationScope.InitialScene ? LocationScope.SpawnPoint : PlayerSpawnPoint.Find(house);
                position = houseSpawn.position;
                yaw = houseSpawn.eulerAngles.y;
            }
            player.Teleport(position, yaw);
            LocationScope.Container.Resolve<PlayerMovementModel>().ResetMotion(yaw);
            return true;
        }

        public GameSession(AppLifetimeScope applicationScope, ApplicationContext application,
            Memories.Gameplay.UI.LocationMusicManager music, Memories.Gameplay.UI.AudioVolumeSettings audio)
        {
            this.applicationScope = applicationScope;
            this.application = application;
            this.music = music;
            this.audio = audio;
            transitions = new LocationTransitions(application.Token, shutdown.Token,
                () => disposed, () => lifecycleBusy, () => LocationScope, () => SessionScope,
                BindLocation, CleanupAsync, SelectLocationAudio);
            binder = new LocationBinder(transitions);
            checkpoints = new TesterCheckpointRunner(() => LocationScope, () => locationScene,
                () => !disposed && !busy, PrepareTesterSessionAsync, path => StartAsync(path, new LocationProgressStore(true, newCheckpoint: true)), shutdown.Token);
        }

        private async UniTask StartAsync(string scenePath, LocationProgressStore loaded, CancellationToken cancellationToken = default,
            bool resumeHouse = false, bool resumeLocation = false)
        {
            if (disposed) throw new ObjectDisposedException(nameof(GameSession));
            if (busy || SessionScope != null) throw new InvalidOperationException("A session is already running or transitioning.");
            cancellationToken.ThrowIfCancellationRequested();
            bool useOpenScene = false;
#if UNITY_EDITOR
            useOpenScene = !checkpoints.HasSelection && applicationScope.UseOpenLocationForEditorPlay && SceneManager.GetSceneByPath(scenePath).isLoaded;
#endif
            if (string.IsNullOrWhiteSpace(scenePath) || (!useOpenScene && !Application.CanStreamedLevelBeLoaded(scenePath)))
                throw new ArgumentException("Location must be enabled in Build Settings: " + scenePath, nameof(scenePath));
            if (!useOpenScene && SceneManager.GetSceneByPath(scenePath).isLoaded)
                throw new InvalidOperationException("Location is already loaded. Start the game from Bootstrap.");

            busy = true;
            using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, application.Token, shutdown.Token);
            try
            {
                progress = loaded;
                // Контрольные точки обходят вступление: прицел доступен сразу, без ожидания сюжетного текста.
                Memories.Gameplay.UI.StoryTextView.BeginSession(
                    checkpoints.HasSelection || resumeLocation || scenePath != TestLocationLauncher.HighwayPath);
                SessionScope = applicationScope.CreateChild<SessionLifetimeScope>(
                    builder => builder.RegisterInstance(progress.Save), childScopeName: "SessionLifetimeScope");
                checkpoints.Seed(SessionScope);
                // The completed TV memory closes the front door. Resume inside it,
                // even when an older save still names the entrance checkpoint.
                if (resumeLocation && scenePath == TestLocationLauncher.HousePath &&
                    SessionScope.Container.Resolve<Memories.Gameplay.Memories.MemoryCollection>().Contains("house-tv-baseball"))
                    checkpoints.ResumeCheckpoint = TesterCheckpoint.HouseMemoryComplete;
                bool restoreHighway = resumeHouse && Application.CanStreamedLevelBeLoaded(TestLocationLauncher.HighwayPath);
                audio.MuteForLoading();
                await transitions.LoadInitialScenesAsync(scenePath, useOpenScene,
                    restoreHighway ? new[] { TestLocationLauncher.HighwayPath } :
                    resumeLocation || resumeHouse || checkpoints.HasSelection ? Array.Empty<string>() : applicationScope.AdditionalLocationScenes,
                    cancellation.Token);

                if (!checkpoints.HasSelection) applicationScope.TestLauncher?.Prepare(locationScene);
                if (resumeHouse || (checkpoints.HasSelection && scenePath == TestLocationLauncher.HousePath)) PrepareHouseStart(locationScene);

                GameObject root = new GameObject("Persistent gameplay");
                root.SetActive(false);
                root.transform.SetParent(SessionScope.transform, false);
                LocationScope = root.AddComponent<LocationLifetimeScope>();
                LocationScope.InitialScene = locationScene;
                LocationScope.SpawnPoint = checkpoints.GetSpawn(locationScene);
                LocationScope.parentReference.Object = SessionScope;
                root.SetActive(true);
                foreach (ReactionGraphBinding graphBinding in applicationScope.GetComponentsInChildren<ReactionGraphBinding>(true))
                    graphBinding.Initialize(LocationScope.Container.Resolve<ReactionManager>());
                Transform camera = LocationScope.Container.Resolve<PlayerMotor>().CameraTransform;
                if (!camera.TryGetComponent(out zoneListener))
                    zoneListener = camera.gameObject.AddComponent<Memories.Gameplay.UI.AudioZoneListener>();
                BindLocation(locationScene, LocationScope);
                foreach (Scene additional in transitions.AdditionalScenes) BindLocation(additional, LocationScope);
                transitions.ActivateCurrentScene(immediateLighting: true);
                busy = false;
                transitions.PrepareCurrentSceneDependencies();
                await transitions.RestoreBackyardGarageAsync();
                audio.FadeInAsync(SessionScope.Container.Resolve<SessionContext>().Token).Forget();
                if (locationScene.path == TestLocationLauncher.HighwayPath)
                {
                    HighwayBindings bindings = LocationBindings.For<HighwayBindings>(locationScene);
                    if (!SessionScope.Container.Resolve<CustomVariableStore>().Get(bindings.HighwayVariables, "lighting_complete") &&
                        !LocationScope.Container.Resolve<ReactionManager>().TryRun(bindings.HighwayIntro))
                        throw new InvalidOperationException("Не удалось запустить вступительный граф шоссе.");
                }
            }
            catch
            {
                await CleanupAsync();
                throw;
            }
            finally { busy = false; }
        }

        public bool CanLoadSegment(string scenePath) => transitions.CanLoadSegment(scenePath);
        public void PreloadSegment(string scenePath) => transitions.PreloadSegment(scenePath);
        public async UniTask LoadSegmentAsync(string scenePath, Transform connection, string arrivalMarker) =>
            await transitions.LoadConnectedSceneAsync(scenePath, connection, arrivalMarker);

        public bool CanSwitchEnvironment(string scenePath) => transitions.CanSwitchEnvironment(scenePath);
        public async UniTask SwitchEnvironmentAsync(string scenePath)
        {
            await transitions.SwitchEnvironmentAsync(scenePath);
            SaveCurrentLocation();
            await transitions.RestoreBackyardGarageAsync();
        }

        public bool CanChangeLocation(string scenePath) => transitions.CanChangeLocation(scenePath);

        private static void PrepareHouseStart(Scene scene)
        {
            Transform spawn = PlayerSpawnPoint.Find(scene);
            GameObject view = new GameObject("House start camera");
            SceneManager.MoveGameObjectToScene(view, scene);
            view.tag = "MainCamera";
            view.transform.position = spawn.position + Vector3.up * 1.65f;
            Camera camera = view.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 1000;
            view.AddComponent<AudioListener>();
            Scene highway = SceneManager.GetSceneByPath(TestLocationLauncher.HighwayPath);
            if (highway.isLoaded)
            {
                // Камера шоссе остаётся шаблоном, когда игрок восстановлен в доме.
                foreach (GameObject root in highway.GetRootGameObjects())
                {
                    foreach (Camera highwayCamera in root.GetComponentsInChildren<Camera>(true))
                    {
                        if (!highwayCamera.CompareTag("MainCamera")) continue;
                        highwayCamera.enabled = false;
                        AudioListener listener = highwayCamera.GetComponent<AudioListener>();
                        if (listener != null) listener.enabled = false;
                    }
                }
                return;
            }
            // Изолированный тестовый запуск дома не должен выпускать игрока в пустоту.
            GameObject boundary = new GameObject("House start boundary");
            SceneManager.MoveGameObjectToScene(boundary, scene);
            boundary.transform.position = new Vector3(0, 2.5f, 299.5f);
            boundary.AddComponent<BoxCollider>().size = new Vector3(10, 5, 1);
        }

        public async UniTask ChangeLocationAsync(string scenePath)
        {
            await transitions.ChangeLocationAsync(scenePath);
            SaveCurrentLocation();
        }

        private void SaveCurrentLocation()
        {
            if (!saveLocationProgress || !applicationScope.PersistProgress || disposed || !IsRunning) return;
            progress.SaveLocation(locationScene.path);
            trackHouseCheckpoint = false;
        }

        public async UniTask EndAsync()
        {
            if (disposed) throw new ObjectDisposedException(nameof(GameSession));
            if (busy) throw new InvalidOperationException("A session transition is already in progress.");
            busy = true;
            try { await CleanupAsync(); }
            finally { busy = false; }
        }

        private void BindLocation(Scene scene, LocationLifetimeScope scope) =>
            binder.Bind(scene, scope, scene == locationScene, checkpoints.Selected, checkpoints.Catalog);

        private async UniTask CleanupAsync()
        {
            ReleaseScopes();
            if (applicationScope != null && applicationScope.gameObject.scene.isLoaded)
                SceneManager.SetActiveScene(applicationScope.gameObject.scene);
            await transitions.UnloadAllAsync();
        }

        private void ReleaseScopes()
        {
            music.StopImmediately();
            // Cancel graph executions before disposing their presenters and player services.
            if (LocationScope != null) LocationScope.Container.Resolve<ReactionManager>().Dispose();
            transitions.RestoreConnectionCovers();
            if (SessionScope != null) SessionScope.Container.Resolve<ObjectStateStore>().Flush();
            if (LocationScope != null) LocationScope.Dispose();
            LocationScope = null;
            if (SessionScope != null) SessionScope.Dispose();
            SessionScope = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            shutdown.Cancel();
            shutdown.Dispose();
            // Выполняющийся StartAsync отвечает за очистку после завершения загрузки своей сцены.
            if (busy) return;
            ReleaseScopes();
            transitions.UnloadWithoutWaiting();
        }
    }
}
