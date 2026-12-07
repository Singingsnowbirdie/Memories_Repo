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
            SerializedProperty graphBinding = serializedObject.FindProperty("graphBinding");
            EditorGUILayout.PropertyField(graphBinding, new GUIContent("Граф с привязками"));
            SerializedProperty activateOnExit = serializedObject.FindProperty("activateOnExit");
            EditorGUI.showMixedValue = activateOnExit.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            int activationMode = EditorGUILayout.Popup("Когда сработает", activateOnExit.boolValue ? 1 : 0,
                new string[] { "При входе", "При выходе" });
            if (EditorGUI.EndChangeCheck()) activateOnExit.boolValue = activationMode == 1;
            EditorGUI.showMixedValue = false;
            serializedObject.ApplyModifiedProperties();
            if (graphBinding.objectReferenceValue is ReactionGraphBinding binding && binding.Graph != null)
            {
                ReactionGraph asset = binding.Graph;
                if (GUILayout.Button("Открыть граф")) NodeEditorWindow.Open(asset);
                if (!asset.TryGetSequence(out _, out string error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
            }
            else EditorGUILayout.HelpBox("Назначьте компонент ReactionGraphBinding с настроенным графом. Реакции и повторяемость задаются в графе.", MessageType.Info);
        }
    }
}
