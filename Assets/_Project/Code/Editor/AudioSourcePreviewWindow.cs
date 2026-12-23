using System.Reflection;
using Memories.Gameplay.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memories.Editor
{
    public sealed class AudioSourcePreviewWindow : EditorWindow
    {
        [SerializeField] private AudioSource source;
        private AudioSource playingSource;
        private readonly AmbientSoundPreview ambience = new AmbientSoundPreview();
        private readonly AudioZoneMix zones = new AudioZoneMix();
        private static AudioSourcePreviewWindow activePreview;
        private Vector2 zoneScroll;
        private int auditionLayer = -1;
        private double lastUpdate;
        private bool listeningAmbience;
        private SceneView listeningView;
        private bool previousSceneAudio;
        private AudioVelocityUpdateMode previousVelocityUpdateMode;
        private static readonly System.Type audioUtil = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.AudioUtil");
        private static readonly MethodInfo setListener = audioUtil?.GetMethod("SetListenerTransform", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly MethodInfo updateAudio = audioUtil?.GetMethod("UpdateAudio", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        [MenuItem("Tools/Memories/Прослушивание AudioSource")]
        private static void Open()
        {
            AudioSourcePreviewWindow window = GetWindow<AudioSourcePreviewWindow>("Прослушивание звука");
            window.minSize = new Vector2(380, 210);
            window.UseSelection();
            window.Show();
        }

        [MenuItem("CONTEXT/AudioSource/Прослушать с настройками")]
        private static void OpenForSource(MenuCommand command)
        {
            Open();
            GetWindow<AudioSourcePreviewWindow>().source = (AudioSource)command.context;
        }

        internal static void Listen(AudioZone zone, int layer = -1)
        {
            Open();
            GetWindow<AudioSourcePreviewWindow>().PlayAmbience(zone, layer);
        }

        internal static void StopPreview()
        {
            if (activePreview != null) activePreview.Stop();
        }

        internal static float PreviewGain(AudioZone zone)
        {
            if (activePreview != null)
                foreach (AudioZoneMix.Track track in activePreview.zones.Tracks)
                    if (track.Zone == zone) return track.Gain;
            return -1;
        }

        private void OnEnable()
        {
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorSceneManager.sceneClosing += OnSceneClosing;
            EditorApplication.update += RefreshPlayback;
        }

        private void OnDisable()
        {
            Stop();
            AssemblyReloadEvents.beforeAssemblyReload -= Stop;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorSceneManager.sceneClosing -= OnSceneClosing;
            EditorApplication.update -= RefreshPlayback;
        }

        private void OnSelectionChange()
        {
            if (playingSource == null) UseSelection();
            Repaint();
        }

        private void UseSelection()
        {
            if (Selection.activeGameObject != null)
            {
                AudioSource selected = Selection.activeGameObject.GetComponent<AudioSource>();
                if (selected != null) source = selected;
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Прослушивание звука и окружения", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(playingSource != null))
                source = (AudioSource)EditorGUILayout.ObjectField("Источник", source, typeof(AudioSource), true);

            if (source != null && !listeningAmbience)
                EditorGUILayout.HelpBox("Воспроизводится сам AudioSource: его громкость, Pitch, фильтры, эффекты и Audio Mixer. Настройки можно менять в обычном Inspector во время прослушивания.", MessageType.Info);
            EditorGUILayout.LabelField("В режиме редактирования 3D-звук слышен из камеры Scene View.", EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || listeningAmbience || EditorUtility.audioMasterMute))
                if (GUILayout.Button("Слушать окружение")) PlayAmbience();
            string unavailable = UnavailableReason();
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope((playingSource != null && playingSource.isPlaying) || unavailable != null))
                    if (GUILayout.Button("Прослушать")) Play();
                using (new EditorGUI.DisabledScope(playingSource == null && listeningView == null && !listeningAmbience))
                    if (GUILayout.Button("Стоп")) Stop();
            }
            if (listeningAmbience) DrawZones();
            else if (EditorUtility.audioMasterMute) EditorGUILayout.HelpBox("Звук редактора отключён (Mute Audio).", MessageType.Warning);
            else if (unavailable != null && source != null) EditorGUILayout.HelpBox(unavailable, MessageType.Warning);
            if (playingSource != null && listeningView != null && listeningView.camera != null)
            {
                float distance = Vector3.Distance(listeningView.camera.transform.position, playingSource.transform.position);
                EditorGUILayout.LabelField("Расстояние до источника: " + distance.ToString("F1") + " м");
                if (distance > playingSource.maxDistance)
                    EditorGUILayout.HelpBox("Камера Scene View за пределами Max Distance источника. Приблизьтесь к источнику для проверки затухания.", MessageType.Info);
            }
            if (playingSource != null)
                EditorGUILayout.LabelField(playingSource.isPlaying ? "Воспроизведение: " + playingSource.name : "Звук завершён. Можно прослушать снова или нажать «Стоп».");
        }

        private string UnavailableReason()
        {
            if (source == null) return "Выберите объект с AudioSource или укажите источник выше.";
            if (EditorUtility.IsPersistent(source) || !source.gameObject.scene.IsValid()) return "Откройте сцену или Prefab Mode: источник должен быть загружен в редакторе.";
            if (!source.isActiveAndEnabled) return "Источник и его объект должны быть включены.";
            if (source.clip == null) return "Назначьте AudioClip в AudioSource.";
            if (EditorUtility.audioMasterMute) return "Звук редактора отключён кнопкой Mute Audio. Включите его для прослушивания.";
            if (source.isPlaying && playingSource != source) return "Этот источник уже воспроизводится.";
            return null;
        }

        private void Play()
        {
            if (UnavailableReason() != null) return;
            Stop();
            if (!EditorApplication.isPlaying)
            {
                listeningView = SceneView.lastActiveSceneView;
                if (listeningView == null) listeningView = GetWindow<SceneView>();
                previousSceneAudio = listeningView.audioPlay;
                listeningView.audioPlay = true;
            }
            playingSource = source;
            previousVelocityUpdateMode = playingSource.velocityUpdateMode;
            if (!EditorApplication.isPlaying) playingSource.velocityUpdateMode = AudioVelocityUpdateMode.Dynamic;
            playingSource.Play();
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }

        private void DrawZones()
        {
            EditorGUILayout.LabelField("Аудиозоны: " + zones.Tracks.Count + "    Звучащие слои: " + zones.PlayingCount +
                "    Другие источники: " + ambience.Count, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(auditionLayer >= 0 ? "Прослушивание отдельного слоя в 2D." :
                "Перемещайте камеру Scene View. Solo и Mute действуют только при прослушивании. После добавления зон перезапустите прослушивание.", MessageType.Info);
            if (auditionLayer < 0 && zones.Tracks.Count == 1 && zones.Tracks[0].Zone != null &&
                listeningView != null && listeningView.camera != null &&
                zones.Tracks[0].Zone.Weight(listeningView.camera.transform.position) == 0)
                EditorGUILayout.HelpBox("Камера за пределами зоны. Переместите её внутрь или используйте ▶ у слоя для прослушивания в 2D.", MessageType.Warning);
            using (EditorGUILayout.ScrollViewScope scroll = new EditorGUILayout.ScrollViewScope(zoneScroll))
            {
                zoneScroll = scroll.scrollPosition;
                foreach (AudioZoneMix.Track track in zones.Tracks)
                {
                    if (track.Zone == null) continue;
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(track.Zone.name, EditorStyles.linkLabel, GUILayout.MinWidth(80)))
                            Selection.activeGameObject = track.Zone.gameObject;
                        EditorGUI.ProgressBar(GUILayoutUtility.GetRect(80, 18, GUILayout.Width(80)), track.Gain, track.Gain.ToString("P0"));
                        track.Solo = GUILayout.Toggle(track.Solo, "Solo", "Button", GUILayout.Width(45));
                        track.Mute = GUILayout.Toggle(track.Mute, "Mute", "Button", GUILayout.Width(45));
                    }
                }
            }
        }

        private void PlayAmbience(AudioZone selected = null, int layer = -1)
        {
            Stop();
            listeningView = SceneView.lastActiveSceneView;
            if (listeningView == null) listeningView = GetWindow<SceneView>();
            previousSceneAudio = listeningView.audioPlay;
            listeningView.audioPlay = true;
            if (selected == null)
            {
                ambience.Start(zones);
                foreach (AudioZone zone in Object.FindObjectsByType<AudioZone>(FindObjectsSortMode.None))
                    if (zone.gameObject.scene.IsValid()) zones.Add(zone);
            }
            else zones.Add(selected);
            auditionLayer = layer;
            lastUpdate = EditorApplication.timeSinceStartup;
            activePreview = this;
            listeningAmbience = true;
        }

        private void Stop()
        {
            if (activePreview == this) activePreview = null;
            zones.Dispose();
            ambience.Stop();
            listeningAmbience = false;
            if (playingSource != null)
            {
                playingSource.Stop();
                playingSource.velocityUpdateMode = previousVelocityUpdateMode;
            }
            playingSource = null;
            if (listeningView != null) listeningView.audioPlay = previousSceneAudio;
            listeningView = null;
            SceneView.RepaintAll();
            Repaint();
        }

        private void RefreshPlayback()
        {
            if (listeningAmbience)
            {
                if (listeningView == null || listeningView.camera == null) { Stop(); return; }
                setListener?.Invoke(null, new object[] { listeningView.camera.transform });
                double now = EditorApplication.timeSinceStartup;
                Vector3 position = listeningView.camera.transform.position;
                zones.Tick(position, Mathf.Min(0.1f, (float)(now - lastUpdate)), 1, auditionLayer);
                lastUpdate = now;
                ambience.Tick(position, zones.HasSolo);
                updateAudio?.Invoke(null, null);
                EditorApplication.QueuePlayerLoopUpdate();
                SceneView.RepaintAll();
                Repaint();
                return;
            }
            if (playingSource == null)
            {
                if (listeningView != null) Stop();
                return;
            }
            if (!playingSource.isActiveAndEnabled) { Stop(); return; }
            if (!EditorApplication.isPlaying && listeningView != null && listeningView.camera != null)
            {
                // Keep the editor listener on this Scene camera even while the preview window has focus.
                setListener?.Invoke(null, new object[] { listeningView.camera.transform });
                updateAudio?.Invoke(null, null);
            }
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
            Repaint();
        }

        private void OnPlayModeChanged(PlayModeStateChange state) => Stop();
        private void OnSceneClosing(Scene scene, bool removingScene) => Stop();
    }
}
