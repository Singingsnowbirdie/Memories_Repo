using Memories.Gameplay.Triggers;
using Memories.Gameplay.Reactions;
using UnityEditor;
using UnityEngine;
using XNodeEditor;

namespace Memories.Editor
{
    [CustomEditor(typeof(SceneTrigger))]
    public sealed class SceneTriggerInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty graph = serializedObject.FindProperty("graph");
            EditorGUILayout.PropertyField(graph, new GUIContent("Граф реакций"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("objectBindings"), new GUIContent("Объекты графа"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("customReactions"), new GUIContent("Кастомные реакции"), true);
            serializedObject.ApplyModifiedProperties();
            if (graph.objectReferenceValue is ReactionGraph asset)
            {
                if (GUILayout.Button("Открыть граф")) NodeEditorWindow.Open(asset);
                if (!asset.TryGetSequence(out _, out string error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
            }
            else EditorGUILayout.HelpBox("Создайте Memories → Reaction Graph и назначьте его сюда. Реакции и повторяемость задаются в графе.", MessageType.Info);
        }
    }
}
