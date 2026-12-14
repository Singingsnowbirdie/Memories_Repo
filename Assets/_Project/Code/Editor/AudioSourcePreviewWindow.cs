using System.Collections.Generic;
using System.Reflection;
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
        private SceneView listeningView;
        private bool previousSceneAudio;
        private AudioVelocityUpdateMode previousVelocityUpdateMode;
        private readonly List<AudioSource> suppressedAutoplay = new List<AudioSource>();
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
            EditorGUILayout.LabelField("Прослушивание настроенного AudioSource", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(playingSource != null))
                source = (AudioSource)EditorGUILayout.ObjectField("Источник", source, typeof(AudioSource), true);

            EditorGUILayout.HelpBox("Воспроизводится сам AudioSource: его громкость, Pitch, фильтры, эффекты и Audio Mixer. Настройки можно менять в обычном Inspector во время прослушивания.", MessageType.Info);
            EditorGUILayout.LabelField("В режиме редактирования 3D-звук слышен из камеры Scene View.", EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space();
            string unavailable = UnavailableReason();
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope((playingSource != null && playingSource.isPlaying) || unavailable != null))
                    if (GUILayout.Button("Прослушать")) Play();
                using (new EditorGUI.DisabledScope(playingSource == null && listeningView == null))
                    if (GUILayout.Button("Стоп")) Stop();
            }
            if (unavailable != null) EditorGUILayout.HelpBox(unavailable, MessageType.Warning);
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
                // Scene View otherwise starts every source with Play On Awake.
                foreach (AudioSource candidate in Resources.FindObjectsOfTypeAll<AudioSource>())
                {
                    if (EditorUtility.IsPersistent(candidate) || !candidate.gameObject.scene.IsValid() || !candidate.playOnAwake) continue;
                    suppressedAutoplay.Add(candidate);
                    candidate.playOnAwake = false;
                }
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

        private void Stop()
        {
            if (playingSource != null)
            {
                playingSource.Stop();
                playingSource.velocityUpdateMode = previousVelocityUpdateMode;
            }
            playingSource = null;
            if (listeningView != null) listeningView.audioPlay = previousSceneAudio;
            listeningView = null;
            foreach (AudioSource candidate in suppressedAutoplay)
                if (candidate != null) candidate.playOnAwake = true;
            suppressedAutoplay.Clear();
            SceneView.RepaintAll();
            Repaint();
        }

        private void RefreshPlayback()
        {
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
