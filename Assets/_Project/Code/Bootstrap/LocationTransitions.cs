using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Memories.Gameplay.Memories;
using Memories.Gameplay.Reactions;
using Memories.Gameplay.Player;
using VContainer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memories.Bootstrap
{
    // Управляет загруженными локациями и переходами; игрок и камера остаются в Bootstrap.
    internal sealed class LocationTransitions
    {
        private readonly CancellationToken applicationToken;
        private readonly CancellationToken shutdownToken;
        private readonly Func<bool> isDisposed;
        private readonly Func<bool> isSessionBusy;
        private readonly Func<LocationLifetimeScope> getLocationScope;
        private readonly Func<SessionLifetimeScope> getSessionScope;
        private readonly Action<Scene, LocationLifetimeScope> BindDoors;
        private readonly Func<UniTask> CleanupAsync;
        private bool transitioning;
        private bool busy { get => transitioning || isSessionBusy(); set => transitioning = value; }
        private bool disposed => isDisposed();
        private LocationLifetimeScope LocationScope => getLocationScope();
        private SessionLifetimeScope SessionScope => getSessionScope();
        private bool IsRunning => LocationScope != null;
        public bool IsBusy => transitioning;
        private static void TraceLoad(string path, string message) => Debug.Log(
            $"[MemoryDiag][Load] t={Time.realtimeSinceStartupAsDouble:F3} frame={Time.frameCount} path={path} {message}");
        public Scene CurrentScene { get; private set; }
        private Scene locationScene { get => CurrentScene; set => CurrentScene = value; }
        private readonly List<Scene> additionalScenes = new List<Scene>();
        public IReadOnlyList<Scene> AdditionalScenes => additionalScenes;
        private readonly Dictionary<int, ConnectionCover> connectionCovers = new Dictionary<int, ConnectionCover>();

        public LocationTransitions(CancellationToken applicationToken, CancellationToken shutdownToken,
            Func<bool> isDisposed, Func<bool> isSessionBusy,
            Func<LocationLifetimeScope> getLocationScope, Func<SessionLifetimeScope> getSessionScope,
            Action<Scene, LocationLifetimeScope> bindDoors, Func<UniTask> cleanupAsync)
        {
            this.applicationToken = applicationToken;
            this.shutdownToken = shutdownToken;
            this.isDisposed = isDisposed;
            this.isSessionBusy = isSessionBusy;
            this.getLocationScope = getLocationScope;
            this.getSessionScope = getSessionScope;
            BindDoors = bindDoors;
            CleanupAsync = cleanupAsync;
        }

        public async UniTask LoadInitialScenesAsync(string path, bool useOpenScene,
            IEnumerable<string> additionalPaths, CancellationToken cancellationToken)
        {
            // Загрузку Unity завершаем до обработки отмены, чтобы сцена оставалась доступна для очистки.
            if (!useOpenScene) await SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
            locationScene = SceneManager.GetSceneByPath(path);
            cancellationToken.ThrowIfCancellationRequested();
            foreach (string additionalPath in additionalPaths)
            {
                if (string.IsNullOrWhiteSpace(additionalPath) || !Application.CanStreamedLevelBeLoaded(additionalPath))
                    throw new ArgumentException("Additional scene must be enabled in Build Settings: " + additionalPath);
                Scene additionalScene = SceneManager.GetSceneByPath(additionalPath);
                if (additionalScene.isLoaded)
                {
                    if (!useOpenScene)
                        throw new InvalidOperationException("Additional scene is already loaded: " + additionalPath);
                }
                else
                {
                    await SceneManager.LoadSceneAsync(additionalPath, LoadSceneMode.Additive);
                    additionalScene = SceneManager.GetSceneByPath(additionalPath);
                }
                additionalScenes.Add(additionalScene);
                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        public void ActivateCurrentScene() => SceneManager.SetActiveScene(locationScene);

        public async UniTask UnloadAllAsync()
        {
            await UnloadAdditionalScenesAsync();
            if (locationScene.IsValid() && locationScene.isLoaded)
                await SceneManager.UnloadSceneAsync(locationScene);
            locationScene = default;
        }

        public void UnloadWithoutWaiting()
        {
            if (Application.isPlaying)
                foreach (Scene scene in additionalScenes)
                    if (scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1)
                        SceneManager.UnloadSceneAsync(scene);
            additionalScenes.Clear();
            if (Application.isPlaying && locationScene.IsValid() && locationScene.isLoaded && SceneManager.sceneCount > 1)
                SceneManager.UnloadSceneAsync(locationScene);
            locationScene = default;
        }
        private sealed class ConnectionCover
        {
            public readonly List<Renderer> Renderers = new List<Renderer>();
            public readonly List<Collider> Colliders = new List<Collider>();
            public readonly List<GameObject> TemporaryObjects = new List<GameObject>();
            public void Restore()
            {
                foreach (Renderer renderer in Renderers) if (renderer != null) renderer.enabled = true;
                foreach (Collider collider in Colliders) if (collider != null) collider.enabled = true;
                foreach (GameObject target in TemporaryObjects) if (target != null) target.SetActive(false);
            }
        }

        public void RestoreConnectionCovers()
        {
            foreach (ConnectionCover cover in connectionCovers.Values) cover.Restore();
            connectionCovers.Clear();
        }

        public bool CanLoadSegment(string scenePath) => !disposed && !busy && IsRunning &&
            !string.IsNullOrWhiteSpace(scenePath) && Application.CanStreamedLevelBeLoaded(scenePath);

        public bool CanChangeLocation(string scenePath) => !disposed && !busy && IsRunning &&
            !string.IsNullOrWhiteSpace(scenePath) && Application.CanStreamedLevelBeLoaded(scenePath) &&
            !SceneManager.GetSceneByPath(scenePath).isLoaded;

        internal static T FindComponent<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>(true);
                if (component != null) return component;
            }
            return null;
        }

        public async UniTask ChangeLocationAsync(string scenePath)
        {
            if (!CanChangeLocation(scenePath))
                throw new InvalidOperationException("Cannot transition to location: " + scenePath);
            busy = true;
            Scene nextScene = default;
            bool committed = false;
            using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(applicationToken, shutdownToken);
            try
            {
                TraceLoad(scenePath, "ChangeLocation LoadSceneAsync begin");
                AsyncOperation operation = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Additive);
                TraceLoad(scenePath, "ChangeLocation LoadSceneAsync returned operation");
                await operation;
                TraceLoad(scenePath, "ChangeLocation loaded and activated");
                nextScene = SceneManager.GetSceneByPath(scenePath);
                cancellation.Token.ThrowIfCancellationRequested();
                DisableLocationCameras(nextScene);
                BindDoors(nextScene, LocationScope);
                // Локации используют общие мировые координаты; игрок и камера в Bootstrap остаются на месте.
                Scene previous = locationScene;
                locationScene = nextScene;
                SceneManager.SetActiveScene(nextScene);
                committed = true;
                SessionScope.Container.Resolve<ObjectStateStore>().UnloadScene(previous);
                await SceneManager.UnloadSceneAsync(previous);
                await UnloadAdditionalScenesAsync();
                Physics.SyncTransforms();
                if (disposed) await CleanupAsync();
            }
            catch
            {
                if (!committed && nextScene.IsValid() && nextScene.isLoaded)
                    await SceneManager.UnloadSceneAsync(nextScene);
                if (disposed) await CleanupAsync();
                throw;
            }
            finally { busy = false; }
        }

        private static Transform GetArrivalMarker(Scene scene)
        {
            if (scene.path == TestLocationLauncher.BackyardPath) return LocationBindings.For<BackyardBindings>(scene).ArrivalMarker;
            if (scene.path == TestLocationLauncher.GaragePath) return LocationBindings.For<GarageBindings>(scene).ArrivalMarker;
            if (scene.path == TestLocationLauncher.SchoolPath) return LocationBindings.For<SchoolBindings>(scene).ArrivalMarker;
            throw new InvalidOperationException("No connection configured for scene: " + scene.path);
        }

        private static void ValidateConnection(Transform entrance, Transform exit)
        {
            // Локации созданы в общих мировых координатах. Загруженную статическую геометрию не перемещаем.
            if (Vector3.Distance(entrance.position, exit.position) > .01f ||
                Quaternion.Angle(entrance.rotation, exit.rotation) > .1f)
                throw new InvalidOperationException("Scene entrances must be aligned in the Editor: " +
                    exit.gameObject.scene.name + "/" + exit.name + " -> " +
                    entrance.gameObject.scene.name + "/" + entrance.name);
        }

        private static void DisableLocationCameras(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            }
        }

        // Однократное восстановление сохранённого прохода, отдельно от игровых графов.
        public async UniTask RestoreBackyardGarageAsync()
        {
            if (disposed || locationScene.path != TestLocationLauncher.BackyardPath ||
                !SessionScope.Container.Resolve<Memories.Gameplay.Memories.MemoryCollection>()
                    .Contains("backyard_baseball_second_memory")) return;
            BackyardBindings bindings = LocationBindings.For<BackyardBindings>(locationScene);
            await LoadConnectedSceneAsync(TestLocationLauncher.GaragePath, bindings.GarageAttachment, "Вход из двора");
            if (bindings == null) return;
            foreach (GameObject section in bindings.GarageFenceSections)
                if (section != null) section.SetActive(false);
        }

        // Загружает двор перед открытием сохранённого прохода из дома.
        public void RestoreCourtyard(HouseBindings house, MemoryCollection memories)
        {
            bool courtyardOpen = memories.Contains("house-tv-baseball");
            house.CourtyardOpen.gameObject.SetActive(false);
            house.CourtyardClosed.gameObject.SetActive(true);
            house.CourtyardPlaceholders.gameObject.SetActive(true);
            house.CourtyardCoverRoot.SetActive(true);
            if (courtyardOpen) RestoreCourtyardAsync(house).Forget();
        }

        private async UniTask RestoreCourtyardAsync(HouseBindings house)
        {
            await UniTask.NextFrame();
            if (house == null) return;
            await LoadConnectedSceneAsync(TestLocationLauncher.BackyardPath, house.CourtyardConnection, "Вход из дома");
            if (house == null) return;
            house.CourtyardOpen.gameObject.SetActive(true);
            house.CourtyardClosed.gameObject.SetActive(false);
            house.CourtyardPlaceholders.gameObject.SetActive(false);
            house.CourtyardCoverRoot.SetActive(false);
        }

        // Скрывает проход до загрузки соседней сцены при восстановлении локации.
        public void RestoreSchoolConnection(GarageBindings bindings, CustomVariableStore variables)
        {
            bindings.SchoolPassage.SetActive(false);
            if (variables.Get(bindings.GarageVariables, "father_final_items_delivered"))
                RestoreGarageSchoolAsync(bindings.SchoolConnection, bindings.GarageGate).Forget();
        }

        // Restore the saved passage once, without replaying gameplay graphs.
        public async UniTask RestoreGarageSchoolAsync(Transform connection, SceneAnimation gate)
        {
            using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(applicationToken,
                shutdownToken, connection.GetCancellationTokenOnDestroy());
            await UniTask.WaitUntil(() => disposed || (!busy && locationScene == connection.gameObject.scene),
                cancellationToken: cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            if (disposed) throw new OperationCanceledException();
            await LoadConnectedSceneAsync(TestLocationLauncher.SchoolPath, connection, "Garage corridor entrance");
            cancellation.Token.ThrowIfCancellationRequested();
            LocationBindings.For<GarageBindings>(connection.gameObject.scene).SchoolPassage.SetActive(true);
            gate.RestorePose(true);
        }

        public async UniTask<Scene> LoadConnectedSceneAsync(string path, Transform connection, string arrivalMarker)
        {
            if (connection == null || string.IsNullOrWhiteSpace(arrivalMarker))
                throw new ArgumentException("Segment connection and arrival marker are required.");
            Scene existing = SceneManager.GetSceneByPath(path);
            if (existing.isLoaded) return existing;
            if (disposed || busy || !Application.CanStreamedLevelBeLoaded(path))
                throw new InvalidOperationException("Cannot open connected scene: " + path);
            busy = true;
            Scene scene = default;
            UnityEngine.ThreadPriority loadingPriority = Application.backgroundLoadingPriority;
            using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(applicationToken, shutdownToken);
            try
            {
                // Keep frame updates and comic input responsive while integrating the next location.
                Application.backgroundLoadingPriority = UnityEngine.ThreadPriority.Low;
                TraceLoad(path, "Segment LoadSceneAsync begin");
                AsyncOperation operation = SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
                TraceLoad(path, "Segment LoadSceneAsync returned operation");
                await operation;
                TraceLoad(path, "Segment loaded and activated");
                scene = SceneManager.GetSceneByPath(path);
                cancellation.Token.ThrowIfCancellationRequested();
                Transform arrival = GetArrivalMarker(scene);
                if (arrival == null) throw new InvalidOperationException("Missing entrance marker: " + arrivalMarker);
                ValidateConnection(arrival, connection);
                DisableLocationCameras(scene);
                // При подгрузке из гаража интерьер появится по действию входного графа.
                // Подготовка выполняется до снимков, чтобы сохранённое состояние имело приоритет.
                if (path == TestLocationLauncher.SchoolPath)
                {
                    SchoolBindings school = LocationBindings.For<SchoolBindings>(scene);
                    school.EnvironmentInterior.gameObject.SetActive(false);
                    school.EnvironmentLockerRooms.gameObject.SetActive(false);
                    school.GymDoorClosed.gameObject.SetActive(false);
                }
                TraceLoad(path, "BindDoors begin");
                BindDoors(scene, LocationScope);
                TraceLoad(path, "BindDoors end");
                if (path == TestLocationLauncher.SchoolPath)
                {
                    SchoolBindings school = LocationBindings.For<SchoolBindings>(scene);
                    GarageBindings garage = LocationBindings.For<GarageBindings>(connection.gameObject.scene);
                    garage.GymEntrance.Initialize(LocationScope.Container.Resolve<ReactionManager>(), new[]
                    {
                        new ReactionObjectBinding("school_interior", school.EnvironmentInterior.gameObject),
                        new ReactionObjectBinding("school_locker_rooms", school.EnvironmentLockerRooms.gameObject),
                        new ReactionObjectBinding("gym_closed_door", school.GymDoorClosed.gameObject),
                    });
                }
                additionalScenes.Add(scene);
                CharacterController controller = LocationScope.Container.Resolve<PlayerMotor>().GetComponent<CharacterController>();
                float clearance = controller.radius + controller.skinWidth + .05f;
                ConnectionCover cover = new ConnectionCover();
                if (path == TestLocationLauncher.SchoolPath)
                {
                    Renderer island = LocationBindings.For<SchoolBindings>(scene).ConnectionIslandRenderer;
                    if (island != null)
                    {
                        if (island.enabled)
                        {
                            cover.Renderers.Add(island);
                            island.enabled = false;
                        }
                        foreach (Collider collider in island.GetComponents<Collider>())
                            if (collider.enabled) { cover.Colliders.Add(collider); collider.enabled = false; }
                    }
                }
                if (path == TestLocationLauncher.BackyardPath)
                {
                    BackyardBindings backyard = LocationBindings.For<BackyardBindings>(scene);
                    foreach (Transform t in backyard.ConnectionIslands)
                    {
                        foreach (Collider collider in t.GetComponentsInChildren<Collider>())
                            if (collider.enabled) { cover.Colliders.Add(collider); collider.enabled = false; }
                        foreach (Renderer renderer in t.GetComponentsInChildren<Renderer>())
                            if (renderer.enabled) { cover.Renderers.Add(renderer); renderer.enabled = false; }
                    }
                    foreach (Transform t in backyard.ConnectionHouses)
                    {
                        foreach (Collider collider in t.GetComponentsInChildren<Collider>())
                        {
                            if (!collider.enabled) continue;
                            Bounds bounds = collider.bounds;
                            Vector3 forward = connection.forward;
                            float extent = Vector3.Dot(bounds.extents,
                                new Vector3(Mathf.Abs(forward.x), Mathf.Abs(forward.y), Mathf.Abs(forward.z)));
                            if (bounds.max.y > connection.position.y + controller.radius &&
                                bounds.min.y < connection.position.y + controller.height - controller.radius)
                                clearance = Mathf.Max(clearance,
                                    Vector3.Dot(bounds.center - connection.position, forward) + extent +
                                    controller.radius + controller.skinWidth + .05f);
                            cover.Colliders.Add(collider);
                            collider.enabled = false;
                        }
                        foreach (Renderer renderer in t.GetComponentsInChildren<Renderer>())
                            if (renderer.enabled) { cover.Renderers.Add(renderer); renderer.enabled = false; }
                    }
                }
                connectionCovers[scene.handle] = cover;
                if (path == TestLocationLauncher.BackyardPath)
                {
                    // Контакт с триггером начинается только после того, как капсула игрока минует старый фасад.
                    Gameplay.Triggers.SceneTrigger trigger = LocationBindings.For<BackyardBindings>(scene).BackyardEntrance;
                    trigger.transform.SetPositionAndRotation(
                        connection.position + connection.forward * (clearance + controller.radius + .2f),
                        connection.rotation);
                }
                return scene;
            }
            catch
            {
                additionalScenes.Remove(scene);
                if (scene.IsValid() && scene.isLoaded) await SceneManager.UnloadSceneAsync(scene);
                if (disposed) await CleanupAsync();
                throw;
            }
            finally
            {
                TraceLoad(path, "Segment finally; releasing busy state");
                Application.backgroundLoadingPriority = loadingPriority;
                busy = false;
            }
        }

        public bool CanSwitchEnvironment(string scenePath)
        {
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            return !disposed && !busy && scene.IsValid() && scene.isLoaded && additionalScenes.Contains(scene);
        }

        public async UniTask SwitchEnvironmentAsync(string scenePath)
        {
            if (!CanSwitchEnvironment(scenePath))
                throw new InvalidOperationException("Окружение должно быть заранее загружено как сегмент: " + scenePath);
            busy = true;
            try { await ReplaceConnectedHouseAsync(SceneManager.GetSceneByPath(scenePath)); }
            finally { busy = false; }
        }

        public async UniTask EnterConnectedSceneAsync(Scene scene)
        {
            if (disposed || busy || !additionalScenes.Contains(scene)) return;
            busy = true;
            try
            {
                await ReplaceConnectedHouseAsync(scene);
            }
            finally { busy = false; }
        }

        private async UniTask ReplaceConnectedHouseAsync(Scene scene)
        {
            Scene previous = locationScene;
            additionalScenes.Remove(scene);
            locationScene = scene;
            SceneManager.SetActiveScene(scene);
            SessionScope.Container.Resolve<ObjectStateStore>().UnloadScene(previous);
            foreach (GameObject root in previous.GetRootGameObjects()) root.SetActive(false);
            await SceneManager.UnloadSceneAsync(previous);
            await UnloadAdditionalScenesAsync();
            // Возвращаем перекрывающуюся геометрию только после выгрузки предыдущей локации.
            if (connectionCovers.TryGetValue(scene.handle, out ConnectionCover cover))
            {
                cover.Restore();
                connectionCovers.Remove(scene.handle);
            }
            Physics.SyncTransforms();
            if (disposed) await CleanupAsync();
        }

        private async UniTask UnloadAdditionalScenesAsync()
        {
            foreach (Scene scene in additionalScenes)
                if (scene.IsValid() && scene.isLoaded)
                {
                    if (SessionScope != null) SessionScope.Container.Resolve<ObjectStateStore>().UnloadScene(scene);
                    await SceneManager.UnloadSceneAsync(scene);
                }
            additionalScenes.Clear();
        }
    }
}
