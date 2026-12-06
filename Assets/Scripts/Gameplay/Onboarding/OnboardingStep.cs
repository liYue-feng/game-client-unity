using System;
using Game.Gameplay;

namespace Game.Gameplay.Onboarding
{
    public enum OnboardingStepId
    {
        Move,              // 初阵移动
        Attack,            // 初阵出剑
        Dash,              // 初阵闪身
        Parry,             // 初阵弹反
        FirstUpgrade,      // 首次升级三选一
        FirstStyleSwitch,  // 首次换流派与专属资源
        FirstElite,        // 首次遭遇精英
        FirstBoss,         // 首次遭遇墨兽
        LowHealth,         // 首次低血量提醒
        MainMenu,          // 主菜单启程
        FirstTalentPoint,  // 胜利后前往天赋树
        TalentTree,        // 首次点亮天赋

        StyleUnlocked = 13, // 新流派解封，保留初稿编号
        Achievement,        // 首次达成成就
        ChapterCleared,     // 首章通关与第二章
        EndlessUnlocked     // 无尽入口开放
    }

    [Flags]
    internal enum OnboardingContext
    {
        None = 0,          // 无展示上下文
        Battle = 1 << 0,   // 战斗
        MainMenu = 1 << 1, // 主菜单
        TalentTree = 1 << 2,// 天赋树
        Styles = 1 << 3,   // 流派卷轴
        StageSelect = 1 << 4 // 章节选关
    }

    public sealed class OnboardingStep
    {
        public OnboardingStepId Id { get; }  // 稳定步骤编号
        public string Trigger { get; }      // 触发口径
        public string Completion { get; }   // 完成口径
        public string KeyboardText { get; } // 键盘对白
        public string TouchText { get; }     // 触屏对白
        public string TargetControl { get; } // 展示层的控件查找键
        public bool PausesGame { get; }      // 对应面板已暂停战斗
        public string OnceKey { get; }      // 完成后的存档键
        public int Priority { get; }         // 值越大越先显示

        internal OnboardingContext Contexts { get; } // 允许显示的页面
        internal float RequiredVisibleSeconds { get; } // 零表示由动作完成

        // ----------------------------------------------------
        // @doc
        //      保存一条引导的文案、控件与展示条件。
        // @end
        // ----------------------------------------------------
        internal OnboardingStep(
            OnboardingStepId id, string trigger, string completion,
            string keyboardText, string touchText, string targetControl, bool pausesGame,
            string onceKey, int priority, OnboardingContext contexts, float requiredVisibleSeconds = 0f)
        {
            Id = id;
            Trigger = trigger;
            Completion = completion;
            KeyboardText = keyboardText;
            TouchText = touchText;
            TargetControl = targetControl;
            PausesGame = pausesGame;
            OnceKey = onceKey;
            Priority = priority;
            Contexts = contexts;
            RequiredVisibleSeconds = requiredVisibleSeconds;
        }

        // ----------------------------------------------------
        // @doc
        //      按当前输入方式取师父对白。
        // @end
        // ----------------------------------------------------
        public string TextFor(InputScheme scheme) => scheme == InputScheme.Touch ? TouchText : KeyboardText;
    }
}
