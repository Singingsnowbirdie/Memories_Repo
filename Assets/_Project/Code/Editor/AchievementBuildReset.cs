using System.IO;
using Memories.Gameplay;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Memories.Editor
{
    // Temporary development rule. Never reset achievements at game startup or on New Game.
    public sealed class AchievementBuildReset : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;
        public void OnPreprocessBuild(BuildReport report)
        {
            File.Delete(AchievementManager.DefaultPath + ".tmp");
            File.Delete(AchievementManager.DefaultPath);
        }
    }
}
