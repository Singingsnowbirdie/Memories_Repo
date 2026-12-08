using System;
using System.IO;
using Memories.Gameplay.Reactions;
using UnityEditor;
using UnityEngine;
using XNodeEditor;

namespace Memories.Editor
{
    [CustomNodeGraphEditor(typeof(ReactionGraph))]
    public sealed class ReactionGraphEditor : NodeGraphEditor
    {
        public override string GetNodeMenuName(Type type)
        {
            if (type == typeof(ReactionStartNode)) return "Начало";
            if (type == typeof(ReactionNode)) return "Реакция";
            if (type == typeof(ReactionConditionNode)) return "Условие";
            if (type == typeof(ReactionRandomNode)) return "Случайный выбор";
            if (type == typeof(ReactionHubNode)) return "Хаб";
            return null;
        }

        [MenuItem("Assets/Create/Memories/Reaction Graph")]
        private static void CreateGraph()
        {
            string folder = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (!string.IsNullOrEmpty(folder) && !AssetDatabase.IsValidFolder(folder))
                folder = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder)) folder = "Assets";
            string path = EditorUtility.SaveFilePanelInProject("Создать граф реакций", "ReactionGraph", "asset", "Выберите папку для графа.", folder);
            if (string.IsNullOrEmpty(path)) return;
            ReactionGraph graph = ScriptableObject.CreateInstance<ReactionGraph>();
            ReactionStartNode start = graph.AddNode<ReactionStartNode>();
            ReactionNode action = graph.AddNode<ReactionNode>();
            start.position = Vector2.zero;
            action.position = new Vector2(300, 0);
            start.GetOutputPort("next").Connect(action.GetInputPort("previous"));
            AssetDatabase.CreateAsset(graph, path);
            foreach (XNode.Node node in graph.nodes) AssetDatabase.AddObjectToAsset(node, graph);
            EditorUtility.SetDirty(graph);
            AssetDatabase.SaveAssets();
            Selection.activeObject = graph;
            NodeEditorWindow.Open(graph);
        }
    }
}
