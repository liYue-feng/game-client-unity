using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// 本次进程要打的关卡。选关和“下一关”写入它，战斗场景只读它。
    /// 默认 1，测试收尾要 ResetSelection，避免静态值串到下一场。
    /// </summary>
    public static class LevelRunContext
    {
        public static int SelectedLevel { get; private set; } = 1;

        public static void Select(int level)
        {
            SelectedLevel = level < 1 ? 1 : level;
        }

        public static void ResetSelection()
        {
            SelectedLevel = 1;
        }
    }

    /// <summary>
    /// 离线通关和教学进度。在线进度不写这里，以服务器 highest_cleared_dungeon 为准。
    /// </summary>
    public static class LevelProgressStore
    {
        public const string OfflineKey = "jian.offline.highest_cleared";
        public const string TutorialKey = "jian.tutorial.step";

        public static int OfflineHighestCleared
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(OfflineKey, 0));
            private set
            {
                PlayerPrefs.SetInt(OfflineKey, Mathf.Max(0, value));
                PlayerPrefs.Save();
            }
        }

        public static int SavedTutorialStep
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(TutorialKey, 0), 0, (int)TutorialStep.Done);
            set
            {
                PlayerPrefs.SetInt(TutorialKey, Mathf.Clamp(value, 0, (int)TutorialStep.Done));
                PlayerPrefs.Save();
            }
        }

        public static void ResetTutorial()
        {
            SavedTutorialStep = 0;
        }

        public static void CommitOfflineVictory(int level)
        {
            OfflineHighestCleared = LevelProgressRules.AfterOutcome(OfflineHighestCleared, level, true);
        }
    }
}
