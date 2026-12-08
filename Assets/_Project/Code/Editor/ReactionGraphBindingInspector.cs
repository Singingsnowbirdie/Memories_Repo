using Memories.Gameplay.Reactions;
using UnityEditor;

namespace Memories.Editor
{
    [CustomEditor(typeof(ReactionGraphBinding)), CanEditMultipleObjects]
    public sealed class ReactionGraphBindingInspector : UnityEditor.Editor
    {
        private void OnEnable() => SynchronizeObjectNames();

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script");
            serializedObject.ApplyModifiedProperties();
            SynchronizeObjectNames();
        }

        private void SynchronizeObjectNames()
        {
            bool changed = false;
            foreach (UnityEngine.Object bindingTarget in targets)
            {
                using (SerializedObject binding = new SerializedObject(bindingTarget))
                {
                    ReactionGraph graph = binding.FindProperty("graph").objectReferenceValue as ReactionGraph;
                    if (graph == null) continue;
                    using (SerializedObject graphSettings = new SerializedObject(graph))
                    {
                        SerializedProperty names = graphSettings.FindProperty("objectKeys");
                        AddMissingNames(binding.FindProperty("objectBindings"), names);
                        AddMissingNames(binding.FindProperty("customReactions"), names);
                        changed |= graphSettings.ApplyModifiedProperties();
                    }
                }
            }
            if (changed) XNodeEditor.NodeEditorWindow.RepaintAll();
        }

        private static void AddMissingNames(SerializedProperty bindings, SerializedProperty names)
        {
            for (int i = 0; i < bindings.arraySize; i++)
            {
                string key = bindings.GetArrayElementAtIndex(i).FindPropertyRelative("key").stringValue;
                if (string.IsNullOrWhiteSpace(key)) continue;
                bool exists = false;
                for (int j = 0; j < names.arraySize; j++)
                    exists |= names.GetArrayElementAtIndex(j).stringValue == key;
                if (exists) continue;
                int index = names.arraySize;
                names.InsertArrayElementAtIndex(index);
                names.GetArrayElementAtIndex(index).stringValue = key;
            }
        }
    }
}
