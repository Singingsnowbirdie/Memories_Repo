using Memories.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Memories.Editor
{
    [CustomEditor(typeof(LocalMistVolume)), CanEditMultipleObjects]
    public sealed class LocalMistVolumeEditor : UnityEditor.Editor
    {
        [MenuItem("GameObject/Эффекты/Объёмный туман", false, 10)]
        [MenuItem("Tools/Объёмный туман/Создать")]
        private static void CreateVolume(MenuCommand command)
        {
            GameObject go = new GameObject("Объёмный туман");
            GameObject parent = command.context as GameObject;
            GameObjectUtility.SetParentAndAlign(go, parent);
            if (parent == null && SceneView.lastActiveSceneView != null)
                go.transform.position = SceneView.lastActiveSceneView.pivot;
            go.transform.localScale = new Vector3(12, 4, 12);
            go.AddComponent<LocalMistVolume>();
            Undo.RegisterCreatedObjectUndo(go, "Создать объёмный туман");
            Selection.activeGameObject = go;
        }

        [MenuItem("Tools/Объёмный туман/Выбрать все в текущей сцене")]
        private static void SelectVolumes()
        {
            System.Collections.Generic.List<GameObject> volumes = new System.Collections.Generic.List<GameObject>();
            foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (LocalMistVolume volume in root.GetComponentsInChildren<LocalMistVolume>(true))
                    volumes.Add(volume.gameObject);
            if (volumes.Count == 0)
                EditorUtility.DisplayDialog("Объёмный туман", "В текущей сцене нет объёмов тумана.", "Закрыть");
            else Selection.objects = volumes.ToArray();
        }

        private SerializedProperty Field(string name, string label, string hint)
        {
            SerializedProperty field = serializedObject.FindProperty(name);
            EditorGUILayout.PropertyField(field, new GUIContent(label, hint));
            return field;
        }

        private static void Section(string title)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            Section("Объёмный туман");
            Material material = ((LocalMistVolume)target).GetComponent<MeshRenderer>().sharedMaterial;
            if (material == null || material.shader.name != "Memories/LocalMist")
            {
                EditorGUILayout.HelpBox("Нужен отдельный объект с материалом тумана. Создайте его через «Объёмный туман → Создать» в меню Tools.", MessageType.Warning);
                return;
            }
            EditorGUILayout.HelpBox("Перемещайте, поворачивайте и масштабируйте объект инструментами сцены. Настройки действуют только на выбранные объекты.", MessageType.Info);
            Field("tint", "Цвет", "Основной оттенок дымки.");
            Field("density", "Плотность", "Чем выше значение, тем быстрее туман сгущается с расстоянием.");
            Field("opacity", "Непрозрачность, %", "Максимальная непрозрачность даже при взгляде сквозь весь объём.");
            Field("variation", "Неоднородность, %", "При нуле туман ровный, без движущихся сгустков.");

            Section("Мягкость границ");
            Field("margin", "Отступ по ширине, %", "Свободное пространство с каждой стороны по местной оси X.");
            Field("softenX", "По ширине, %", "Мягкость боковых краёв по местной оси X. При 100 % переход тянется до центра.");
            Field("softenY", "По высоте, %", "Плавность растворения у верхней и нижней границ по местной оси Y.");
            Field("softenZ", "По длине, %", "Плавность растворения спереди и сзади по местной оси Z.");

            Section("Движение и свет");
            Field("direction", "Направление, °", "Направление ветра в мире. 0° — вдоль +Z, 90° — вдоль +X.");
            Field("speed", "Скорость, м/с", "Ноль останавливает движение.");
            Field("scattering", "Рассеяние света, %", "Влияние освещения. На высоком качестве учитываются и дополнительные источники.");
            Field("followSky", "Проявлять с небом", "Скрывать туман во время полной темноты и проявлять вместе со звёздами.");

            Section("Расстояние от камеры");
            if (Field("distanceFade", "По расстоянию", "Оставить ближнюю часть объёма прозрачной.").boolValue)
            {
                Field("startDistance", "Начало, м", "До этой дистанции тумана нет.");
                Field("fadeDistance", "Длина перехода, м", "Расстояние от начала до полной плотности. Ноль — без плавного перехода.");
            }

            Section("Направление взгляда");
            if (Field("limitView", "По углу взгляда", "Ограничить видимость относительно синей оси Z объекта.").boolValue)
            {
                Field("bothDirections", "В обе стороны", "Учитывать оба направления оси Z. Иначе только направление синей стрелки.");
                Field("fullAngle", "Полная видимость, °", "До этого угла отклонения от оси туман виден полностью.");
                Field("endAngle", "Исчезновение, °", "При этом угле туман исчезает. Значение должно быть больше угла полной видимости.");
            }
            if (serializedObject.ApplyModifiedProperties()) SceneView.RepaintAll();
        }

        private void OnSceneGUI()
        {
            Transform tr = ((LocalMistVolume)target).transform;
            using (new Handles.DrawingScope(new Color(0.5f, 0.85f, 1f, 0.8f), tr.localToWorldMatrix))
                Handles.DrawWireCube(Vector3.zero, Vector3.one);
        }
    }
}
