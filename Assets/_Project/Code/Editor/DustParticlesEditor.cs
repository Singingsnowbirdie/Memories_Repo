using Memories.Gameplay;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Memories.Editor
{
    [CustomEditor(typeof(DustParticles)), CanEditMultipleObjects]
    public sealed class DustParticlesEditor : UnityEditor.Editor
    {
        private readonly BoxBoundsHandle area = new BoxBoundsHandle();
        private bool editing;
        private bool toolsWereHidden;

        private void SetEditing(bool enabled)
        {
            if (editing == enabled) return;
            if (enabled) toolsWereHidden = Tools.hidden;
            editing = enabled;
            Tools.hidden = enabled || toolsWereHidden;
            SceneView.RepaintAll();
            Repaint();
        }

        private void OnDisable() => SetEditing(false);

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            bool multiple = serializedObject.isEditingMultipleObjects;
            if (multiple) SetEditing(false);
            using (new EditorGUI.DisabledScope(multiple))
            {
                if (GUILayout.Button(editing ? "Завершить редактирование" : "Редактировать область"))
                    SetEditing(!editing);
            }
            if (editing)
                EditorGUILayout.HelpBox("В окне сцены потяните за точку в центре нужной грани. Для выхода нажмите Esc.", MessageType.Info);
            else if (multiple)
                EditorGUILayout.HelpBox("Для настройки границ выберите один объект.", MessageType.Info);

            Field("insideOnly", "Только изнутри", "Пыль плавно исчезает при выходе камеры за границу. Для просмотра в окне сцены переместите камеру внутрь.");
            EditorGUILayout.LabelField("Пылинки", EditorStyles.boldLabel);
            Field("tint", "Цвет", "Оттенок пыли при белом освещении.");
            Field("opacity", "Непрозрачность, %", "Максимальная непрозрачность в центре пылинки.");
            Field("count", "Количество", "Число пылинок во всей области. При растягивании области плотность уменьшается.");
            Field("diameter", "Диаметр, мм", "Размер отдельных пылинок немного различается.");
            Field("distance", "Дальность, м", "Вдали пылинки плавно исчезают.");
            Field("minimumLight", "Видимость в темноте", "При нуле в полной темноте пыли не видно. Под лампами она становится ярче.");
            Field("seed", "Зерно", "Измените число, чтобы перераспределить пылинки.");
            EditorGUILayout.LabelField("Движение", EditorStyles.boldLabel);
            Field("speed", "Скорость, см/с", "Примерная скорость плавного движения. Ноль останавливает пыль.");
            Field("drift", "Размах, см", "Максимальное отклонение от исходной точки по каждой оси. Ветер не влияет на пыль.");
            if (serializedObject.ApplyModifiedProperties()) SceneView.RepaintAll();
        }

        private void OnSceneGUI()
        {
            if (!editing) return;
            Event current = Event.current;
            if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape && GUIUtility.hotControl == 0)
            {
                current.Use();
                SetEditing(false);
                return;
            }

            Transform tr = ((DustParticles)target).transform;
            // Keep the handle space fixed while the object's centre and scale change.
            Matrix4x4 parent = tr.parent == null ? Matrix4x4.identity : tr.parent.localToWorldMatrix;
            using (new Handles.DrawingScope(Color.cyan, parent * Matrix4x4.Rotate(tr.localRotation)))
            {
                area.center = Quaternion.Inverse(tr.localRotation) * tr.localPosition;
                Vector3 scale = tr.localScale;
                area.size = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                EditorGUI.BeginChangeCheck();
                area.DrawHandle();
                if (EditorGUI.EndChangeCheck()) ApplyArea(tr, area.center, area.size);
            }
        }

        private static void ApplyArea(Transform tr, Vector3 center, Vector3 size)
        {
            Vector3 scale = tr.localScale;
            for (int axis = 0; axis < 3; axis++)
                scale[axis] = Mathf.Sign(scale[axis]) * Mathf.Max(0.01f, size[axis]);

            Undo.RecordObject(tr, "Изменить область пыли");
            tr.localPosition = tr.localRotation * center;
            tr.localScale = scale;
            PrefabUtility.RecordPrefabInstancePropertyModifications(tr);
        }

        private void Field(string name, string label, string hint)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(name), new GUIContent(label, hint));
        }
    }
}
