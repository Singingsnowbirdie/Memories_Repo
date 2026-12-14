using Memories.Gameplay.UI;
using UnityEditor;
using UnityEngine;

namespace Memories.Editor
{
    [CustomEditor(typeof(RandomAmbientSound))]
    public sealed class RandomAmbientSoundInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawArray("clips", "Звуки", "Звук");
            EditorGUILayout.HelpBox("Используется AudioSource на этом же объекте. Звук выбирается случайно, без повторов подряд. Если список звуков пуст, используется клип этого AudioSource.", MessageType.Info);
            SerializedProperty withoutPause = serializedObject.FindProperty("withoutPause");
            EditorGUILayout.PropertyField(withoutPause, new GUIContent("Без паузы"));
            using (new EditorGUI.DisabledScope(withoutPause.boolValue))
                DrawRange("delayRange", "Пауза между звуками, секунды");
            DrawRange("pitchRange", "Высота тона (1 — обычная)");
            DrawRange("volumeRange", "Множитель громкости (1 — полная)");
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawArray(string propertyName, string label, string elementLabel)
        {
            SerializedProperty array = serializedObject.FindProperty(propertyName);
            array.isExpanded = EditorGUILayout.Foldout(array.isExpanded, label, true);
            if (!array.isExpanded) return;
            EditorGUI.indentLevel++;
            SerializedProperty size = array.FindPropertyRelative("Array.size");
            EditorGUILayout.PropertyField(size, new GUIContent("Количество"));
            for (int index = 0; index < array.arraySize; index++)
                EditorGUILayout.PropertyField(array.GetArrayElementAtIndex(index), new GUIContent(elementLabel + " " + (index + 1)));
            EditorGUI.indentLevel--;
        }

        private void DrawRange(string propertyName, string label)
        {
            SerializedProperty range = serializedObject.FindProperty(propertyName);
            EditorGUILayout.LabelField(label);
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(range.FindPropertyRelative("x"), new GUIContent("Минимум"));
            EditorGUILayout.PropertyField(range.FindPropertyRelative("y"), new GUIContent("Максимум"));
            EditorGUI.indentLevel--;
        }
    }
}
