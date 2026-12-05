using System.Collections.Generic;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    public sealed class MetaProgressionTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null)
                {
                    Object.DestroyImmediate(_created[i]);
                }
            }
            _created.Clear();

            foreach (var name in new[] { "[TalentManager]", "[StyleManager]", "[AchievementManager]" })
            {
                var go = GameObject.Find(name);
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }

            BattleStageContext.ClearOverrides();
        }

        [Test]
        public void TalentManager_GetActiveModifiers_ReturnsZeroWithoutCreatingInstance()
        {
            Assert.That(TalentManager.HasInstance, Is.False);
            var modifiers = TalentManager.GetActiveModifiers();
            Assert.That(TalentManager.HasInstance, Is.False, "静态查询不得隐式创建 GameObject。");
            Assert.That(modifiers.AttackBonus, Is.EqualTo(0));
            Assert.That(modifiers.MaxHpBonus, Is.EqualTo(0));
            Assert.That(modifiers.MoveSpeedBonus, Is.EqualTo(0f));
            Assert.That(modifiers.ExpGainMultiplier, Is.EqualTo(1f));
            Assert.That(modifiers.CritChanceBonus, Is.EqualTo(0f));
            Assert.That(modifiers.LifestealRate, Is.EqualTo(0f));
            Assert.That(modifiers.CooldownReductionRate, Is.EqualTo(0f));
            Assert.That(modifiers.StartingLevelBonus, Is.EqualTo(0));
        }

        [Test]
        public void TalentManager_GetModifiers_AggregatesAllBranchesAndSupportsPerStatLookup()
        {
            var host = new GameObject("[TestTalentManager]");
            _created.Add(host);
            var talent = host.AddComponent<TalentManager>();
            talent.ResetForTests(initialPoints: 50);

            Assert.That(talent.TryUpgradeTalent("sword_edge"), Is.True);       // Atk +3
            Assert.That(talent.TryUpgradeTalent("sword_momentum"), Is.True);   // Atk +5, Crit +1%
            Assert.That(talent.TryUpgradeTalent("sword_blood"), Is.True);      // Atk +4, Lifesteal +2%
            Assert.That(talent.TryUpgradeTalent("shield_body"), Is.True);      // HP +15
            Assert.That(talent.TryUpgradeTalent("speed_footwork"), Is.True);   // Spd +0.3
            Assert.That(talent.TryUpgradeTalent("speed_gust"), Is.True);       // Spd +0.5, CDR +3%
            Assert.That(talent.TryUpgradeTalent("wisdom_learn"), Is.True);     // Exp +10%
            Assert.That(talent.TryUpgradeTalent("wisdom_insight"), Is.True);   // Exp +15%
            Assert.That(talent.TryUpgradeTalent("wisdom_prep"), Is.True);      // StartLv +1

            var mods = talent.GetModifiers();
            Assert.That(mods.AttackBonus, Is.EqualTo(12));
            Assert.That(mods.MaxHpBonus, Is.EqualTo(15));
            Assert.That(mods.MoveSpeedBonus, Is.EqualTo(0.8f).Within(0.001f));
            Assert.That(mods.ExpGainMultiplier, Is.EqualTo(1.25f).Within(0.001f));
            Assert.That(mods.CritChanceBonus, Is.EqualTo(0.01f).Within(0.0001f));
            Assert.That(mods.LifestealRate, Is.EqualTo(0.02f).Within(0.0001f));
            Assert.That(mods.CooldownReductionRate, Is.EqualTo(0.03f).Within(0.0001f));
            Assert.That(mods.CooldownMultiplier, Is.EqualTo(0.97f).Within(0.0001f));
            Assert.That(mods.StartingLevelBonus, Is.EqualTo(1));

            // 验证按属性枚举读取（加法与乘法）
            Assert.That(talent.GetModifier(TalentStatType.Attack).ApplyToInt(10), Is.EqualTo(22));
            Assert.That(talent.GetModifier(TalentStatType.MaxHp).ApplyToInt(100), Is.EqualTo(115));
            Assert.That(talent.GetModifier(TalentStatType.ExpGain).Apply(100f), Is.EqualTo(125f).Within(0.01f));
            Assert.That(talent.GetModifier(TalentStatType.CooldownReduction).Flat, Is.EqualTo(0.03f).Within(0.0001f));
        }

        [Test]
        public void AchievementManager_ClaimReward_GrantsExactRewardTalentPoints()
        {
            var talentHost = new GameObject("[TestTalentForClaim]");
            _created.Add(talentHost);
            var talent = talentHost.AddComponent<TalentManager>();
            talent.ResetForTests(initialPoints: 5);

            var achHost = new GameObject("[TestAchievementForClaim]");
            _created.Add(achHost);
            var achMgr = achHost.AddComponent<AchievementManager>();
            achMgr.Initialize();
            achMgr.ResetAll();

            // kill_5000 奖励 15 天赋点；修复前错误传给 AddTalentPoints(level) 导致只发 15/5=3 点
            achMgr.AddProgress("kill_5000", 5000);
            Assert.That(achMgr.ClaimReward("kill_5000"), Is.True);
            Assert.That(talent.AvailablePoints, Is.EqualTo(20), "15点成就奖励必须全额到账（5 + 15 = 20）。");

            // 不可重复领取
            Assert.That(achMgr.ClaimReward("kill_5000"), Is.False);
            Assert.That(talent.AvailablePoints, Is.EqualTo(20));
        }

        [Test]
        public void AchievementManager_ReportBattleResult_TracksComboAndStyleWithoutInventoryAndReturnsUnlocked()
        {
            var achHost = new GameObject("[TestAchievementReport]");
            _created.Add(achHost);
            var achMgr = achHost.AddComponent<AchievementManager>();
            achMgr.Initialize();
            achMgr.ResetAll();

            var unlocked = achMgr.ReportBattleResult(new CombatResultData
            {
                killCount = 120,
                maxCombo = 105,
                styleSwitchCount = 3,
                playerLevel = 10,
                bossKills = 1
            });

            var unlockedIds = unlocked.ConvertAll(a => a.id);
            Assert.That(unlockedIds, Does.Contain("kill_100"));
            Assert.That(unlockedIds, Does.Contain("combo_50"));
            Assert.That(unlockedIds, Does.Contain("combo_100"));
            Assert.That(unlockedIds, Does.Contain("style_3"));
            Assert.That(unlockedIds, Does.Contain("level_10"));
            Assert.That(unlockedIds, Does.Contain("boss_1"));
        }

        [Test]
        public void BattleComboTracker_TracksStreakAndResetsAfterTimeout()
        {
            var tracker = new BattleComboTracker(timeoutSeconds: 3f);
            tracker.RecordHit(1.0f);
            tracker.RecordHit(2.5f);
            tracker.RecordHit(4.0f);
            Assert.That(tracker.CurrentCombo, Is.EqualTo(3));
            Assert.That(tracker.MaxCombo, Is.EqualTo(3));

            // 超过 3 秒超时后重新起算，但保留最大连击
            tracker.RecordHit(8.0f);
            Assert.That(tracker.CurrentCombo, Is.EqualTo(1));
            Assert.That(tracker.MaxCombo, Is.EqualTo(3));

            tracker.RecordHit(9.0f);
            tracker.RecordHit(10.0f);
            tracker.RecordHit(11.0f);
            Assert.That(tracker.CurrentCombo, Is.EqualTo(4));
            Assert.That(tracker.MaxCombo, Is.EqualTo(4));
        }

        [Test]
        public void StyleManager_UnlocksPersistsAndSyncsFromOnline()
        {
            var host = new GameObject("[TestStyleManager]");
            _created.Add(host);
            var styles = host.AddComponent<StyleManager>();
            styles.ResetForTests(new[] { 1 }, CombatStyleID.Blade);

            Assert.That(styles.CurrentStyleData, Is.Not.Null);
            Assert.That(styles.IsStyleUnlocked(CombatStyleID.Blade), Is.True);
            Assert.That(styles.IsStyleUnlocked(CombatStyleID.Poison), Is.False);

            StyleUnlockStore.SetOfflineGold(StyleUnlockStore.UnlockGoldCost);
            Assert.That(styles.UnlockStyle(CombatStyleID.Poison), Is.True);
            Assert.That(styles.IsStyleUnlocked(CombatStyleID.Poison), Is.True);
            Assert.That(styles.UnlockStyle(CombatStyleID.Poison), Is.False);

            styles.ApplySyncedStyles(new[] { 1, 5 }, lastStyleId: 5);
            Assert.That(styles.UnlockedStyleIds, Is.EqualTo(new[] { 1, 5 }));
            Assert.That(styles.CurrentStyleID, Is.EqualTo(CombatStyleID.Sword));
        }
    }
}
