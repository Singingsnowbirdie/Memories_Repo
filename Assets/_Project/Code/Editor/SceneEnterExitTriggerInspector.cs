using Memories.Gameplay.Reactions;
using Memories.Gameplay.Triggers;
using UnityEditor;
using UnityEngine;

namespace Memories.Editor
{
    [CustomEditor(typeof(SceneEnterExitTrigger))]
    public sealed class SceneEnterExitTriggerInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField("При входе", EditorStyles.boldLabel);
            DrawOptions("enterOnce", "enableOnEnter", "disableOnEnter");
            EditorGUILayout.LabelField("При выходе", EditorStyles.boldLabel);
            DrawOptions("exitOnce", "enableOnExit", "disableOnExit");
            if (serializedObject.ApplyModifiedProperties() && ((SceneEnterExitTrigger)target).RequiresPersistence)
            {
                EnsureTracker(((SceneEnterExitTrigger)target).gameObject);
                foreach (string key in new[] { "enableOnEnter", "disableOnEnter", "enableOnExit", "disableOnExit" })
                {
                    SerializedProperty list = serializedObject.FindProperty(key);
                    for (int i = 0; i < list.arraySize; i++)
                        EnsureTracker(list.GetArrayElementAtIndex(i).objectReferenceValue as GameObject);
                }
            }
        }

        private void DrawOptions(string onceProperty, string enableProperty, string disableProperty)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(onceProperty), new GUIContent("Одноразовый"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(enableProperty), new GUIContent("Включить"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty(disableProperty), new GUIContent("Выключить"), true);
            EditorGUILayout.Space();
        }

        private static void EnsureTracker(GameObject obj)
        {
            if (obj == null || EditorUtility.IsPersistent(obj)) return;
            if (!obj.TryGetComponent(out ObjectStateTracker tracker))
                tracker = Undo.AddComponent<ObjectStateTracker>(obj);
            if (!string.IsNullOrWhiteSpace(tracker.PersistentId)) return;
            using SerializedObject identity = new SerializedObject(tracker);
            identity.FindProperty("persistentId").stringValue = "trigger." + System.Guid.NewGuid().ToString("N");
            identity.ApplyModifiedProperties();
        }
    }
}
