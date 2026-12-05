using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    public sealed class GrowthLoopFixTests
    {
        private readonly List<Object> _owned = new List<Object>();
        private readonly List<UpgradeManager> _managers = new List<UpgradeManager>();

        [TearDown]
        public void TearDown()
        {
            foreach (var manager in _managers)
            {
                if (manager == null || manager.defaultItems == null)
                {
                    continue;
                }

                for (int i = 0; i < manager.defaultItems.Count; i++)
                {
                    if (manager.defaultItems[i] != null)
                    {
                        Object.DestroyImmediate(manager.defaultItems[i]);
                    }
                }
            }

            _managers.Clear();

            var summons = Object.FindObjectsOfType<SummonAI>();
            for (int i = 0; i < summons.Length; i++)
            {
                if (summons[i] != null)
                {
                    Object.DestroyImmediate(summons[i].gameObject);
                }
            }

            for (int i = _owned.Count - 1; i >= 0; i--)
            {
                if (_owned[i] != null)
                {
                    Object.DestroyImmediate(_owned[i]);
                }
            }

            _owned.Clear();

            foreach (var name in new[] { "[Inventory]", "[TalentManager]", "[SummonManager]", "[ElementalEffectManager]" })
            {
                var singleton = GameObject.Find(name);
                if (singleton != null)
                {
                    Object.DestroyImmediate(singleton);
                }
            }
        }

        [Test]
        public void PrepareNewBattle_ClearsPassivesAndWeaponsSoTheNextRunCanFillSlots()
        {
            var inventory = Inventory.Instance;
            for (int i = 0; i < Inventory.MaxSlots; i++)
            {
                Assert.That(inventory.AddOrUpgrade("old_" + i, "旧道具" + i, "", "utility"), Is.True);
            }

            Assert.That(inventory.AddOrUpgrade("overflow", "溢出", "", "utility"), Is.False);
            inventory.AddWeapon("ink_bolt", "墨弹", 5);
            Assert.That(inventory.GetWeaponLevel("ink_bolt"), Is.EqualTo(1));

            var manager = CreateManager(null);
            manager.PrepareNewBattle();

            Assert.That(Inventory.Instance.Count, Is.EqualTo(0));
            Assert.That(Inventory.Instance.Weapons.Count, Is.EqualTo(0));
            Assert.That(Inventory.Instance.AddOrUpgrade("fresh", "新道具", "", "utility"), Is.True);
        }

        [Test]
        public void ApplyUpgrade_AddsPrimaryBonusOnceThroughInventory()
        {
            var stats = CreateStats();
            int baseStrength = stats.primary.strength;
            var manager = CreateManager(stats);
            var item = MakeItem("str_once", "力量", strength: 2);

            manager.ApplyUpgrade(item);
            manager.ApplyUpgrade(item);

            Assert.That(stats.primary.strength, Is.EqualTo(baseStrength));
            Assert.That(Inventory.Instance.TotalPrimaryBonus.strength, Is.EqualTo(4));
            var expected = PrimaryAttributeConverter.Convert(
                stats.primary + Inventory.Instance.TotalPrimaryBonus,
                stats.level);
            Assert.That(stats.attack, Is.EqualTo(expected.GetAtk(stats.combatStyle)));
        }

        [Test]
        public void CreateUpgradeOptions_SkipsMaxedEntriesAndUsesTheAssignedDatabase()
        {
            var stats = CreateStats();
            var manager = CreateManager(stats);
            var only = MakeItem("only_item", "只此一件", maxLevel: 1);
            manager.SetItemDatabase(new List<ItemData> { only });

            var options = manager.CreateUpgradeOptions(3);
            Assert.That(options, Has.Count.EqualTo(1));
            Assert.That(options[0].itemId, Is.EqualTo("only_item"));

            manager.ApplyUpgrade(only);
            manager.ApplyUpgrade(only);
            Assert.That(PassiveLevel("only_item"), Is.EqualTo(1));
            Assert.That(stats.extraCritValue, Is.EqualTo(0));
            Assert.That(manager.CreateUpgradeOptions(3), Is.Empty);

            var weapon = MakeItem("wpn_ink_bolt", "墨弹", weapon: true, weaponId: "ink_bolt", maxLevel: 1);
            manager.SetItemDatabase(new List<ItemData> { weapon });
            manager.ApplyUpgrade(weapon);
            manager.ApplyUpgrade(weapon);
            Assert.That(Inventory.Instance.GetWeaponLevel("ink_bolt"), Is.EqualTo(1));
            Assert.That(manager.CreateUpgradeOptions(3), Is.Empty);
        }

        [Test]
        public void DefaultEpicItems_CannotBeSelectedAgainAfterOneLevel()
        {
            var stats = CreateStats();
            var manager = CreateManager(stats);
            var book = FindDefault(manager, "rare_heavenly_book");
            var treasure = FindDefault(manager, "rare_ink_treasure");
            Assert.That(book.rarity, Is.EqualTo(ItemData.Rarity.Epic));
            Assert.That(treasure.rarity, Is.EqualTo(ItemData.Rarity.Epic));

            manager.SetItemDatabase(new List<ItemData> { book });
            manager.ApplyUpgrade(book);
            manager.ApplyUpgrade(book);

            Assert.That(PassiveLevel("rare_heavenly_book"), Is.EqualTo(1));
            Assert.That(stats.extraCritValue, Is.EqualTo(5));
            Assert.That(manager.CreateUpgradeOptions(3), Is.Empty);
        }

        [Test]
        public void LevelUpUI_QueuesChoicesUntilTheOpenPanelIsResolved()
        {
            var stats = CreateStats();
            var ui = CreateUi(out var manager, stats);
            var first = MakeItem("opt_a", "甲", strength: 1);
            var second = MakeItem("opt_b", "乙", strength: 3);

            ui.Show(new List<ItemData> { first });
            ui.Show(new List<ItemData> { second });
            Assert.That(ui.IsOpen, Is.True);

            Assert.That(ui.TrySelectFirstOption(), Is.True);
            Assert.That(ui.IsOpen, Is.True, "第一份选完后应该接着弹出排队的第二份。");
            Assert.That(Inventory.Instance.TotalPrimaryBonus.strength, Is.EqualTo(1));
            Assert.That(PassiveLevel("opt_b"), Is.EqualTo(0));

            Assert.That(ui.TrySelectFirstOption(), Is.True);
            Assert.That(ui.IsOpen, Is.False);
            Assert.That(Inventory.Instance.TotalPrimaryBonus.strength, Is.EqualTo(4));
            Assert.That(manager.levelUpUI, Is.SameAs(ui));
        }

        [Test]
        public void LevelUpUI_DisableDropsQueuedChoices()
        {
            var stats = CreateStats();
            var ui = CreateUi(out _, stats);
            ui.Show(new List<ItemData> { MakeItem("opt_a", "甲", strength: 1) });
            ui.Show(new List<ItemData> { MakeItem("opt_b", "乙", strength: 3) });

            typeof(LevelUpUI).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(ui, null);
            Assert.That(ui.IsOpen, Is.False);
            ui.enabled = true;
            Assert.That(ui.IsOpen, Is.False);
            Assert.That(Inventory.Instance.Count, Is.EqualTo(0));
        }

        [Test]
        public void InventoryBonuses_DriveCritCooldownPickupAndLifesteal()
        {
            var stats = CreateStats();
            var bolts = stats.gameObject.AddComponent<InkBoltSpawner>();
            bolts.attackSpeed = 1.2f;
            bolts.RefreshAttackInterval();
            var manager = CreateManager(stats);
            Assert.That(bolts.AttackInterval, Is.EqualTo(1.2f).Within(0.001f));

            var item = MakeItem(
                "mixed_bonus",
                "混合",
                crit: 10f,
                critDamage: 30f,
                cooldown: 20f,
                pickup: 20f,
                lifesteal: 10f);
            manager.ApplyUpgrade(item);

            Assert.That(stats.extraCritValue, Is.EqualTo(10));
            Assert.That(stats.critDamageBonus, Is.EqualTo(0.3f).Within(0.001f));
            Assert.That(stats.dashCooldown, Is.EqualTo(0.4f).Within(0.001f));
            Assert.That(bolts.AttackInterval, Is.EqualTo(0.96f).Within(0.001f));

            var crystal = Track(new GameObject("crystal")).AddComponent<ExpCrystal>();
            crystal.RefreshAttractRange();
            Assert.That(crystal.attractRange, Is.EqualTo(3.6f).Within(0.001f));
            Assert.That(crystal.lifetime, Is.EqualTo(15f).Within(0.001f));

            stats.currentHp = 50;
            stats.ApplyLifesteal(100);
            Assert.That(stats.currentHp, Is.EqualTo(60));

            manager.ApplyUpgrade(item);
            Assert.That(stats.dashCooldown, Is.EqualTo(0.3f).Within(0.001f),
                "第二级 40% 冷却应该相对最初的 0.5 秒计算，而不是把已经缩短的冷却再乘一次。");
            Assert.That(bolts.AttackInterval, Is.EqualTo(0.72f).Within(0.001f));
        }

        [Test]
        public void AddExp_KeepsFlatInventoryBonusesAfterLevelUp()
        {
            var stats = CreateStats();
            var manager = CreateManager(stats);
            var book = FindDefault(manager, "rare_heavenly_book");
            manager.ApplyUpgrade(book);
            stats.currentHp = stats.maxHp;

            LogAssert.Expect(LogType.Error, "[AudioManager] Service is not installed by GameApplication.");
            stats.AddExp(stats.ExpToNextLevel);

            Assert.That(stats.level, Is.EqualTo(2));
            var expected = PrimaryAttributeConverter.Convert(stats.primary, stats.level);
            int flatAttack = Mathf.RoundToInt(Inventory.Instance.TotalAttackBonus);
            int flatHp = Mathf.RoundToInt(Inventory.Instance.TotalMaxHpBonus);
            Assert.That(flatAttack, Is.EqualTo(5));
            Assert.That(stats.attack, Is.EqualTo(expected.GetAtk(stats.combatStyle) + flatAttack));
            Assert.That(stats.maxHp, Is.EqualTo(expected.maxHp + flatHp));
            Assert.That(stats.currentHp, Is.EqualTo(stats.maxHp));
            Assert.That(stats.extraCritValue, Is.EqualTo(5));
            Assert.That(stats.moveSpeed, Is.EqualTo(5.3f).Within(0.001f));
        }

        [Test]
        public void RunGrowthRules_WeightsCommonAboveEpic()
        {
            Assert.That(RunGrowthRules.RarityWeight(ItemData.Rarity.Common), Is.EqualTo(12f));
            Assert.That(RunGrowthRules.RarityWeight(ItemData.Rarity.Rare), Is.EqualTo(4f));
            Assert.That(RunGrowthRules.RarityWeight(ItemData.Rarity.Epic), Is.EqualTo(1f));

            var common = MakeItem("common", "凡", rarity: ItemData.Rarity.Common);
            var epic = MakeItem("epic", "传", rarity: ItemData.Rarity.Epic);
            var pool = new List<ItemData> { common, epic };
            Assert.That(RunGrowthRules.PickWeighted(pool, 0f), Is.SameAs(common));
            Assert.That(RunGrowthRules.PickWeighted(pool, 0.95f), Is.SameAs(epic));
            Assert.That(RunGrowthRules.PickWeighted(new List<ItemData>(), 0.2f), Is.Null);
        }

        [Test]
        public void UpgradeManager_PrefersResourceDatabaseThenFallsBackToDefaults()
        {
            var manager = CreateManager(null);
            var asset = Resources.Load<ItemDatabaseAsset>("ItemDatabase");
            manager.SetItemDatabase(new List<ItemData>());
            manager.PrepareNewBattle();

            var options = manager.CreateUpgradeOptions(3);
            Assert.That(options.Count, Is.GreaterThan(0));
            if (asset == null || asset.items == null || asset.items.Count == 0)
            {
                Assert.That(manager.defaultItems.Exists(item => item != null && item.itemId == "util_scavenger"), Is.True);
                Assert.That(options.TrueForAll(option => manager.defaultItems.Contains(option)), Is.True);
            }
            else
            {
                Assert.That(options.TrueForAll(option => asset.items.Contains(option)), Is.True);
            }
        }

        [Test]
        public void SummonManager_SpawnsInkSpiritWhenChosenDuringBattle()
        {
            var player = Track(new GameObject("growth-summon-player"));
            player.tag = "Player";
            SummonManager.Instance.InitializeForBattle(player);
            Assert.That(Object.FindObjectsOfType<SummonAI>(), Is.Empty);

            Assert.That(Inventory.Instance.AddOrUpgrade(
                "summon_ink_spirit", "墨魂", "召唤", "summon", 5), Is.True);
            var summons = Object.FindObjectsOfType<SummonAI>();
            Assert.That(summons, Has.Length.EqualTo(1));
            Assert.That(summons[0].type, Is.EqualTo(SummonAI.SummonType.InkSpirit));
            Assert.That(summons[0].damage, Is.EqualTo(8));

            Assert.That(Inventory.Instance.AddOrUpgrade(
                "summon_ink_spirit", "墨魂", "召唤", "summon", 5), Is.True);
            summons = Object.FindObjectsOfType<SummonAI>();
            Assert.That(summons, Has.Length.EqualTo(1));
            Assert.That(summons[0].damage, Is.EqualTo(11));
        }

        [Test]
        public void ElementalEffects_StackAndCapFrostSlowWithBossResistance()
        {
            var inventory = Inventory.Instance;
            Assert.That(inventory.AddOrUpgrade("elem_burn", "灼烧", "", "elemental", 5), Is.True);
            for (int i = 0; i < 5; i++)
            {
                Assert.That(inventory.AddOrUpgrade("elem_frost", "冰霜", "", "elemental", 5), Is.True);
            }

            var gruntObject = Track(new GameObject("growth-grunt"));
            gruntObject.AddComponent<Rigidbody2D>();
            gruntObject.AddComponent<BoxCollider2D>();
            var grunt = gruntObject.AddComponent<Grunt>();
            if (gruntObject.GetComponent<Hurtbox>() == null)
            {
                gruntObject.AddComponent<Hurtbox>();
            }
            Assert.That(grunt.MovementSpeedScale, Is.EqualTo(1f).Within(0.001f));

            ElementalEffectManager.Instance.ApplyEffect(gruntObject, "elem_burn");
            ElementalEffectManager.Instance.ApplyEffect(gruntObject, "elem_frost");

            var effects = gruntObject.GetComponents<ActiveEffect>();
            Assert.That(effects, Has.Length.EqualTo(2));
            ActiveEffect frost = null;
            for (int i = 0; i < effects.Length; i++)
            {
                if (effects[i].type == ElementalType.Frost)
                {
                    frost = effects[i];
                }
            }

            Assert.That(frost, Is.Not.Null);
            Assert.That(frost.slowPercent, Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(grunt.MovementSpeedScale, Is.EqualTo(0.4f).Within(0.001f));

            var bossObject = Track(new GameObject("growth-boss"));
            bossObject.SetActive(false);
            bossObject.AddComponent<Rigidbody2D>();
            var boss = bossObject.AddComponent<Boss>();
            var bossFrost = bossObject.AddComponent<ActiveEffect>();
            bossFrost.Init(ElementalType.Frost, 1f, 4f, slow: 1f);
            Assert.That(boss.MovementSpeedScale, Is.EqualTo(0.7f).Within(0.001f));
        }

        [Test]
        public void GetActiveModifiers_ReturnsZeroWithoutCreatingTalentManager()
        {
            Assert.That(GameObject.Find("[TalentManager]"), Is.Null);
            var modifiers = TalentManager.GetActiveModifiers();
            Assert.That(modifiers.AttackBonus, Is.EqualTo(0));
            Assert.That(modifiers.MaxHpBonus, Is.EqualTo(0));
            Assert.That(modifiers.CritChanceBonus, Is.EqualTo(0f));
            Assert.That(modifiers.LifestealRate, Is.EqualTo(0f));
            Assert.That(modifiers.CooldownReductionRate, Is.EqualTo(0f));
            Assert.That(modifiers.ExpGainMultiplier, Is.EqualTo(1f));
            Assert.That(TalentManager.GetActiveModifier(TalentStatType.Attack).Flat, Is.EqualTo(0f));
            Assert.That(GameObject.Find("[TalentManager]"), Is.Null);
        }

        [Test]
        public void RecalculateSecondaryStats_KeepsTalentBonusesThroughAnotherRecalc()
        {
            var stats = CreateStats();
            var bolts = stats.gameObject.AddComponent<InkBoltSpawner>();
            bolts.attackSpeed = 1.2f;
            bolts.RefreshAttackInterval();
            var talent = TalentManager.Instance;
            talent.AllTalents.Clear();
            talent.AllTalents.Add(new TalentNode
            {
                id = "test_bundle",
                currentLevel = 1,
                attackPerLevel = 3,
                maxHpPerLevel = 15,
                moveSpeedPerLevel = 0.5f,
                expGainPerLevel = 10,
                critChancePerLevel = 1,
                lifestealPerLevel = 2,
                cooldownPerLevel = 10,
                startingLevelPerLevel = 1
            });

            var modifiers = talent.GetModifiers();
            Assert.That(modifiers.AttackBonus, Is.EqualTo(3));
            Assert.That(modifiers.CritChanceBonus, Is.EqualTo(0.01f).Within(0.0001f));
            Assert.That(modifiers.LifestealRate, Is.EqualTo(0.02f).Within(0.0001f));
            Assert.That(modifiers.CooldownReductionRate, Is.EqualTo(0.1f).Within(0.0001f));
            Assert.That(modifiers.ExpGainMultiplier, Is.EqualTo(1.1f).Within(0.0001f));
            Assert.That(modifiers.StartingLevelBonus, Is.EqualTo(1));

            stats.ApplyInventoryBonuses();
            AssertTalentLayer(stats, bolts, level: 1);

            stats.RecalculateSecondaryStats();
            stats.UpdateMoveSpeed();
            AssertTalentLayer(stats, bolts, level: 1);

            stats.currentHp = 50;
            stats.ApplyLifesteal(100);
            Assert.That(stats.currentHp, Is.EqualTo(52));

            int levelBefore = stats.level;
            talent.ApplyToPlayer(stats);
            Assert.That(stats.level, Is.EqualTo(levelBefore + 1));
            AssertTalentLayer(stats, bolts, level: stats.level);
            int attackOnce = stats.attack;
            talent.ApplyToPlayer(stats);
            Assert.That(stats.level, Is.EqualTo(levelBefore + 2));
            Assert.That(stats.attack, Is.Not.EqualTo(attackOnce + 3),
                "第二次开局应用不能把攻击扁平加成再加一遍。");
            var expected = PrimaryAttributeConverter.Convert(stats.primary, stats.level);
            Assert.That(stats.attack, Is.EqualTo(expected.GetAtk(stats.combatStyle) + 3));
        }

        static void AssertTalentLayer(CharacterStats stats, InkBoltSpawner bolts, int level)
        {
            bolts.RefreshAttackInterval();
            var expected = PrimaryAttributeConverter.Convert(stats.primary, level);
            int talentCrit = Mathf.RoundToInt(0.01f * DamageCalculator.CritLevelCoefficient(level));
            Assert.That(stats.attack, Is.EqualTo(expected.GetAtk(stats.combatStyle) + 3));
            Assert.That(stats.maxHp, Is.EqualTo(expected.maxHp + 15));
            Assert.That(stats.extraCritValue, Is.EqualTo(talentCrit));
            Assert.That(stats.lifestealPercent, Is.EqualTo(2f).Within(0.001f));
            Assert.That(stats.expGainMultiplier, Is.EqualTo(1.1f).Within(0.001f));
            Assert.That(stats.moveSpeed, Is.EqualTo(5.5f).Within(0.001f));
            Assert.That(stats.dashCooldown, Is.EqualTo(0.45f).Within(0.001f));
            Assert.That(bolts.AttackInterval, Is.EqualTo(1.08f).Within(0.001f));
        }

        private CharacterStats CreateStats()
        {
            var player = Track(new GameObject("growth-player"));
            return player.AddComponent<CharacterStats>();
        }

        private UpgradeManager CreateManager(CharacterStats stats)
        {
            var managerObject = Track(new GameObject("growth-manager"));
            var manager = managerObject.AddComponent<UpgradeManager>();
            _managers.Add(manager);
            manager.EnsureDefaultItems();
            if (stats != null)
            {
                manager.Initialize(stats);
            }

            return manager;
        }

        private LevelUpUI CreateUi(out UpgradeManager manager, CharacterStats stats)
        {
            var managerObject = Track(new GameObject("growth-manager"));
            manager = managerObject.AddComponent<UpgradeManager>();
            _managers.Add(manager);
            manager.EnsureDefaultItems();
            var ui = managerObject.AddComponent<LevelUpUI>();
            manager.levelUpUI = ui;
            manager.Initialize(stats);
            return ui;
        }

        private ItemData MakeItem(
            string id,
            string itemName,
            int strength = 0,
            float crit = 0f,
            float critDamage = 0f,
            float cooldown = 0f,
            float pickup = 0f,
            float lifesteal = 0f,
            int maxLevel = 5,
            bool weapon = false,
            string weaponId = "",
            ItemData.Rarity rarity = ItemData.Rarity.Common)
        {
            var item = Track(ScriptableObject.CreateInstance<ItemData>());
            item.itemId = id;
            item.itemName = itemName;
            item.description = itemName;
            item.type = ItemData.ItemType.Utility;
            item.strengthBonus = strength;
            item.critChanceBonus = crit;
            item.critDamageBonus = critDamage;
            item.cooldownReduction = cooldown;
            item.pickupRangeBonus = pickup;
            item.lifestealBonus = lifesteal;
            item.maxLevel = maxLevel;
            item.isWeapon = weapon;
            item.weaponBehaviourId = weaponId;
            item.rarity = rarity;
            return item;
        }

        private static ItemData FindDefault(UpgradeManager manager, string id)
        {
            for (int i = 0; i < manager.defaultItems.Count; i++)
            {
                if (manager.defaultItems[i] != null && manager.defaultItems[i].itemId == id)
                {
                    return manager.defaultItems[i];
                }
            }

            Assert.Fail("默认库缺少 " + id);
            return null;
        }

        private static int PassiveLevel(string id)
        {
            var inventory = Inventory.ExistingInstance;
            if (inventory == null)
            {
                return 0;
            }

            for (int i = 0; i < inventory.Count; i++)
            {
                if (inventory.Items[i] != null && inventory.Items[i].id == id)
                {
                    return inventory.Items[i].currentLevel;
                }
            }

            return 0;
        }

        private T Track<T>(T obj) where T : Object
        {
            _owned.Add(obj);
            return obj;
        }
    }
}
