using System.Collections.Generic;
namespace Game.Gameplay.Onboarding
{
    public static class OnboardingCatalog
    {
        public const string SkipKey = "onboarding.skipped";
        private static readonly Dictionary<OnboardingStepId, OnboardingStep> Steps = new Dictionary<OnboardingStepId, OnboardingStep>
        {
            {OnboardingStepId.Move, new OnboardingStep(OnboardingStepId.Move,"一关开战","行走","师父：按住方向键，且行且看","师父：按住左屏，且行且看","MoveControl",false,"tutorial.move",10)},
            {OnboardingStepId.Attack, new OnboardingStep(OnboardingStepId.Attack,"行走完成","出剑","师父：按 J 出剑","师父：轻点右屏出剑","AttackControl",false,"tutorial.attack",10)},
            {OnboardingStepId.Dash, new OnboardingStep(OnboardingStepId.Dash,"出剑完成","疾行","师父：按 L 闪身","师父：横划闪身","DashControl",false,"tutorial.dash",10)},
            {OnboardingStepId.Parry, new OnboardingStep(OnboardingStepId.Parry,"闪身完成","弹反","师父：按 K 格挡弹反","师父：长按格挡弹反","ParryControl",false,"tutorial.parry",10)},
            {OnboardingStepId.FirstUpgrade,new OnboardingStep(OnboardingStepId.FirstUpgrade,"首次升级选项出现","选定一项","师父：择一式精进本领","师父：点选一式精进本领","UpgradeChoice",true,"battle.upgrade",20)},
            {OnboardingStepId.FirstStyleSwitch,new OnboardingStep(OnboardingStepId.FirstStyleSwitch,"首次切换流派","切换完成","师父：换流转势，善用真气","师父：换流转势，善用真气","StyleSwitch",false,"battle.style",15)},
            {OnboardingStepId.FirstElite,new OnboardingStep(OnboardingStepId.FirstElite,"首次精英现身","击败精英","师父：精英来袭，寻隙破招","师父：精英来袭，寻隙破招","EliteHealth",false,"battle.elite",18)},
            {OnboardingStepId.FirstBoss,new OnboardingStep(OnboardingStepId.FirstBoss,"首次首领现身","避开重击","师父：首领蓄力时，及时闪避","师父：首领蓄力时，及时闪避","BossHealth",false,"battle.boss",22)},
            {OnboardingStepId.LowHealth,new OnboardingStep(OnboardingStepId.LowHealth,"生命值首次过低","脱离险境","师父：血气将尽，闪避或弹反","师父：血气将尽，闪避或弹反","PlayerHealth",false,"battle.lowhp",25)},
            {OnboardingStepId.MainMenu,new OnboardingStep(OnboardingStepId.MainMenu,"首次进入主菜单","开始战斗","师父：由此启程，点击开始战斗","师父：由此启程，轻点开始战斗","StartBattle",false,"menu.first",5)},
            {OnboardingStepId.FirstTalentPoint,new OnboardingStep(OnboardingStepId.FirstTalentPoint,"首次获得天赋点","打开天赋树","师父：得一点天赋，前往天赋树","师父：得一点天赋，前往天赋树","TalentButton",false,"meta.talentpoint",8)},
            {OnboardingStepId.TalentTree,new OnboardingStep(OnboardingStepId.TalentTree,"首次打开天赋树","点亮一项","师父：择一枝天赋，点亮修习","师父：择一枝天赋，点亮修习","TalentNode",false,"meta.talenttree",8)},
            {OnboardingStepId.SpendTalent,new OnboardingStep(OnboardingStepId.SpendTalent,"天赋点可用","点亮天赋","师父：点亮一门天赋","师父：点亮一门天赋","TalentNode",false,"meta.spendtalent",8)},
            {OnboardingStepId.StyleUnlocked,new OnboardingStep(OnboardingStepId.StyleUnlocked,"首次解锁流派","打开流派界面","师父：新流派已得，前往流派一观","师父：新流派已得，前往流派一观","StyleButton",false,"meta.style",8)},
            {OnboardingStepId.Achievement,new OnboardingStep(OnboardingStepId.Achievement,"首次达成成就","查看成就","师父：功成一事，前往成就查看","师父：功成一事，前往成就查看","AchievementButton",false,"meta.achievement",6)},
            {OnboardingStepId.ChapterCleared,new OnboardingStep(OnboardingStepId.ChapterCleared,"首章通关","查看新内容","师父：二章与无尽之境已开启","师父：二章与无尽之境已开启","ChapterUnlocks",false,"meta.chapter1",12)}
        };
        public static OnboardingStep Get(OnboardingStepId id) => Steps.TryGetValue(id, out var step) ? step : null;
    }
}
