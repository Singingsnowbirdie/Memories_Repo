using Memories.Gameplay.Memories;

namespace Memories.Gameplay.Reactions
{
    public sealed class CheckBackyardBonusReaction : CustomReaction
    {
        private AchievementManager achievements;
        private MemoryCollection memories;
        private CustomVariableStore variables;
        private CustomVariableBank bank;
        private UnityEngine.GameObject seatedBen;

        public void Initialize(AchievementManager achievements, MemoryCollection memories,
            CustomVariableStore variables, CustomVariableBank bank, UnityEngine.GameObject seatedBen)
        {
            this.achievements = achievements;
            this.memories = memories;
            this.variables = variables;
            this.bank = bank;
            this.seatedBen = seatedBen;
        }

        public bool IsAvailable() =>
            memories.Contains("backyard_baseball_second_memory") && achievements.IsUnlocked("BACKYARD_100");

        public override void Execute()
        {
            bool reveal = IsAvailable() && !seatedBen.activeSelf;
            variables.Set(bank, "reveal_seated_ben", reveal);
        }
    }
}
