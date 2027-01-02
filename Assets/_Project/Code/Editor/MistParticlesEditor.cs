using Memories.Gameplay;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace Memories.Editor
{
    [CustomEditor(typeof(MistParticles)), CanEditMultipleObjects]
    public sealed class MistParticlesEditor : UnityEditor.Editor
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

            Field("tint", "Цвет", "Оттенок каждого клочка тумана.");
            Field("opacity", "Непрозрачность, %", "Чем выше значение, тем заметнее клочья. При нуле они исчезают.");
            Field("count", "Количество клочьев", "Максимальное количество на высоком качестве. На среднем и низком клочьев меньше.");
            Field("width", "Ширина клочка, м", "Базовая ширина отдельного клочка. Размер всей области задаётся масштабом объекта.");
            Field("height", "Высота клочка, м", "Уменьшите высоту, чтобы туман стелился тонким слоем.");
            Field("lifetime", "Время жизни, с", "Примерное время от появления одного клочка до его полного растворения.");
            Field("softness", "Мягкость у земли, м", "На каком расстоянии от земли и других поверхностей туман начинает растворяться.");
            Field("seed", "Зерно", "Измените число, чтобы по-другому распределить клочья внутри области.");

            EditorGUILayout.Space();
            Field("useWind", "Ветер локации", "Использовать направление, скорость и порывы ветра в сцене.");
            Field("influence", "Влияние ветра, %", "Доля скорости ветра локации. Для лёгкой дымки попробуйте 5–10 %.");
            Field("speed", "Своя скорость, м/с", "Действует, когда ветер локации отключён или отсутствует.");
            Field("direction", "Своё направление, °", "При собственном движении 0° — вдоль +Z, 90° — вдоль +X.");
            Field("followSky", "Проявлять с небом", "Скрыть клочья до появления звёзд и плавно проявить их вместе с небом.");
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

            Transform tr = ((MistParticles)target).transform;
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

            Undo.RecordObject(tr, "Изменить область тумана");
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
