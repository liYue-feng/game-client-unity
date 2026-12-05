using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class BattleAutoPlayRegressionTests
    {
        private const string CalibrationEnvironmentVariable = "GAME_CHAPTER_ONE_CALIBRATION";
        private readonly List<string> _errors = new List<string>();

        [UnityTest]
        [Timeout(1200000)]
        public IEnumerator ChapterOneAutoPlayClearsLevelsOneThroughFive()
        {
            _errors.Clear();
            var notes = new List<string>();
            var offlineBefore = PlayerPrefs.GetInt(LevelProgressStore.OfflineKey, 0);
            var tutorialBefore = PlayerPrefs.GetInt(LevelProgressStore.TutorialKey, 0);
            Application.logMessageReceived += HandleLog;
            LevelRunContext.ResetSelection();
            Time.timeScale = 1f;
            try
            {
                for (var level = 1; level <= 5; level++)
                {
                    var failures = 0;
                    var cleared = false;
                    for (var attempt = 1; attempt <= 4 && !cleared; attempt++)
                    {
                        Time.timeScale = 1f;
                        Time.maximumDeltaTime = 0.3333333f;
                        LevelRunContext.Select(level);
                        yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
                        yield return null;
                        yield return null;
                        yield return WaitForApplicationReady();

                        var spawner = FindActiveSceneComponent("WaveSpawner");
                        Assert.That(spawner, Is.Not.Null, "BattleScene 必须有 WaveSpawner。");
                        Assert.That((int)spawner.GetType().GetProperty("ActiveDungeonLevel").GetValue(spawner),
                            Is.EqualTo(level));
                        var autoType = spawner.GetType().Assembly.GetType("BattleAutoPlayer");
                        Assert.That(autoType, Is.Not.Null, "BattleAutoPlayer 必须随客户端脚本编译。");
                        var host = new GameObject("BattleAutoPlayHost");
                        var driver = host.AddComponent(autoType);
                        var finished = autoType.GetProperty("Finished");
                        var deadline = Time.realtimeSinceStartup + 180f;
                        while (!(bool)finished.GetValue(driver))
                        {
                            if (Time.realtimeSinceStartup > deadline)
                            {
                                Assert.Fail($"第 {level} 关第 {attempt} 次超过 180 秒仍未结束。\n" + ReadReport(autoType, driver));
                            }

                            yield return null;
                        }

                        var report = ReadReport(autoType, driver);
                        Debug.Log(report);
                        var victory = (bool)autoType.GetProperty("Victory").GetValue(driver);
                        var stalled = (bool)autoType.GetProperty("Stalled").GetValue(driver);
                        var died = (bool)autoType.GetProperty("PlayerDied").GetValue(driver);
                        var errors = (int)autoType.GetProperty("ErrorCount").GetValue(driver);
                        var hp = (int)autoType.GetProperty("RemainingHp").GetValue(driver);
                        var maxHp = (int)autoType.GetProperty("MaxHp").GetValue(driver);
                        var elapsed = (float)autoType.GetProperty("ElapsedRealtime").GetValue(driver);
                        if (victory && !stalled && !died && errors == 0 && _errors.Count == 0)
                        {
                            Assert.That((bool)autoType.GetProperty("StyleRoundSucceeded").GetValue(driver), Is.True, report);
                            cleared = true;
                            var gameTime = (float)autoType.GetProperty("ElapsedGameTime").GetValue(driver);
                            notes.Add($"第{level}关 游戏用时{gameTime:F1}s 墙钟{elapsed:F1}s 血量{hp}/{maxHp} 失败{failures}");
                        }
                        else
                        {
                            failures++;
                            notes.Add($"第{level}关 第{attempt}次未过 用时{elapsed:F1}s 血量{hp}/{maxHp} 卡死{stalled} 阵亡{died} 错误{errors}");
                            _errors.Clear();
                        }
                    }

                    if (!cleared)
                    {
                        Assert.Fail("第 " + level + " 关 4 次都没通过。\n" + string.Join("\n", notes));
                    }
                }

                Debug.Log("第一章自动通关\n" + string.Join("\n", notes));
                WriteChapterNotes(notes);
            }
            finally
            {
                Application.logMessageReceived -= HandleLog;
                WriteChapterNotes(notes);
                LevelRunContext.ResetSelection();
                PlayerPrefs.SetInt(LevelProgressStore.OfflineKey, offlineBefore);
                PlayerPrefs.SetInt(LevelProgressStore.TutorialKey, tutorialBefore);
                PlayerPrefs.Save();
                Time.timeScale = 1f;
                Time.maximumDeltaTime = 0.3333333f;
            }
        }

        [UnityTest]
        [Timeout(3600000)]
        public IEnumerator NormalPlayerCalibration_RunsChapterOneAcrossSeeds()
        {
            if (Environment.GetEnvironmentVariable(CalibrationEnvironmentVariable) != "1")
            {
                Assert.Ignore("普通玩家难度校准须设置 " + CalibrationEnvironmentVariable + "=1 后单独运行。");
            }

            var notes = new List<string>();
            var samples = new List<CalibrationSample>();
            var offlineBefore = PlayerPrefs.GetInt(LevelProgressStore.OfflineKey, 0);
            var tutorialBefore = PlayerPrefs.GetInt(LevelProgressStore.TutorialKey, 0);
            var randomBefore = UnityEngine.Random.state;
            var captureBefore = Time.captureDeltaTime;
            var maximumBefore = Time.maximumDeltaTime;
            LevelRunContext.ResetSelection();
            Time.timeScale = 1f;
            try
            {
                for (var level = 1; level <= 5; level++)
                {
                    var attempts = level >= 3 ? 10 : 5;
                    for (var seed = 1; seed <= attempts; seed++)
                    {
                        var sample = new CalibrationSample { Level = level, Seed = seed };
                        yield return RunScriptedAttempt(level, "Normal", seed, sample);
                        samples.Add(sample);
                        notes.Add(
                            $"普通 第{level}关 种子{seed} {(sample.Victory ? "胜利" : "失败")} "
                            + $"游戏用时{sample.GameSeconds:F1}s 血量{sample.Hp}/{sample.MaxHp} "
                            + $"卡死{sample.Stalled} 阵亡{sample.Died}");
                    }
                }

                for (var level = 1; level <= 5; level++)
                {
                    var group = samples.Where(sample => sample.Level == level).ToArray();
                    var winners = group.Where(sample => sample.Victory).ToArray();
                    notes.Add($"汇总 第{level}关 通过{winners.Length}/{group.Length} "
                        + $"全部平均{group.Average(s => s.GameSeconds):F1}s "
                        + $"胜利平均{winners.Select(s => s.GameSeconds).DefaultIfEmpty().Average():F1}s "
                        + $"平均剩余{group.Average(s => s.Hp):F1} HP（{MeanHpRatio(group):P1}）");
                }

                for (var level = 1; level <= 4; level++)
                {
                    var levelSamples = samples.Where(sample => sample.Level == level).ToArray();
                    var wins = levelSamples.Count(sample => sample.Victory);
                    var winners = levelSamples.Where(sample => sample.Victory).ToArray();
                    var meanTime = winners.Length == 0 ? 0f : winners.Average(sample => sample.GameSeconds);
                    if (level == 1)
                    {
                        Assert.That(wins, Is.EqualTo(5), "第 1 关普通玩家应全部通过。\n" + string.Join("\n", notes));
                        Assert.That(meanTime, Is.InRange(165f, 210f), "第 1 关应大约 3 分钟。\n" + string.Join("\n", notes));
                    }
                    else
                    {
                        Assert.That(meanTime, Is.InRange(180f, 240f), "第 " + level + " 关应在 3 到 4 分钟。\n" + string.Join("\n", notes));
                    }
                }

                var hp2 = MeanHpRatio(samples.Where(sample => sample.Level == 2));
                var hp3 = MeanHpRatio(samples.Where(sample => sample.Level == 3));
                var hp4 = MeanHpRatio(samples.Where(sample => sample.Level == 4));
                notes.Add($"剩余血量 第2关{hp2:P0} 第3关{hp3:P0} 第4关{hp4:P0}");
                var levelFour = samples.Where(sample => sample.Level == 4).ToArray();
                var levelFourWins = levelFour.Count(sample => sample.Victory);
                var boss = samples.Where(sample => sample.Level == 5).ToArray();
                var bossWins = boss.Count(sample => sample.Victory);
                var evidence = "\n" + string.Join("\n", notes);
                Assert.That(levelFourWins / (float)levelFour.Length, Is.InRange(0.60f, 0.80f),
                    "第 4 关普通玩家通过率应约为 70%。" + evidence);
                Assert.That(hp2, Is.GreaterThan(hp3), "第 2 关剩余血量应高于第 3 关。" + evidence);
                Assert.That(hp3, Is.GreaterThan(hp4), "第 3 关剩余血量应高于第 4 关。" + evidence);
                Assert.That(bossWins / (float)boss.Length, Is.InRange(0.35f, 0.50f),
                    "第 5 关通过率应大约 35% 到 50%。" + evidence);
            }
            finally
            {
                WriteCalibrationNotes(notes);
                UnityEngine.Random.state = randomBefore;
                Time.captureDeltaTime = captureBefore;
                Time.maximumDeltaTime = maximumBefore;
                LevelRunContext.ResetSelection();
                PlayerPrefs.SetInt(LevelProgressStore.OfflineKey, offlineBefore);
                PlayerPrefs.SetInt(LevelProgressStore.TutorialKey, tutorialBefore);
                PlayerPrefs.Save();
                Time.timeScale = 1f;
            }
        }

        private static float MeanHpRatio(IEnumerable<CalibrationSample> samples)
        {
            return samples.Average(sample => sample.MaxHp > 0 ? sample.Hp / (float)sample.MaxHp : 0f);
        }

        private static IEnumerator RunScriptedAttempt(int level, string styleName, int seed, CalibrationSample sample)
        {
            Time.timeScale = 1f;
            Time.maximumDeltaTime = 0.3333333f;
            Time.captureDeltaTime = 0.025f;
            LevelRunContext.Select(level);
            yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
            yield return null;
            yield return null;
            yield return WaitForApplicationReady();

            var spawner = FindActiveSceneComponent("WaveSpawner");
            Assert.That(spawner, Is.Not.Null, "BattleScene 必须有 WaveSpawner。");
            var autoType = spawner.GetType().Assembly.GetType("BattleAutoPlayer");
            Assert.That(spawner.GetType().GetProperty("ActiveDungeonLevel").GetValue(spawner), Is.EqualTo(level));
            Assert.That(autoType, Is.Not.Null);
            var host = new GameObject("BattleAutoPlayHost");
            var driver = host.AddComponent(autoType);
            var styleType = autoType.Assembly.GetType("BattleAutoPlayStyle");
            Assert.That(styleType, Is.Not.Null);
            // 校准按游戏帧推进。卡帧和弹反慢动作却等墙钟，会随机器速度改变随机调用顺序。
            // 这里只去掉演出的等待，仍走实际弹反、反击、耐力和受伤状态。
            var hitStop = FindActiveSceneComponent("HitStopController");
            Assert.That(hitStop, Is.Not.Null);
            foreach (var field in new[] { "lightHitStopDuration", "heavyHitStopDuration", "parryHitStopDuration" })
            {
                hitStop.GetType().GetField(field).SetValue(hitStop, 0f);
            }

            var playerState = FindActiveSceneComponent("PlayerStateMachine");
            Assert.That(playerState, Is.Not.Null);
            playerState.GetType().GetField("slowMoDuration").SetValue(playerState, 0f);
            UnityEngine.Random.InitState(seed);
            autoType.GetField("style").SetValue(driver, Enum.Parse(styleType, styleName));
            autoType.GetField("randomSeed").SetValue(driver, seed);
            autoType.GetField("playbackMultiplier").SetValue(driver, 1f);

            var finished = autoType.GetProperty("Finished");
            var deadline = Time.realtimeSinceStartup + 240f;
            while (!(bool)finished.GetValue(driver))
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    Assert.Fail($"第 {level} 关种子 {seed} 超过 240 秒仍未结束。\n" + ReadReport(autoType, driver));
                }

                yield return null;
            }

            sample.Victory = (bool)autoType.GetProperty("Victory").GetValue(driver)
                && !(bool)autoType.GetProperty("Stalled").GetValue(driver)
                && !(bool)autoType.GetProperty("PlayerDied").GetValue(driver)
                && (int)autoType.GetProperty("ErrorCount").GetValue(driver) == 0;
            sample.Stalled = (bool)autoType.GetProperty("Stalled").GetValue(driver);
            sample.Died = (bool)autoType.GetProperty("PlayerDied").GetValue(driver);
            sample.Hp = (int)autoType.GetProperty("RemainingHp").GetValue(driver);
            sample.MaxHp = (int)autoType.GetProperty("MaxHp").GetValue(driver);
            sample.GameSeconds = (float)autoType.GetProperty("ElapsedGameTime").GetValue(driver);
            Assert.That(autoType.GetProperty("ErrorCount").GetValue(driver), Is.Zero);
            Assert.That(!sample.Stalled && (sample.Victory ^ sample.Died), Is.True, ReadReport(autoType, driver));
            Debug.Log($"[校准] {level},{seed},{sample.Victory},{sample.GameSeconds:F1},{sample.Hp},{sample.MaxHp}");
        }

        private static void WriteCalibrationNotes(List<string> notes)
        {
            WriteNotes(notes, "normal-player-calibration.txt");
        }

        private static void WriteNotes(List<string> notes, string fileName)
        {
            try
            {
                var directory = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs");
                Directory.CreateDirectory(directory);
                File.WriteAllText(Path.Combine(directory, fileName), string.Join("\n", notes));
            }
            catch (Exception exception)
            {
                Debug.LogWarning("普通玩家校准摘要写入失败: " + exception.Message);
            }
        }

        private sealed class CalibrationSample
        {
            public int Level;
            public int Seed;
            public bool Victory;
            public bool Stalled;
            public bool Died;
            public int Hp;
            public int MaxHp;
            public float GameSeconds;
        }

        private static void WriteChapterNotes(List<string> notes)
        {
            try
            {
                var directory = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs");
                Directory.CreateDirectory(directory);
                var builder = new StringBuilder();
                for (var i = 0; i < notes.Count; i++)
                {
                    builder.AppendLine(notes[i]);
                }

                File.WriteAllText(Path.Combine(directory, "chapter-one-autoplay.txt"), builder.ToString());
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("章节自动游玩摘要写入失败: " + exception.Message);
            }
        }

        private void HandleLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
            {
                return;
            }

            if (_errors.Count < 30)
            {
                _errors.Add(type + ": " + condition);
            }
        }

        private static string ReadReport(System.Type autoType, Component driver)
        {
            return autoType.GetProperty("Report").GetValue(driver) as string ?? string.Empty;
        }

        private static IEnumerator WaitForApplicationReady()
        {
            for (var frame = 0; frame < 120; frame++)
            {
                var applicationObject = GameObject.Find("[GameApplication]");
                var application = applicationObject == null
                    ? null
                    : applicationObject.GetComponents<Component>()
                        .FirstOrDefault(component => component != null && component.GetType().Name == "GameApplication");
                var state = application?.GetType().GetProperty("State")?.GetValue(application)?.ToString();
                if (state == "Ready")
                {
                    yield break;
                }

                yield return null;
            }

            Assert.Fail("GameApplication 在 120 帧内没有进入 Ready。");
        }

        private static Component FindActiveSceneComponent(string typeName)
        {
            var scene = SceneManager.GetActiveScene();
            return Resources.FindObjectsOfTypeAll<Component>()
                .FirstOrDefault(component => component != null
                    && component.GetType().Name == typeName
                    && component.gameObject.scene == scene);
        }
    }
}
