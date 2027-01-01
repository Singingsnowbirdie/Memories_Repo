using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memories.Editor
{
    public sealed class LocationWorkspace : EditorWindow
    {
        private const string BootstrapPath = "Assets/_Project/Scenes/Bootstrap.unity";
        private const string LocationsFolder = "Assets/_Project/Locations";
        private readonly HashSet<string> selected = new HashSet<string>();
        private string[] paths;
        private Vector2 scroll;

        [MenuItem("Tools/Memories/Локации на Bootstrap")]
        private static void Open()
        {
            GetWindow<LocationWorkspace>("Локации на Bootstrap");
        }

        private void OnEnable()
        {
            paths = AssetDatabase.FindAssets("t:Scene", new[] { LocationsFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path)
                .ToArray();
            selected.Clear();
            foreach (string path in paths)
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                if (scene.IsValid() && scene.isLoaded)
                    selected.Add(path);
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Локации на Bootstrap", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Останутся открыты Bootstrap и отмеченные сцены.",
                EditorStyles.wordWrappedLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (string path in paths)
            {
                bool wasSelected = selected.Contains(path);
                bool isSelected = EditorGUILayout.ToggleLeft(Path.GetFileNameWithoutExtension(path), wasSelected);
                if (isSelected == wasSelected)
                    continue;
                if (isSelected)
                    selected.Add(path);
                else
                    selected.Remove(path);
            }
            EditorGUILayout.EndScrollView();

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("Открыть выбранные с Bootstrap"))
                    ApplySelection();
            }
        }

        private void ApplySelection()
        {
            List<Scene> toClose = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.path != BootstrapPath && !selected.Contains(scene.path))
                    toClose.Add(scene);
            }

            if (toClose.Count > 0 && !EditorSceneManager.SaveModifiedScenesIfUserWantsTo(toClose.ToArray()))
                return;

            Scene bootstrap = OpenIfNeeded(BootstrapPath);
            foreach (string path in paths)
            {
                if (selected.Contains(path))
                    OpenIfNeeded(path);
            }

            SceneManager.SetActiveScene(bootstrap);
            foreach (Scene scene in toClose)
                EditorSceneManager.CloseScene(scene, true);
        }

        private static Scene OpenIfNeeded(string path)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            return scene.IsValid() && scene.isLoaded
                ? scene
                : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }
    }
}
