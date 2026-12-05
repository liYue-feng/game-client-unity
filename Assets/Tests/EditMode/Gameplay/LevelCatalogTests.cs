using System;
using System.Linq;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed class LevelCatalogTests
    {
        private static LevelCatalog LoadProductionCatalog()
        {
            var asset = Resources.Load<TextAsset>("Levels/campaign");
            Assert.That(asset, Is.Not.Null, "Resources/Levels/campaign.json 必须存在。");
            return LevelCatalog.Parse(asset.text);
        }

        [Test]
        public void ProductionCatalog_HasChapterOneWithFiveContiguousLevels()
        {
            var catalog = LoadProductionCatalog();

            Assert.That(catalog.Chapters.Count, Is.GreaterThanOrEqualTo(1));
            Assert.That(catalog.Chapters[0].chapter, Is.EqualTo(1));
            Assert.That(catalog.Chapters[0].levels.Select(level => level.level), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
            Assert.That(catalog.Chapters[0].levels.Select(level => level.DisplayCode),
                Is.EqualTo(new[] { "1-1", "1-2", "1-3", "1-4", "1-5" }));
            Assert.That(catalog.Levels.All(level => !string.IsNullOrWhiteSpace(level.title)), Is.True);
            Assert.That(catalog.Levels.All(level => !string.IsNullOrWhiteSpace(level.theme)), Is.True);
        }

        [Test]
        public void ProductionCatalog_ContinuesIntoFiveTempleStagesWithABellSoulFinale()
        {
            var catalog = LoadProductionCatalog();
            Assert.That(catalog.Next(5)?.DisplayCode, Is.EqualTo("2-1"));
            Assert.That(catalog.Chapters[1].levels.Select(level => level.level), Is.EqualTo(new[] { 6, 7, 8, 9, 10 }));
            var finalWave = catalog.Find(10).waves.Last();
            Assert.That(finalWave.enemies.Length, Is.EqualTo(1));
            Assert.That(finalWave.enemies[0].type, Is.EqualTo("bell_soul"));
            Assert.That(finalWave.enemies[0].count, Is.EqualTo(1));
        }

        [Test]
        public void ProductionCatalog_LevelsOneToFourAreThreeMinionWavesThenOneElite()
        {
            var catalog = LoadProductionCatalog();

            foreach (var level in catalog.Levels.Where(level => level.level <= 4))
            {
                Assert.That(level.bossLevel, Is.False, level.title);
                Assert.That(level.waves.Length, Is.EqualTo(4), level.title);
                for (var w = 0; w < 3; w++)
                {
                    Assert.That(level.waves[w].enemies.All(spawn => spawn.type == "grunt" || spawn.type == "archer"),
                        Is.True, $"{level.title} 第 {w + 1} 波只能是小怪");
                }

                var eliteWave = level.waves[3].enemies;
                Assert.That(eliteWave.Length, Is.EqualTo(1), level.title);
                Assert.That(eliteWave[0].type, Is.EqualTo("elite"), level.title);
                Assert.That(eliteWave[0].count, Is.EqualTo(1), level.title);
            }
        }

        [Test]
        public void ProductionCatalog_LevelFiveIsTheChapterBoss()
        {
            var level = LoadProductionCatalog().Find(5);

            Assert.That(level.bossLevel, Is.True);
            var bosses = level.waves.SelectMany(wave => wave.enemies).Where(spawn => spawn.type == "boss").ToArray();
            Assert.That(bosses.Sum(spawn => spawn.count), Is.EqualTo(1));
            Assert.That(level.waves.Last().enemies.Any(spawn => spawn.type == "boss"), Is.True, "Boss 必须在最后一波");
        }

        [Test]
        public void ProductionCatalog_ScalesRiseWithinEachChapter()
        {
            var levels = LoadProductionCatalog().Levels;
            for (var i = 1; i < levels.Count; i++)
            {
                Assert.That(levels[i].scale.hp, Is.GreaterThanOrEqualTo(levels[i - 1].scale.hp), levels[i].title);
                // 跨章切换基础伤害、挥击范围和墨池机制，倍率不能直接比较；跨章难度由完整战斗采样验证。
                if (levels[i].chapter == levels[i - 1].chapter)
                    Assert.That(levels[i].scale.damage, Is.GreaterThanOrEqualTo(levels[i - 1].scale.damage), levels[i].title);
            }
        }

        [Test]
        public void ProductionCatalog_EveryLevelFitsTheServerKillAndScoreCaps()
        {
            foreach (var level in LoadProductionCatalog().Levels)
            {
                var total = LevelCatalog.TotalEnemies(level);
                Assert.That(total, Is.LessThanOrEqualTo(BackendSettlementLimits.MaxKills(level.level)),
                    $"第 {level.level} 关 {total} 个敌人超过服务器击杀上限");
                Assert.That((long)total * BackendSettlementLimits.ScorePerKill,
                    Is.LessThanOrEqualTo(BackendSettlementLimits.MaxScore(level.level)));
            }
        }

        [Test]
        public void ProductionCatalog_SpawnScheduleSupportsThreeToFourMinuteLevels()
        {
            foreach (var level in LoadProductionCatalog().Levels)
            {
                // 排程只算出怪节奏，不含清怪和精英/Boss 战；再加上这部分正好落在 3~4 分钟。
                var seconds = LevelCatalog.ScheduledSpawnSeconds(level);
                // 首领的援军计时可与首领战并行；实际 180–240 秒仍由 PlayMode 检验。
                var maximum = level.bossLevel ? 180f : 165f;
                Assert.That(seconds, Is.InRange(105f, maximum), $"{level.title} 排程 {seconds:F1}s");
            }
        }

        [TestCase(1, 30)]
        [TestCase(2, 41)]
        [TestCase(3, 54)]
        [TestCase(4, 69)]
        [TestCase(5, 86)]
        [TestCase(10, 140)]
        public void BackendKillCap_MirrorsServerValidatorFormula(int level, int expected)
        {
            Assert.That(BackendSettlementLimits.MaxKills(level), Is.EqualTo(expected));
        }

        [Test]
        public void NextReturnsFollowingLevelOrNullAtTheEnd()
        {
            var catalog = LoadProductionCatalog();

            Assert.That(catalog.Next(1).level, Is.EqualTo(2));
            Assert.That(catalog.Next(catalog.LastLevel), Is.Null);
            Assert.That(catalog.Find(99), Is.Null);
        }

        [Test]
        public void ParseRejectsBrokenTables()
        {
            Assert.Throws<FormatException>(() => LevelCatalog.Parse(""));
            Assert.Throws<FormatException>(() => LevelCatalog.Parse("{\"chapters\":[]}"));
            Assert.Throws<FormatException>(() => LevelCatalog.Parse(
                "{\"chapters\":[{\"chapter\":1,\"levels\":[{\"level\":2,\"waves\":[{\"enemies\":[{\"type\":\"grunt\",\"count\":1}]}]}]}]}"));
            Assert.Throws<FormatException>(() => LevelCatalog.Parse(
                "{\"chapters\":[{\"chapter\":1,\"levels\":[{\"level\":1,\"waves\":[{\"enemies\":[{\"type\":\"dragon\",\"count\":1}]}]}]}]}"));
            Assert.Throws<FormatException>(() => LevelCatalog.Parse(
                "{\"chapters\":[{\"chapter\":1,\"levels\":[{\"level\":1,\"bossLevel\":true,\"waves\":[{\"enemies\":[{\"type\":\"grunt\",\"count\":1}]}]}]}]}"));
        }

        [Test]
        public void MissingScaleFieldsDefaultToOne()
        {
            var catalog = LevelCatalog.Parse(
                "{\"chapters\":[{\"chapter\":1,\"levels\":[{\"level\":1,\"waves\":[{\"enemies\":[{\"type\":\"grunt\",\"count\":2}]}]}]}]}");
            var level = catalog.Find(1);

            Assert.That(LevelCatalog.Positive(level.scale.hp), Is.EqualTo(1f));
            Assert.That(LevelCatalog.Positive(level.waves[0].enemies[0].hpScale), Is.EqualTo(1f));
            Assert.That(LevelCatalog.Positive(0f), Is.EqualTo(1f));
        }

        [TestCase(1, 0, true)]
        [TestCase(2, 0, false)]
        [TestCase(2, 1, true)]
        [TestCase(3, 1, false)]
        [TestCase(5, 4, true)]
        [TestCase(5, 9, true)]
        [TestCase(0, 9, false)]
        public void UnlockRequiresPreviousLevelCleared(int level, int highestCleared, bool expected)
        {
            Assert.That(LevelProgressRules.IsUnlocked(level, highestCleared), Is.EqualTo(expected));
        }

        [Test]
        public void ProgressOnlyAdvancesOnVictoryAndNeverGoesBack()
        {
            Assert.That(LevelProgressRules.AfterOutcome(0, 1, true), Is.EqualTo(1));
            Assert.That(LevelProgressRules.AfterOutcome(1, 2, false), Is.EqualTo(1));
            Assert.That(LevelProgressRules.AfterOutcome(4, 2, true), Is.EqualTo(4));
            Assert.That(LevelProgressRules.IsCleared(3, 3), Is.True);
            Assert.That(LevelProgressRules.IsCleared(4, 3), Is.False);
            Assert.That(LevelProgressRules.DefaultSelection(0, 5), Is.EqualTo(1));
            Assert.That(LevelProgressRules.DefaultSelection(2, 5), Is.EqualTo(3));
            Assert.That(LevelProgressRules.DefaultSelection(9, 5), Is.EqualTo(5));
        }

        [Test]
        public void LevelScaleMultipliesBaselineBeforeWaveGrowth()
        {
            var baseline = new EnemyStatBaseline(30, 10, 2f, 0f, 0.5f, 0.3f);

            var scaled = EnemyLevelScaling.Scale(baseline, 1.5f, 0.75f, 0.9f);
            var wave2 = EnemyWaveScaling.Calculate(scaled, 1, new EnemyWaveMultipliers(1.1f, 1.1f, 1f));

            Assert.That(scaled.MaxHp, Is.EqualTo(45));
            Assert.That(scaled.Damage, Is.EqualTo(8));
            Assert.That(wave2.MaxHp, Is.EqualTo(50));
            Assert.That(wave2.Damage, Is.EqualTo(9));
        }

        [Test]
        public void WavePlanPreservesCountsSidesAndPacingOfLevelOne()
        {
            var level = LoadProductionCatalog().Find(1);
            var plan = LevelWavePlan.Compile(level);

            Assert.That(plan.Length, Is.EqualTo(4));
            Assert.That(plan[0].spawns[0].side, Is.EqualTo(ArenaSpawnSide.Right));
            Assert.That(plan[0].spawns[0].delayBefore, Is.EqualTo(0f));
            Assert.That(plan[0].spawns[0].interval, Is.EqualTo(1.6f));
            Assert.That(plan[0].spawns[1].delayBefore, Is.EqualTo(16f));
            Assert.That(plan[3].spawns[0].type, Is.EqualTo("elite"));
            Assert.That(plan[3].spawns[0].hpScale, Is.GreaterThan(1f));

            var bossLevel = LoadProductionCatalog().Find(5);
            var boss = LevelWavePlan.Compile(bossLevel);
            var bossSpawn = boss[boss.Length - 1].spawns[0];
            Assert.That(bossSpawn.type, Is.EqualTo("boss"));
            Assert.That(bossSpawn.hpScale, Is.GreaterThan(1f));
        }

        [Test]
        public void UnspecifiedSideAlternatesAndMissingHpScaleStaysOne()
        {
            var catalog = LevelCatalog.Parse(
                "{\"chapters\":[{\"chapter\":1,\"levels\":[{\"level\":1,\"waves\":[{\"spawnDelay\":1,\"enemies\":[{\"type\":\"grunt\",\"count\":1},{\"type\":\"archer\",\"count\":2,\"side\":\"left\"}]}]}]}]}");
            var plan = LevelWavePlan.Compile(catalog.Find(1));

            Assert.That(plan[0].spawns[0].side, Is.EqualTo(ArenaSpawnSide.Right));
            Assert.That(plan[0].spawns[1].side, Is.EqualTo(ArenaSpawnSide.Left));
            Assert.That(plan[0].spawns[0].hpScale, Is.EqualTo(1f));
            Assert.That(plan[0].spawns[0].interval, Is.EqualTo(1f));
        }

        [TestCase(0, 1)]
        [TestCase(1, 1)]
        [TestCase(5, 5)]
        [TestCase(100, 100)]
        [TestCase(140, 100)]
        public void ReportedDungeonLevelStaysInsideTheServerRange(int level, int expected)
        {
            Assert.That(LevelProgressRules.ReportedDungeonLevel(level), Is.EqualTo(expected));
        }

        [Test]
        public void OfflineVictoryAdvancesHighestClearedAndTutorialResetClearsTheStep()
        {
            var previousClear = PlayerPrefs.GetInt(LevelProgressStore.OfflineKey, 0);
            var previousStep = PlayerPrefs.GetInt(LevelProgressStore.TutorialKey, 0);
            try
            {
                PlayerPrefs.DeleteKey(LevelProgressStore.OfflineKey);
                PlayerPrefs.DeleteKey(LevelProgressStore.TutorialKey);
                LevelProgressStore.CommitOfflineVictory(1);
                LevelProgressStore.CommitOfflineVictory(1);
                LevelProgressStore.SavedTutorialStep = 3;
                LevelProgressStore.ResetTutorial();

                Assert.That(LevelProgressStore.OfflineHighestCleared, Is.EqualTo(1));
                Assert.That(LevelProgressStore.SavedTutorialStep, Is.EqualTo(0));
                LevelRunContext.Select(4);
                Assert.That(LevelRunContext.SelectedLevel, Is.EqualTo(4));
                LevelRunContext.ResetSelection();
                Assert.That(LevelRunContext.SelectedLevel, Is.EqualTo(1));
            }
            finally
            {
                PlayerPrefs.SetInt(LevelProgressStore.OfflineKey, previousClear);
                PlayerPrefs.SetInt(LevelProgressStore.TutorialKey, previousStep);
                LevelRunContext.ResetSelection();
            }
        }
    }
}
