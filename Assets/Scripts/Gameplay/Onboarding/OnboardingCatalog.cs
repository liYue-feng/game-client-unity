using System;
using System.Collections.Generic;

namespace Game.Gameplay.Onboarding
{
    public static class OnboardingCatalog
    {
        public const string SkipKey = "onboarding.skipped"; // 全局跳过标记

        // 宿主报告的前台页面名称。
        public const string MainMenuScreen = "MainMenu";
        public const string StageSelectScreen = "StageSelect";
        public const string TalentTreeScreen = "TalentTree";
        public const string StylesScreen = "Styles";
        public const string AchievementsScreen = "Achievements";
        public const string EndlessScreen = "Endless";
        public const string OtherScreen = "Other";

        // 按 TutorialSequence 的整数进度排列。
        internal static readonly IReadOnlyList<OnboardingStepId> TutorialSteps = Array.AsReadOnly(new[]
        {
            OnboardingStepId.Move,
            OnboardingStepId.Attack,
            OnboardingStepId.Dash,
            OnboardingStepId.Parry
        });

        // 步骤、完成条件、对白、目标、暂停语义、存档键、优先级及可见页面。
        public static IReadOnlyList<OnboardingStep> All { get; } = Array.AsReadOnly(new[]
        {
            new OnboardingStep(OnboardingStepId.MainMenu,
                "首次打开主菜单且开始按钮可用", "点击开始战斗打开选关，或从选关确认出战",
                "且从开始战斗处启程。", "点开始战斗，且随我来。",
                "StartBattle", false, "menu.first", 100, OnboardingContext.MainMenu),
            new OnboardingStep(OnboardingStepId.Move,
                "第一关开战，旧档及新档均未完成移动", "水平移动输入幅度大于零点一，累计零点六秒",
                "按左右方向键，且向前行。", "拖动左侧墨点，且向前行。",
                "MoveControl", false, "tutorial.move", 50, OnboardingContext.Battle),
            new OnboardingStep(OnboardingStepId.Attack,
                "第一关中移动结束或从该步恢复", "收到轻攻击输入",
                "按出剑键，斩落小墨团。", "轻点右半屏，斩落小墨团。",
                "AttackControl", false, "tutorial.attack", 50, OnboardingContext.Battle),
            new OnboardingStep(OnboardingStepId.Dash,
                "第一关中出剑结束或从该步恢复", "收到冲刺输入",
                "按闪身键，避其锋芒。", "右半屏横划，避其锋芒。",
                "DashControl", false, "tutorial.dash", 50, OnboardingContext.Battle),
            new OnboardingStep(OnboardingStepId.Parry,
                "第一关中闪身结束或从该步恢复", "收到弹反输入",
                "按弹反键，借力回锋。", "右半屏长按，借力回锋。",
                "ParryControl", false, "tutorial.parry", 50, OnboardingContext.Battle),
            new OnboardingStep(OnboardingStepId.FirstUpgrade,
                "第一份有效三选一已打开，可见且可选", "成功应用其中一项",
                "三式择一，精进剑术。", "点选一式，精进剑术。",
                "UpgradeChoice", true, "battle.upgrade", 100, OnboardingContext.Battle),
            new OnboardingStep(OnboardingStepId.FirstStyleSwitch,
                "战斗中玩家首次成功切换到另一个已解锁流派", "纸条累计可见三秒",
                "流派已换，蓄足再按绝招键。", "流派已换，蓄足再点绝招。",
                "StyleSwitch", false, "battle.style", 60, OnboardingContext.Battle, 3f),
            new OnboardingStep(OnboardingStepId.FirstElite,
                "首只精英生成并进入活跃列表", "精英提示累计可见三秒",
                "强敌蓄势，按闪身键避锋。", "强敌蓄势，横划避其锋芒。",
                "EliteHealth", false, "battle.elite", 70, OnboardingContext.Battle, 3f),
            new OnboardingStep(OnboardingStepId.FirstBoss,
                "首只墨兽生成，血条已绑定", "墨兽提示累计可见三秒",
                "墨兽半血招更急，见红按闪身键。", "墨兽半血招更急，见红横划。",
                "BossHealth", false, "battle.boss", 80, OnboardingContext.Battle, 3f),
            new OnboardingStep(OnboardingStepId.LowHealth,
                "活着且生命值跌至上限四分之一以下", "提醒累计可见三秒",
                "血气将尽，按闪身或弹反键。", "血气将尽，横划闪身或长按弹反。",
                "PlayerHealth", false, "battle.lowhp", 90, OnboardingContext.Battle, 3f),
            new OnboardingStep(OnboardingStepId.FirstTalentPoint,
                "已有确认的战斗胜利，且当前有可用天赋点，在主菜单显示", "天赋树打开并完成构建",
                "善用天赋点，且入天赋树。", "手有天赋点，点开天赋树。",
                "TalentButton", false, "meta.talentpoint", 90, OnboardingContext.MainMenu),
            new OnboardingStep(OnboardingStepId.TalentTree,
                "已满足到访条件，天赋树打开且有可升级节点", "实际点亮或提升一个节点",
                "择一门天赋，点亮修习。", "点一门天赋，再点修习。",
                "TalentNode", false, "meta.talenttree", 90, OnboardingContext.TalentTree),
            new OnboardingStep(OnboardingStepId.StyleUnlocked,
                "确认新增一个非初始流派，主菜单可引路，流派卷轴可直接展示", "流派页内提示累计可见三秒",
                "新流派已解封，且观其式。", "点看新解封的流派。",
                "StyleButton", false, "meta.style", 60, OnboardingContext.MainMenu | OnboardingContext.Styles, 3f),
            new OnboardingStep(OnboardingStepId.Achievement,
                "成就从未达成变为达成，在主菜单显示", "成就页构建并打开",
                "初成一功，且入成就册。", "初成一功，点开成就册。",
                "AchievementButton", false, "meta.achievement", 50, OnboardingContext.MainMenu),
            new OnboardingStep(OnboardingStepId.ChapterCleared,
                "第一章胜利已确认，第二章第一关实际可进", "第二章地图内提示累计可见三秒",
                "第二章已开，且赴新途。", "第二章已开，点看新图。",
                "ChapterUnlocks", false, "meta.chapter1", 80, OnboardingContext.MainMenu | OnboardingContext.StageSelect, 3f),
            new OnboardingStep(OnboardingStepId.EndlessUnlocked,
                "第一章已破且无尽入口实际开放，待无尽分支通知", "无尽入口页面打开",
                "无尽之境已开，且去一试。", "无尽之境已开，点此一试。",
                "EndlessEntry", false, "meta.endless", 70, OnboardingContext.MainMenu | OnboardingContext.StageSelect),
        });

        private static readonly Dictionary<OnboardingStepId, OnboardingStep> Steps = BuildIndex();

        public static OnboardingStep Get(OnboardingStepId id) => Steps.TryGetValue(id, out var step) ? step : null;

        // ----------------------------------------------------
        // @doc
        //      索引步骤，重复编号在初始化时立即暴露。
        // @end
        // ----------------------------------------------------
        private static Dictionary<OnboardingStepId, OnboardingStep> BuildIndex()
        {
            var steps = new Dictionary<OnboardingStepId, OnboardingStep>();
            foreach (var step in All)
            {
                steps.Add(step.Id, step);
            }

            return steps;
        }
    }
}
