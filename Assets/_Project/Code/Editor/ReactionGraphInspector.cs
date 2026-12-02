using Memories.Gameplay.Reactions;
using UnityEditor;
using UnityEngine;
using XNodeEditor;

namespace Memories.Editor
{
    [CustomEditor(typeof(ReactionGraph))]
    public sealed class ReactionGraphInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            ReactionGraph graph = (ReactionGraph)target;
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("objectKeys"), new GUIContent("Имена объектов"), true);
            EditorGUILayout.HelpBox("Задайте уникальные имена. Ссылки на объекты сцены назначаются в разделе «Объекты графа» на запускающем компоненте. При переименовании обновите ноды и привязки.", MessageType.Info);
            serializedObject.ApplyModifiedProperties();
            if (GUILayout.Button("Открыть граф реакций")) NodeEditorWindow.Open(graph);
            EditorGUILayout.HelpBox("Настройте повторяемость в ноде «Начало». Реакции выполняются последовательно; каждая ждёт завершения предыдущей.", MessageType.Info);
            if (graph.TryGetSequence(out System.Collections.Generic.List<ReactionNode> actions, out string error))
                EditorGUILayout.HelpBox((graph.RunOnce ? "Одноразовый" : "Многоразовый") + ". Реакций: " + actions.Count, MessageType.Info);
            else EditorGUILayout.HelpBox(error, MessageType.Warning);
        }
    }
}
