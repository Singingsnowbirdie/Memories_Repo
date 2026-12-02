using Memories.Gameplay.Reactions;
using UnityEditor;
using UnityEngine;
using XNodeEditor;

namespace Memories.Editor
{
    [CustomNodeEditor(typeof(ReactionStartNode))]
    public sealed class ReactionStartNodeEditor : NodeEditor
    {
        public override void OnHeaderGUI() => GUILayout.Label("Начало", NodeEditorResources.styles.nodeHeader, GUILayout.Height(30));
        public override void OnBodyGUI()
        {
            serializedObject.Update();
            SerializedProperty runOnce = serializedObject.FindProperty("runOnce");
            runOnce.boolValue = EditorGUILayout.ToggleLeft("Одноразовый", runOnce.boolValue);
            SerializedProperty blockControls = serializedObject.FindProperty("blockControls");
            blockControls.boolValue = EditorGUILayout.ToggleLeft("Блокировать управление", blockControls.boolValue);
            EditorGUILayout.HelpBox("Выключено: повторный запуск разрешён. Состояние хранится отдельно у каждого объекта до выгрузки сцены.", MessageType.Info);
            NodeEditorGUILayout.PortField(new GUIContent("Далее"), target.GetOutputPort("next"));
            serializedObject.ApplyModifiedProperties();
        }
    }
}
