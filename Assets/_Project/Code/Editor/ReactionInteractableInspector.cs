using Memories.Gameplay.Interaction;
using Memories.Gameplay.Reactions;
using UnityEditor;
using UnityEngine;
using XNodeEditor;

namespace Memories.Editor
{
    [CustomEditor(typeof(ReactionInteractable))]
    public sealed class ReactionInteractableInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("initiallyInteractable"), new GUIContent("Доступен изначально"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("prompt"), new GUIContent("Подсказка"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("promptLocalizationKey"), new GUIContent("Ключ локализации"));
            SerializedProperty graph = serializedObject.FindProperty("graph");
            EditorGUILayout.PropertyField(graph, new GUIContent("Граф реакций"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("objectBindings"), new GUIContent("Объекты графа"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("customReactions"), new GUIContent("Кастомные реакции"), true);
            serializedObject.ApplyModifiedProperties();
            if (graph.objectReferenceValue is ReactionGraph asset)
            {
                if (GUILayout.Button("Открыть граф реакций")) NodeEditorWindow.Open(asset);
                if (!asset.TryGetSequence(out _, out string error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
            }
            else EditorGUILayout.HelpBox("Назначьте граф реакций. На объекте или его дочернем объекте нужен обычный коллайдер, без Is Trigger.", MessageType.Info);
        }
    }
}
