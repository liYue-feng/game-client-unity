using System.Collections.Generic;
using Game.Gameplay;
using Game.Network;
using Game.Online;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    public sealed class StyleSystemTests
    {
        readonly List<GameObject> _owned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            TalentModifierAccess.Source = null;
            for (int i = _owned.Count - 1; i >= 0; i--)
            {
                if (_owned[i] != null)
                {
                    Object.DestroyImmediate(_owned[i]);
                }
            }

            _owned.Clear();
            DestroyNamed("[StyleManager]");
            DestroyNamed("[TalentManager]");
            DestroyNamed("PoisonCloud");
            DestroyNamed("StyleUnlockBoard");
        }

        [Test]
        public void TalentModifierAccess_CanForceZeroThenReadTalentManager()
        {
            var stats = Track(new GameObject("stats")).AddComponent<CharacterStats>();
            var talent = TalentManager.Instance;
            talent.AllTalents.Clear();
            talent.AllTalents.Add(new TalentNode
            {
                id = "adapter_atk",
                currentLevel = 1,
                attackPerLevel = 3
            });

            TalentModifierAccess.Source = ZeroTalentModifierSource.Instance;
            stats.ApplyInventoryBonuses();
            var bare = PrimaryAttributeConverter.Convert(stats.primary, stats.level);
            Assert.That(stats.attack, Is.EqualTo(bare.GetAtk(stats.combatStyle)));

            TalentModifierAccess.Source = null;
            stats.ApplyInventoryBonuses();
            Assert.That(stats.attack, Is.EqualTo(bare.GetAtk(stats.combatStyle) + 3));
            Assert.That(TalentModifierAccess.GetActiveModifier(TalentStatType.Attack).Flat, Is.EqualTo(3f));
        }

        [Test]
        public void SavedTalentPrefs_DoNotChangeBattleBaselineInsideIsolation()
        {
            PlayerPrefs.SetInt("talent_shield_body", 1);
            PlayerPrefs.Save();
            var talent = TalentManager.Instance;
            talent.ReloadSavedTalents();
            Assert.That(talent.GetModifiers().MaxHpBonus, Is.EqualTo(15));

            PlayerPrefsScope.Push();
            try
            {
                talent.ReloadSavedTalents();
                Assert.That(talent.GetModifiers().MaxHpBonus, Is.EqualTo(0));
                var stats = Track(new GameObject("baseline")).AddComponent<CharacterStats>();
                stats.ApplyInventoryBonuses();
                var expected = PrimaryAttributeConverter.Convert(stats.primary, stats.level);
                Assert.That(stats.maxHp, Is.EqualTo(expected.maxHp));
                Assert.That(stats.attack, Is.EqualTo(expected.GetAtk(stats.combatStyle)));
            }
            finally
            {
                PlayerPrefsScope.Pop();
            }

            talent.ReloadSavedTalents();
            Assert.That(talent.GetModifiers().MaxHpBonus, Is.EqualTo(15));
        }

        [Test]
        public void SwitchStyle_InitializesDataAndRejectsLockedOrCoolingStyles()
        {
            PlayerPrefs.DeleteKey(StyleUnlockStore.UnlockedKey);
            PlayerPrefs.DeleteKey(StyleUnlockStore.LastStyleKey);
            if (StyleManager.ExistingInstance != null)
            {
                Object.DestroyImmediate(StyleManager.ExistingInstance.gameObject);
            }

            var styles = StyleManager.Instance;
            styles.AddSpecialResource(1);
            Assert.That(styles.CurrentStyleData, Is.Not.Null);
            Assert.That(styles.CurrentStyleData.styleName, Is.EqualTo("刃"));
            Assert.That(styles.SwitchStyle(CombatStyleID.Poison), Is.False);

            StyleUnlockStore.SetOfflineGold(StyleUnlockStore.UnlockGoldCost * 2);
            Assert.That(StyleUnlockStore.TryUnlock(CombatStyleID.Poison, out _), Is.True);
            Assert.That(StyleUnlockStore.TryUnlock(CombatStyleID.Seal, out _), Is.True);
            Assert.That(styles.SwitchStyle(CombatStyleID.Poison), Is.True);
            Assert.That(styles.CurrentStyleData.specialResourceName, Is.EqualTo("毒液"));
            Assert.That(styles.SwitchStyle(CombatStyleID.Seal), Is.False, "0.3 秒冷却内不能再切。");
            Assert.That(styles.CurrentStyleID, Is.EqualTo(CombatStyleID.Poison));
        }

        [Test]
        public void PoisonHitAndSpecial_CreateDotAndCloud()
        {
            StyleUnlockStore.SetOfflineGold(StyleUnlockStore.UnlockGoldCost);
            Assert.That(StyleUnlockStore.TryUnlock(CombatStyleID.Poison, out _), Is.True);
            var styles = StyleManager.Instance;
            Assert.That(styles.SwitchStyle(CombatStyleID.Poison), Is.True);

            var enemyObject = Track(new GameObject("poison-target"));
            enemyObject.tag = "Enemy";
            var enemy = enemyObject.AddComponent<Grunt>();
            styles.NotifyAttackHit(enemy);
            Assert.That(enemyObject.GetComponent<PoisonDot>(), Is.Not.Null);
            Assert.That(styles.SpecialResource, Is.EqualTo(5));

            styles.AddSpecialResource(9999);
            var player = Track(new GameObject("poison-player"));
            Assert.That(styles.TryUseSpecial(player), Is.True);
            Assert.That(GameObject.Find("PoisonCloud"), Is.Not.Null);
            Assert.That(styles.SpecialResource, Is.EqualTo(0));
        }

        [Test]
        public void BloodHurtAndLowHp_GrantResourceAndScaleDamage()
        {
            StyleUnlockStore.SetOfflineGold(StyleUnlockStore.UnlockGoldCost);
            Assert.That(StyleUnlockStore.TryUnlock(CombatStyleID.Blood, out _), Is.True);
            var styles = StyleManager.Instance;
            Assert.That(styles.SwitchStyle(CombatStyleID.Blood), Is.True);

            var player = Track(new GameObject("blood-player"));
            player.tag = "Player";
            var stats = player.AddComponent<CharacterStats>();
            stats.maxHp = 100;
            stats.currentHp = 20;
            var hurt = player.AddComponent<Hurtbox>();
            hurt.stats = stats;

            Assert.That(BloodStyle.ApplyPlayerDamage(stats, 10), Is.EqualTo(15));
            hurt.ResolveHit(new CombatHit(5, 1f, 0f, false, null));
            Assert.That(styles.SpecialResource, Is.EqualTo(10));
            Assert.That(stats.currentHp, Is.EqualTo(15));

            var buff = player.AddComponent<BloodPriceBuff>();
            buff.damageMultiplier = 3f;
            Assert.That(BloodStyle.ApplyPlayerDamage(stats, 10), Is.EqualTo(45));
        }

        [Test]
        public void SettlementRequest_UsesRealStyleId()
        {
            var service = new BattleSettlementService(NetworkClient.Instance);
            var request = service.CreateRequest(
                BattleRunOutcome.Victory,
                new CombatResultData { styleId = 3, killCount = 2, playerLevel = 4 });
            Assert.That(request.StyleId, Is.EqualTo(3));

            var fallback = service.CreateRequest(BattleRunOutcome.Defeat, new CombatResultData());
            Assert.That(fallback.StyleId, Is.EqualTo(1));
        }

        GameObject Track(GameObject item)
        {
            _owned.Add(item);
            return item;
        }

        static void DestroyNamed(string name)
        {
            var item = GameObject.Find(name);
            if (item != null)
            {
                Object.DestroyImmediate(item);
            }
        }
    }
}
