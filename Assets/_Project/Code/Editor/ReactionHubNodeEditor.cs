using System.Linq;
using Memories.Gameplay.Reactions;
using UnityEditor;
using UnityEngine;
using XNodeEditor;

namespace Memories.Editor
{
    [CustomNodeEditor(typeof(ReactionHubNode))]
    public sealed class ReactionHubNodeEditor : NodeEditor
    {
        public override void OnHeaderGUI() => GUILayout.Label("Хаб", NodeEditorResources.styles.nodeHeader, GUILayout.Height(30));
        public override void OnBodyGUI()
        {
            ReactionHubNode hub = (ReactionHubNode)target;
            NodeEditorGUILayout.PortField(new GUIContent("Вход"), hub.GetInputPort("previous"));
            EditorGUILayout.HelpBox("Ветки запускаются одновременно и независимо. Неподключённый выход завершает ветку. Зависимые действия соединяйте последовательно внутри одной ветки.", MessageType.Info);
            EditorGUILayout.Space(8);
            for (int i = 0; i < hub.Branches.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                bool remove = GUILayout.Button("−", GUILayout.Width(24));
                NodeEditorGUILayout.PortField(new GUIContent("Ветка " + (i + 1)), hub.GetOutputPort(hub.Branches[i]));
                EditorGUILayout.EndHorizontal();
                if (!remove) continue;
                Undo.RecordObjects(hub.graph.nodes.Cast<UnityEngine.Object>().Append(hub.graph).ToArray(), "Удалить ветку хаба");
                hub.RemoveBranch(i);
                foreach (XNode.Node node in hub.graph.nodes) EditorUtility.SetDirty(node);
                EditorUtility.SetDirty(hub.graph);
                NodeEditorWindow.RepaintAll();
                break;
            }
            if (GUILayout.Button("Добавить ветку"))
            {
                Undo.RecordObject(hub, "Добавить ветку хаба");
                hub.AddBranch();
                EditorUtility.SetDirty(hub);
                NodeEditorWindow.RepaintAll();
            }
            EditorGUILayout.Space(8);
            if (!hub.Validate(out string error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
        }
    }
}
