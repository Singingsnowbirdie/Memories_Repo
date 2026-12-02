using Memories.Bootstrap;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Memories.Editor
{
    public static class OpenLocationPlay
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartOpenLocation()
        {
            if (Object.FindFirstObjectByType<AppLifetimeScope>(FindObjectsInactive.Include) != null) return;
            Scene location = SceneManager.GetActiveScene();
            string path = location.path;
            if (!path.StartsWith("Assets/_Project/Locations/") && path != AppLifetimeScope.DefaultLocationPath) return;

            // Запускаем Bootstrap только на время игры. Открытую сцену и несохранённые правки сохраняем.
            Scene runtimeScene = SceneManager.CreateScene("Editor location bootstrap");
            GameObject root = new GameObject("Запуск открытой локации");
            root.SetActive(false);
            SceneManager.MoveGameObjectToScene(root, runtimeScene);
            if (path == TestLocationLauncher.HousePath)
            {
                TestLocationLauncher launcher = root.AddComponent<TestLocationLauncher>();
                launcher.SelectedLocation = TestLocationLauncher.Location.House;
            }
            AppLifetimeScope app = root.AddComponent<AppLifetimeScope>();
            SerializedObject settings = new SerializedObject(app);
            settings.FindProperty("initialLocationPath").stringValue = path;
            if (path == TestLocationLauncher.HighwayPath)
            {
                SerializedProperty additionalScenes = settings.FindProperty("additionalLocationScenes");
                additionalScenes.arraySize = 1;
                additionalScenes.GetArrayElementAtIndex(0).stringValue = TestLocationLauncher.HousePath;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
            app.UseOpenLocationForEditorPlay = true;
            root.SetActive(true);
        }
    }
}
