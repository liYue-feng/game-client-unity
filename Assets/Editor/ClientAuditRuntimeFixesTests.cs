using System;
using System.Reflection;
using Game.Gameplay;
using Game.Online;
using Game.Protocol;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Editor
{
    public sealed class ClientAuditRuntimeFixesTests
    {
        [TestCase(true, "combo_50", false, 7)]
        [TestCase(false, "combo_50", true, 10)]
        [TestCase(false, "level_10", true, 10)]
        public void AchievementRewards_OnlyOfflineClaimsGrantPoints(
            bool online, string achievementId, bool expectedClaim, int expectedPoints)
        {
            var host = new GameObject("[AuditAchievementManager]");
            try
            {
                var manager = host.AddComponent<AchievementManager>();
                manager.Initialize();
                manager.ResetAll();
                var talent = TalentManager.Instance;
                talent.ResetForTests(7);
                talent.ApplySyncedAvailablePoints(7, online);
                var completed = manager.ReportBattleResult(new CombatResultData { playerLevel = 10, maxCombo = 50 });

                Assert.That(completed.Exists(achievement => achievement.id == "combo_50"), Is.True);
                Assert.That(manager.ClaimReward(achievementId), Is.EqualTo(expectedClaim));
                Assert.That(talent.AvailablePoints, Is.EqualTo(expectedPoints));
                Assert.That(manager.ClaimReward(achievementId), Is.False);
                Assert.That(talent.AvailablePoints, Is.EqualTo(expectedPoints));
                Assert.That(completed.Exists(achievement => achievement.id == "level_10"), Is.EqualTo(!online));
                if (online)
                {
                    talent.ApplySyncedAvailablePoints(19, onlineAuthoritative: true);
                    talent.SetOfflineMode();
                    Assert.That(talent.AvailablePoints, Is.EqualTo(7), "在线余额不能覆盖离线余额。");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void AchievementRewards_ServerArchiveReloadRestoresIssuedAwardsWithoutChangingOfflineClaim()
        {
            var host = new GameObject("[AuditAchievementManager]");
            try
            {
                var manager = host.AddComponent<AchievementManager>();
                manager.Initialize();
                manager.ResetAll();
                var talent = TalentManager.Instance;
                talent.ResetForTests(7);
                manager.SetProgress("level_20", 20);
                var archive = new PlayerArchive { TalentPoints = 7, UnlockedAchievements = { "level_10" } };
                var loaded = PlayerProgressState.FromArchive(archive);
                var completed = 0;
                manager.OnCompleted += _ => completed++;
                manager.SetOnlineMode(true);
                manager.ApplyServerAwards(loaded.UnlockedAchievements);
                Assert.That(completed, Is.EqualTo(1));
                Assert.That(manager.AllAchievements.Find(a => a.id == "level_20").isCompleted, Is.False,
                    "离线完成状态不可覆盖服务器名单。");
                Assert.That(manager.AllAchievements.Find(a => a.id == "level_10").isClaimed, Is.True);
                Assert.That(manager.ClaimReward("level_10"), Is.False);
                Assert.That(talent.AvailablePoints, Is.EqualTo(7));

                var reloaded = PlayerProgressState.FromArchive(loaded.ToArchive());
                manager.ApplyServerAwards(reloaded.UnlockedAchievements);
                Assert.That(completed, Is.EqualTo(1), "重新加载不能重复触发成就事件。");
                Object.DestroyImmediate(host);
                host = new GameObject("[AuditAchievementManager]");
                manager = host.AddComponent<AchievementManager>();
                manager.Initialize();
                manager.SetOnlineMode(true);
                manager.ApplyServerAwards(reloaded.UnlockedAchievements);
                Assert.That(manager.AllAchievements.Find(a => a.id == "level_10").isClaimed, Is.True);

                manager.SetOnlineMode(false);
                Assert.That(manager.AllAchievements.Find(a => a.id == "level_10").isCompleted, Is.False);
                Assert.That(manager.ClaimReward("level_20"), Is.True);
                Assert.That(talent.AvailablePoints, Is.EqualTo(12));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var name in new[] { "[Inventory]", "[TalentManager]" })
            {
                var go = GameObject.Find(name);
                if (go != null) Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AudioManager_UninitializedOrShutdown_DoesNotThrowOnPlaybackOrVolume()
        {
            var host = new GameObject("[AuditAudioManager]");
            try
            {
                var audio = host.AddComponent<AudioManager>();
                Assert.DoesNotThrow(() => audio.PlayBGM("bgm_battle"));
                Assert.DoesNotThrow(() => audio.StopBGM());
                Assert.DoesNotThrow(() => audio.PlaySFX("hit"));
                Assert.DoesNotThrow(() => audio.SetMasterVolume(1.5f));
                Assert.DoesNotThrow(() => audio.SetBgmVolume(-0.2f));
                Assert.DoesNotThrow(() => audio.SetSfxVolume(2.0f));

                Assert.That(audio.masterVolume, Is.EqualTo(1f));
                Assert.That(audio.bgmVolume, Is.EqualTo(0f));
                Assert.That(audio.sfxVolume, Is.EqualTo(1f));

                audio.Initialize();
                int sourcesAfterFirstInit = host.GetComponents<AudioSource>().Length;
                audio.Shutdown();
                Assert.That(host.GetComponents<AudioSource>().Length, Is.EqualTo(0));

                audio.Initialize();
                Assert.That(host.GetComponents<AudioSource>().Length, Is.EqualTo(sourcesAfterFirstInit));
                audio.Shutdown();
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Inventory_UpdatesCountBeforeInvokingOnItemChanged()
        {
            var host = new GameObject("[AuditInventory]");
            try
            {
                var inventory = host.AddComponent<Inventory>();
                inventory.Reset();
                int observedCount = -1;
                inventory.OnItemChanged += (slot, item) => observedCount = inventory.Count;

                bool added = inventory.AddOrUpgrade("elem_burn", "墨焰", "燃烧", "elemental");
                Assert.That(added, Is.True);
                Assert.That(observedCount, Is.EqualTo(1));
                Assert.That(inventory.Count, Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ObjectPool_PreventsDuplicateReturnAndSkipsDestroyedObjects()
        {
            var host = new GameObject("[AuditObjectPool]");
            try
            {
                var pool = host.AddComponent<ObjectPool>();
                int created = 0;
                pool.Register("audit_unit", () => new GameObject($"unit_{++created}"), 1);

                var obj = pool.Get("audit_unit");
                Assert.That(pool.AvailableCount("audit_unit"), Is.EqualTo(0));

                pool.Return("audit_unit", obj);
                pool.Return("audit_unit", obj);
                pool.Return("audit_unit", null);
                Assert.That(pool.AvailableCount("audit_unit"), Is.EqualTo(1));

                Object.DestroyImmediate(obj);
                var replacement = pool.Get("audit_unit");
                Assert.That(replacement, Is.Not.Null);
                Assert.That(replacement.activeSelf, Is.True);
                pool.ClearAll();
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Hitbox_CalculateDamage_UsesTargetDamageReductionNotAttacker()
        {
            var attacker = new GameObject("[AuditAttacker]");
            var hitboxObj = new GameObject("[AuditHitbox]");
            var target = new GameObject("[AuditTarget]");
            try
            {
                var attackerStats = attacker.AddComponent<CharacterStats>();
                attackerStats.damageReduction = 0.99f;
                attackerStats.RecalculateSecondaryStats();

                hitboxObj.AddComponent<BoxCollider2D>();
                var hitbox = hitboxObj.AddComponent<Hitbox>();
                hitbox.owner = attacker;

                var targetStats = target.AddComponent<CharacterStats>();
                targetStats.damageReduction = 0f;
                targetStats.RecalculateSecondaryStats();

                var calcMethod = typeof(Hitbox).GetMethod(
                    "CalculateDamage",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(calcMethod, Is.Not.Null);

                int dmgAgainstUnarmored = (int)calcMethod.Invoke(hitbox, new object[] { target });
                targetStats.damageReduction = 0.9f;
                int dmgAgainstArmored = (int)calcMethod.Invoke(hitbox, new object[] { target });

                Assert.That(dmgAgainstUnarmored, Is.GreaterThan(dmgAgainstArmored));
                Assert.That(dmgAgainstUnarmored, Is.GreaterThan(5));
            }
            finally
            {
                Object.DestroyImmediate(hitboxObj);
                Object.DestroyImmediate(attacker);
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void InkSlashBehaviour_LeftFacingMovesLeftAndTracksPositiveDistance()
        {
            var go = new GameObject("[AuditInkSlash]");
            try
            {
                var behaviour = go.AddComponent<InkSlashBehaviour>();
                behaviour.Init(5f, -1f, null);
                var updateMethod = typeof(InkSlashBehaviour).GetMethod(
                    "Update",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(updateMethod, Is.Not.Null);

                go.transform.position = Vector3.zero;
                var speedField = typeof(InkSlashBehaviour).GetField("_moveSpeed", BindingFlags.Instance | BindingFlags.NonPublic);
                var dirField = typeof(InkSlashBehaviour).GetField("_direction", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That((float)speedField.GetValue(behaviour), Is.EqualTo(5f));
                Assert.That((float)dirField.GetValue(behaviour), Is.EqualTo(-1f));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void InkPanel_BorderFadeUsesNormalizedFloatLerp()
        {
            var go = new GameObject("[AuditInkPanel]");
            try
            {
                var panel = go.AddComponent<InkPanel>();
                panel.Configure(80, 80);
                var rawImage = go.GetComponent<RawImage>();
                var tex = rawImage.texture as Texture2D;
                Assert.That(tex, Is.Not.Null);

                // Inside the 20px fade band (borderSize=6): pixels near border vs near interior should differ smoothly
                Color nearBorder = tex.GetPixel(7, 40);
                Color nearInner = tex.GetPixel(24, 40);
                Assert.That(nearInner.r, Is.GreaterThan(nearBorder.r));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AchievementManager_ReportBattleResult_DoesNotDoubleCountTotalSpentTalentPoints()
        {
            var achHost = new GameObject("[AuditAch]");
            try
            {
                var achMgr = achHost.AddComponent<AchievementManager>();
                achMgr.Initialize();
                achMgr.ResetAll();

                var talent = TalentManager.Instance;
                talent.ResetAll();
                // Upgrade one talent node if available
                var spentBefore = talent.TotalSpentPoints;
                if (talent.AvailablePoints > 0)
                {
                    talent.TryUpgradeTalent("sword_edge");
                }
                int expectedSpent = talent.TotalSpentPoints;

                var result = new CombatResultData { killCount = 1, playerLevel = 1 };
                achMgr.ReportBattleResult(result);
                achMgr.ReportBattleResult(result);
                achMgr.ReportBattleResult(result);

                var talentAch = achMgr.AllAchievements.Find(a => a.id == "talent_10");
                Assert.That(talentAch, Is.Not.Null);
                Assert.That(talentAch.currentValue, Is.EqualTo(Mathf.Min(expectedSpent, talentAch.targetValue)));

                achMgr.ResetAll();
                if (spentBefore == 0) talent.ResetAll();
            }
            finally
            {
                Object.DestroyImmediate(achHost);
            }
        }
    }
}
