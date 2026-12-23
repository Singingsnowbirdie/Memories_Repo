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
        private readonly Action<string> selectMusic;
        private bool transitioning;
        private bool busy { get => transitioning || isSessionBusy(); set => transitioning = value; }
        private bool disposed => isDisposed();
        private LocationLifetimeScope LocationScope => getLocationScope();
        private SessionLifetimeScope SessionScope => getSessionScope();
        private bool IsRunning => LocationScope != null;
        public bool IsBusy => transitioning;
        [System.Diagnostics.Conditional("MEMORIES_MEMORY_DIAGNOSTICS")]
        private static void TraceLoad(string path, string message) => Debug.Log(
            $"[MemoryDiag][Load] t={Time.realtimeSinceStartupAsDouble:F3} frame={Time.frameCount} path={path} {message}");
        public Scene CurrentScene { get; private set; }
        private Scene locationScene { get => CurrentScene; set => CurrentScene = value; }
        private readonly List<Scene> additionalScenes = new List<Scene>();
        private readonly Dictionary<string, SegmentPreload> preloads = new Dictionary<string, SegmentPreload>();

        private sealed class SegmentPreload
        {
            public readonly CancellationTokenSource Cancellation;
            public readonly UniTaskCompletionSource<AsyncOperation> Completion = new UniTaskCompletionSource<AsyncOperation>();
            public UniTask<AsyncOperation> Task => Completion.Task;
            public AsyncOperation Operation;

            public SegmentPreload(CancellationToken applicationToken, CancellationToken shutdownToken) =>
                Cancellation = CancellationTokenSource.CreateLinkedTokenSource(applicationToken, shutdownToken);

            public void Cancel()
            {
                // Release Unity's scene-operation queue even when readiness has not
                // reached 0.9 yet. The already-started native load cannot be aborted.
                if (Operation != null) Operation.allowSceneActivation = true;
                Cancellation.Cancel();
            }
        }
        public IReadOnlyList<Scene> AdditionalScenes => additionalScenes;
        private readonly Dictionary<int, ConnectionCover> connectionCovers = new Dictionary<int, ConnectionCover>();

        public LocationTransitions(CancellationToken applicationToken, CancellationToken shutdownToken,
            Func<bool> isDisposed, Func<bool> isSessionBusy,
            Func<LocationLifetimeScope> getLocationScope, Func<SessionLifetimeScope> getSessionScope,
            Action<Scene, LocationLifetimeScope> bindDoors, Func<UniTask> cleanupAsync, Action<string> selectMusic)
        {
            this.applicationToken = applicationToken;
            this.shutdownToken = shutdownToken;
            this.isDisposed = isDisposed;
            this.isSessionBusy = isSessionBusy;
            this.getLocationScope = getLocationScope;
            this.getSessionScope = getSessionScope;
            BindDoors = bindDoors;
            CleanupAsync = cleanupAsync;
            this.selectMusic = selectMusic;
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

        public void ActivateCurrentScene(bool immediateLighting = false)
        {
            SceneManager.SetActiveScene(locationScene);
            Gameplay.GhostCosmosSky.SetAmbientLocation(locationScene.name, immediateLighting);
            selectMusic(locationScene.path);
        }

        public async UniTask UnloadAllAsync()
        {
            await DiscardPreloadsAsync();
            await UnloadAdditionalScenesAsync();
            if (locationScene.IsValid() && locationScene.isLoaded)
                await SceneManager.UnloadSceneAsync(locationScene);
            locationScene = default;
        }

        public void UnloadWithoutWaiting()
        {
            DiscardPreloadsAsync().Forget();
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
            private Light hiddenLight;

            public void HideLight(Light light)
            {
                if (light == null || !light.enabled) return;
                hiddenLight = light;
                light.enabled = false;
            }

            public void Restore()
            {
                foreach (Renderer renderer in Renderers) if (renderer != null) renderer.enabled = true;
                foreach (Collider collider in Colliders) if (collider != null) collider.enabled = true;
                if (hiddenLight != null) hiddenLight.enabled = true;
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

        public void PrepareCurrentSceneDependencies()
        {
            // Infrastructure only: prepare the next scene without activating it or
            // changing quest state. Called once when the current location is ready.
            if (disposed || busy || !IsRunning) return;
            if (locationScene.path == "Assets/_Project/Locations/Park.unity")
            {
#if !MEMORIES_PARK_BENCHMARK
                PreloadSegment("Assets/_Project/Locations/Hangar.unity");
#endif
                return;
            }
            if (locationScene.path == TestLocationLauncher.SchoolPath)
            {
                PreloadSegment("Assets/_Project/Locations/Park.unity");
                return;
            }
            if (locationScene.path == TestLocationLauncher.GaragePath)
            {
                PreloadSegment(TestLocationLauncher.SchoolPath);
                return;
            }
            if (locationScene.path == TestLocationLauncher.BackyardPath)
            {
                PreloadSegment(TestLocationLauncher.GaragePath);
                return;
            }
            bool houseIsAvailable = locationScene.path == TestLocationLauncher.HousePath ||
                (locationScene.path == TestLocationLauncher.HighwayPath &&
                 SceneManager.GetSceneByPath(TestLocationLauncher.HousePath).isLoaded);
            if (!houseIsAvailable || !Application.CanStreamedLevelBeLoaded(TestLocationLauncher.BackyardPath)) return;
            PreloadSegment(TestLocationLauncher.BackyardPath);
        }

        public void PreloadSegment(string path)
        {
            if (disposed || !IsRunning || string.IsNullOrWhiteSpace(path) || !Application.CanStreamedLevelBeLoaded(path))
                throw new InvalidOperationException("Cannot preload segment: " + path);
            if (SceneManager.GetSceneByPath(path).isLoaded || preloads.ContainsKey(path)) return;
            if (busy || preloads.Count != 0)
                throw new InvalidOperationException("Another segment is still being prepared.");
            SegmentPreload request = new SegmentPreload(applicationToken, shutdownToken);
            preloads.Add(path, request);
            RunPreloadAsync(path, request).Forget();
        }

        private async UniTask RunPreloadAsync(string path, SegmentPreload request)
        {
            try
            {
                TraceLoad(path, $"Preload preparation begin source={locationScene.path}");
                AsyncOperation operation = await PrepareSegmentAsync(path, request);
                request.Completion.TrySetResult(operation);
            }
            catch (Exception exception)
            {
                if (preloads.TryGetValue(path, out SegmentPreload current) && ReferenceEquals(current, request))
                    preloads.Remove(path);
                request.Cancellation.Dispose();
                if (exception is OperationCanceledException canceled)
                    request.Completion.TrySetCanceled(canceled.CancellationToken);
                else
                {
                    request.Completion.TrySetException(exception);
                    Debug.LogException(exception);
                }
            }
        }

        private async UniTask<AsyncOperation> PrepareSegmentAsync(string path, SegmentPreload request)
        {
            CancellationToken token = request.Cancellation.Token;
            List<UnityEngine.Object> retained = await SegmentAssetPreparation.PrepareAsync(path, token);
            token.ThrowIfCancellationRequested();
            TraceLoad(path, "Preload begin; activation deferred");
            using IDisposable budget = SegmentAssetPreparation.UseLoadingBudget();
            AsyncOperation operation = null;
            try
            {
                operation = SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
                request.Operation = operation;
                operation.allowSceneActivation = false;
                operation.priority = -1;
                // This observes only the native loading operation, never gameplay progress.
                await UniTask.WaitUntil(() => operation.progress >= .9f || operation.isDone,
                    cancellationToken: token, cancelImmediately: true);
                TraceLoad(path, "Preload ready");
                GC.KeepAlive(retained);
                return operation;
            }
            catch
            {
                if (operation != null && Application.isPlaying)
                {
                    operation.allowSceneActivation = true;
                    await operation;
                    Scene abandoned = SceneManager.GetSceneByPath(path);
                    if (abandoned.isLoaded) await SceneManager.UnloadSceneAsync(abandoned);
                }
                throw;
            }
        }

        internal async UniTask DiscardPreloadsAsync()
        {
            KeyValuePair<string, SegmentPreload>[] pending = new List<KeyValuePair<string, SegmentPreload>>(preloads).ToArray();
            preloads.Clear();
            // Cancel every preparation before awaiting any native cleanup. Do not
            // finish the remaining asset list just to throw the result away.
            foreach (KeyValuePair<string, SegmentPreload> entry in pending) entry.Value.Cancel();
            foreach (KeyValuePair<string, SegmentPreload> entry in pending)
            {
                // Asset preparation has no scene to clean up. Its producer observes
                // cancellation and disposes its source; a new session need not wait
                // for an outstanding file read or editor asset operation to return.
                if (entry.Value.Operation == null) continue;
                try
                {
                    AsyncOperation operation = await entry.Value.Task;
                    if (!Application.isPlaying) continue;
                    operation.allowSceneActivation = true;
                    await operation;
                    Scene abandoned = SceneManager.GetSceneByPath(entry.Key);
                    if (abandoned.isLoaded) await SceneManager.UnloadSceneAsync(abandoned);
                }
                catch (OperationCanceledException) { }
                catch (Exception exception) { Debug.LogException(exception); }
                finally { entry.Value.Cancellation.Dispose(); }
            }
        }

        private async UniTask<AsyncOperation> BeginPreparedSceneLoadAsync(string path, CancellationToken token)
        {
            if (preloads.TryGetValue(path, out SegmentPreload prepared))
            {
                preloads.Remove(path);
                try
                {
                    AsyncOperation pending = await prepared.Task;
                    pending.allowSceneActivation = true;
                    return pending;
                }
                finally { prepared.Cancellation.Dispose(); }
            }
            await DiscardPreloadsAsync();
            List<UnityEngine.Object> retained = await SegmentAssetPreparation.PrepareAsync(path, token);
            token.ThrowIfCancellationRequested();
            AsyncOperation operation = SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive);
            operation.priority = -1;
            GC.KeepAlive(retained);
            return operation;
        }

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
            using IDisposable budget = SegmentAssetPreparation.UseLoadingBudget();
            using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(applicationToken, shutdownToken);
            try
            {
                TraceLoad(scenePath, "ChangeLocation LoadSceneAsync begin");
                AsyncOperation operation = await BeginPreparedSceneLoadAsync(scenePath, cancellation.Token);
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
                ActivateCurrentScene();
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
            PrepareCurrentSceneDependencies();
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
            gate.GetComponent<ObjectStateTracker>()?.Capture();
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
            using IDisposable budget = SegmentAssetPreparation.UseLoadingBudget();
            using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(applicationToken, shutdownToken);
            try
            {
                // Keep frame updates and comic input responsive while integrating the next location.
                TraceLoad(path, "Segment LoadSceneAsync begin");
                AsyncOperation operation = await BeginPreparedSceneLoadAsync(path, cancellation.Token);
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
                    garage.GymEntrance.GraphBinding.Initialize(LocationScope.Container.Resolve<ReactionManager>(), new[]
                    {
                        new ReactionObjectBinding("school_interior", school.EnvironmentInterior.gameObject),
                        new ReactionObjectBinding("school_locker_rooms", school.EnvironmentLockerRooms.gameObject),
                        new ReactionObjectBinding("gym_closed_door", school.GymDoorClosed.gameObject),
                    });
                    garage.GymEntrance.Initialize(LocationScope.Container.Resolve<ReactionManager>());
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
                    cover.HideLight(backyard.IslandSixLight);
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
            PrepareCurrentSceneDependencies();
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
            PrepareCurrentSceneDependencies();
        }

        private async UniTask ReplaceConnectedHouseAsync(Scene scene)
        {
            Scene previous = locationScene;
            additionalScenes.Remove(scene);
            locationScene = scene;
            ActivateCurrentScene();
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
