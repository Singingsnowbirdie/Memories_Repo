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
            SerializedProperty activateOnExit = serializedObject.FindProperty("activateOnExit");
            EditorGUI.showMixedValue = activateOnExit.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            int activationMode = EditorGUILayout.Popup("Когда сработает", activateOnExit.boolValue ? 1 : 0,
                new string[] { "При входе", "При выходе" });
            if (EditorGUI.EndChangeCheck()) activateOnExit.boolValue = activationMode == 1;
            EditorGUI.showMixedValue = false;
            SerializedProperty runOnce = serializedObject.FindProperty("runOnce");
            EditorGUILayout.PropertyField(runOnce, new GUIContent("Одноразовый"));
            serializedObject.ApplyModifiedProperties();
            ReactionGraphBinding binding = ((SceneTrigger)target).GraphBinding;
            if (binding != null && binding.Graph != null)
            {
                ReactionGraph asset = binding.Graph;
                if (runOnce.boolValue && binding.GetComponent<ObjectStateTracker>() == null)
                    EditorGUILayout.HelpBox("Для сохранения срабатывания добавьте ObjectStateTracker с уникальным ID на объект триггера.", MessageType.Warning);
                if (GUILayout.Button("Открыть граф")) NodeEditorWindow.Open(asset);
                if (!asset.TryGetSequence(out _, out string error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
            }
            else EditorGUILayout.HelpBox("Настройте граф в компоненте ReactionGraphBinding на этом объекте.", MessageType.Info);
        }
    }
}
