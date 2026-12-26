using System;
using Memories.Gameplay.Reactions;
using UnityEngine;

namespace Memories.Gameplay
{
    [CreateAssetMenu(menuName = "Memories/Achievement", fileName = "Achievement")]
    public sealed class AchievementConfig : ScriptableObject
    {
        [Serializable]
        public sealed class Condition
        {
            public string variableId;
            public bool requiredValue = true;
            public int requiredInt;
        }

        [InspectorName("ID достижения")] public string achievementId;
        [InspectorName("Название")] public string title;
        [InspectorName("Банк переменных")] public CustomVariableBank bank;
        public Condition[] conditions = Array.Empty<Condition>();
    }
}
