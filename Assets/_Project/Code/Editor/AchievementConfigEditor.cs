using System.Linq;
using Memories.Gameplay;
using Memories.Gameplay.Reactions;
using UnityEditor;
using UnityEngine;

namespace Memories.Editor
{
    [CustomEditor(typeof(AchievementConfig))]
    public sealed class AchievementConfigEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script", "conditions");
            CustomVariableBank bank = serializedObject.FindProperty("bank").objectReferenceValue as CustomVariableBank;
            SerializedProperty conditions = serializedObject.FindProperty("conditions");
            EditorGUILayout.HelpBox("Сохраняйте конфиг в Resources/Achievements. ID используется для сохранения прогресса. Каждое условие достаточно выполнить один раз за любое прохождение.", MessageType.Info);
            if (bank != null)
            {
                string[] options = new[] { "Выберите переменную" }.Concat(bank.Variables.Select(v => v.Name)).ToArray();
                EditorGUILayout.LabelField("Условия (" + conditions.arraySize + ")", EditorStyles.boldLabel);
                for (int i = 0; i < conditions.arraySize; i++)
                {
                    SerializedProperty condition = conditions.GetArrayElementAtIndex(i);
                    SerializedProperty id = condition.FindPropertyRelative("variableId");
                    CustomVariableBank.Variable variable = bank.Find(id.stringValue);
                    int selected = variable == null ? 0 : bank.Variables.ToList().IndexOf(variable) + 1;
                    EditorGUILayout.BeginHorizontal();
                    int choice = EditorGUILayout.Popup(selected, options);
                    if (choice != selected)
                    {
                        variable = choice == 0 ? null : bank.Variables[choice - 1];
                        id.stringValue = variable?.Id ?? "";
                    }
                    if (variable != null)
                        EditorGUILayout.PropertyField(condition.FindPropertyRelative(
                            variable.Type == CustomVariableType.Integer ? "requiredInt" : "requiredValue"),
                            GUIContent.none, GUILayout.Width(54));
                    bool remove = GUILayout.Button("×", GUILayout.Width(24));
                    EditorGUILayout.EndHorizontal();
                    if (remove)
                    {
                        conditions.DeleteArrayElementAtIndex(i);
                        break;
                    }
                }
                if (GUILayout.Button("Добавить условие"))
                {
                    conditions.arraySize++;
                    SerializedProperty next = conditions.GetArrayElementAtIndex(conditions.arraySize - 1);
                    next.FindPropertyRelative("variableId").stringValue = "";
                    next.FindPropertyRelative("requiredValue").boolValue = true;
                    next.FindPropertyRelative("requiredInt").intValue = 0;
                }
            }
            serializedObject.ApplyModifiedProperties();
        }
    }
}
