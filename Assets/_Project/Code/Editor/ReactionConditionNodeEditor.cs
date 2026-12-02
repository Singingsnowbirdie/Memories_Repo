using Memories.Gameplay.Interaction;
using Memories.Gameplay.Reactions;
using UnityEditor;
using UnityEngine;
using XNodeEditor;

namespace Memories.Editor
{
    [CustomNodeEditor(typeof(ReactionConditionNode))]
    public sealed class ReactionConditionNodeEditor : NodeEditor
    {
        public override void OnHeaderGUI() => GUILayout.Label("Условие", NodeEditorResources.styles.nodeHeader, GUILayout.Height(30));
        public override void OnBodyGUI()
        {
            serializedObject.Update();
            NodeEditorGUILayout.PortField(new GUIContent("Вход"), target.GetInputPort("previous"));
            SerializedProperty kind = serializedObject.FindProperty("kind");
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Тип проверки");
            EditorGUILayout.LabelField("Значение кастомной переменной");
            EditorGUILayout.Space(8);
            if (kind.intValue != (int)ReactionConditionKind.CustomVariable)
            {
                EditorGUILayout.HelpBox("Устаревшая проверка инвентаря. Замените её проверкой переменной прогресса.", MessageType.Error);
                if (GUILayout.Button("Использовать кастомную переменную"))
                    kind.intValue = (int)ReactionConditionKind.CustomVariable;
            }
            else if (kind.intValue == (int)ReactionConditionKind.CustomVariable)
            {
                SerializedProperty bankProperty = serializedObject.FindProperty("variableBank");
                EditorGUILayout.LabelField("Банк переменных");
                EditorGUILayout.PropertyField(bankProperty, GUIContent.none);
                EditorGUILayout.Space(6);
                CustomVariableBank bank = bankProperty.objectReferenceValue as CustomVariableBank;
                if (bank != null)
                {
                    SerializedProperty id = serializedObject.FindProperty("variableId");
                    string[] names = new string[bank.Variables.Count + 1];
                    names[0] = string.IsNullOrEmpty(id.stringValue) ? "Выберите переменную" : "Переменная не найдена";
                    int selected = 0;
                    for (int i = 0; i < bank.Variables.Count; i++)
                    {
                        CustomVariableBank.Variable variable = bank.Variables[i];
                        names[i + 1] = (i + 1) + ". " + variable.Name;
                        if (variable.Id == id.stringValue) selected = i + 1;
                    }
                    EditorGUILayout.LabelField("Переменная");
                    EditorGUI.BeginChangeCheck();
                    int chosen = EditorGUILayout.Popup(selected, names);
                    if (EditorGUI.EndChangeCheck()) id.stringValue = chosen == 0 ? "" : bank.Variables[chosen - 1].Id;
                }
                else EditorGUILayout.HelpBox("Создайте банк через Assets → Create → Memories → Custom Variable Bank или назначьте готовый.", MessageType.Info);
            }
            if (kind.intValue == (int)ReactionConditionKind.CustomVariable)
            {
                CustomVariableBank bank = serializedObject.FindProperty("variableBank").objectReferenceValue as CustomVariableBank;
                if (bank?.Find(serializedObject.FindProperty("variableId").stringValue)?.Type == CustomVariableType.Integer)
                {
                    SerializedProperty comparison = serializedObject.FindProperty("integerComparison");
                    comparison.enumValueIndex = EditorGUILayout.Popup("Сравнение", comparison.enumValueIndex,
                        new[] { "=", "≠", "<", "≤", ">", "≥" });
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("integerValue"), new GUIContent("Значение"));
                }
            }
            EditorGUILayout.Space(10);
            NodeEditorGUILayout.PortField(new GUIContent("Если да"), target.GetOutputPort("ifPresent"));
            NodeEditorGUILayout.PortField(new GUIContent("Если нет"), target.GetOutputPort("ifAbsent"));
            serializedObject.ApplyModifiedProperties();
            if (!((ReactionConditionNode)target).Validate(out string error))
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.HelpBox(error, MessageType.Warning);
            }
            EditorGUILayout.Space(4);
        }
    }
}
