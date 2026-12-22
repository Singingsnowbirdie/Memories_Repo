using Memories.Gameplay.Reactions;
using Memories.Gameplay.Triggers;
using UnityEditor;
using UnityEngine;

namespace Memories.Editor
{
    [CustomEditor(typeof(SceneEnterExitTrigger))]
    public sealed class SceneEnterExitTriggerInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawBinding("enterBinding", "При входе", "Граф входа");
            DrawOptions("enterOnce", "enableOnEnter", "disableOnEnter");
            DrawBinding("exitBinding", "При выходе", "Граф выхода");
            DrawOptions("exitOnce", "enableOnExit", "disableOnExit");
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawOptions(string onceProperty, string enableProperty, string disableProperty)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(onceProperty), new GUIContent("Одноразовый"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(enableProperty), new GUIContent("Включить"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty(disableProperty), new GUIContent("Выключить"), true);
            EditorGUILayout.Space();
        }
        private void DrawBinding(string propertyName, string label, string childName)
        {
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            ReactionGraphBinding binding = property.objectReferenceValue as ReactionGraphBinding;
            if (binding == null)
            {
                if (GUILayout.Button("Создать привязку: " + label))
                {
                    GameObject child = new GameObject(childName);
                    Undo.RegisterCreatedObjectUndo(child, "Создать привязку графа триггера");
                    child.transform.SetParent(((SceneEnterExitTrigger)target).transform, false);
                    property.objectReferenceValue = Undo.AddComponent<ReactionGraphBinding>(child);
                }
                return;
            }
            SerializedObject data = new SerializedObject(binding);
            data.Update();

            data.ApplyModifiedProperties();
            if (binding.Graph != null && !binding.Graph.TryGetSequence(out _, out string error))
                EditorGUILayout.HelpBox(error, MessageType.Warning);
            EditorGUILayout.Space();
        }
    }
}
