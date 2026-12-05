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
        private const string CalibrationEnvironmentVariable = "GAME_CAMPAIGN_CALIBRATION";
        private readonly List<string> _errors = new List<string>();

        [UnityTest]
        [Timeout(1200000)]
        public IEnumerator PerfectAutoPlayClearsBothChapters()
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
                for (var level = 1; level <= 10; level++)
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

                Debug.Log("两章自动通关\n" + string.Join("\n", notes));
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
        public IEnumerator NormalPlayerCalibration_RunsBothChaptersAcrossSeeds()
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
            const string styleKey = "style_last_id";
            var hadStyle = PlayerPrefs.HasKey(styleKey);
            var styleBefore = PlayerPrefs.GetInt(styleKey, 1);
            var talentType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("TalentManager")).First(t => t != null);
            var talents = talentType.GetProperty("Instance").GetValue(null);
            var nodes = ((IEnumerable)talentType.GetField("AllTalents").GetValue(talents)).Cast<object>();
            var savedTalents = nodes.Select(node => $"talent_{node.GetType().GetField("id").GetValue(node)}")
                .Concat(new[] { "talent_points", "talent_spent", "style_offline_gold" })
                .ToDictionary(key => key, key => PlayerPrefs.HasKey(key) ? (int?)PlayerPrefs.GetInt(key) : null);
            LevelRunContext.ResetSelection();
            Time.timeScale = 1f;
            try
            {
                foreach (var key in savedTalents.Keys) PlayerPrefs.DeleteKey(key);
                talentType.GetMethod("ReloadSavedTalents").Invoke(talents, null);
                for (var level = 1; level <= 10; level++)
                {
                    var attempts = level == 2 ? 20 : 10;
                    for (var seed = 1; seed <= attempts; seed++)
                    {
                        var sample = new CalibrationSample { Level = level, Seed = seed };
                        yield return RunScriptedAttempt(level, "Normal", seed, sample);
                        samples.Add(sample);
                        notes.Add(
                            $"普通 第{level}关 种子{seed} {(sample.Victory ? "胜利" : "失败")} "
                            + $"游戏用时{sample.GameSeconds:F1}s 血量{sample.Hp}/{sample.MaxHp} "
                            + $"墙钟{sample.RealSeconds:F1}s 卡死{sample.Stalled} 阵亡{sample.Died} 错误{sample.Errors}");
                        WriteCalibrationNotes(notes);
                    }
                }

                for (var level = 1; level <= 10; level++)
                {
                    var group = samples.Where(sample => sample.Level == level).ToArray();
                    var winners = group.Where(sample => sample.Victory).ToArray();
                    notes.Add($"汇总 第{level}关 通过{winners.Length}/{group.Length} "
                        + $"全部平均{group.Average(s => s.GameSeconds):F1}s "
                        + $"胜利平均{winners.Select(s => s.GameSeconds).DefaultIfEmpty().Average():F1}s "
                        + $"平均剩余{group.Average(s => s.Hp):F1} HP（{MeanHpRatio(group):P1}）");
                }

                var limits = new[] { (1f, 1f), (0.90f, 1f), (0.70f, 0.90f), (0.60f, 0.80f), (0.35f, 0.50f),
                    (0.80f, 1f), (0.70f, 0.90f), (0.60f, 0.80f), (0.45f, 0.65f), (0.30f, 0.45f) };
                var failures = new List<string>();
                foreach (var group in samples.GroupBy(sample => sample.Level))
                {
                    var winners = group.Where(sample => sample.Victory).ToArray();
                    float rate = (float)winners.Length / group.Count();
                    var (minimum, maximum) = limits[group.Key - 1];
                    if (rate < minimum || rate > maximum) failures.Add($"第{group.Key}关通过率 {rate:P0} 不在 {minimum:P0}–{maximum:P0}");
                    if (group.Key <= 5 && (winners.Length == 0 || winners.Average(s => s.GameSeconds) is < 180f or > 240f))
                        failures.Add($"第{group.Key}关胜局平均用时不在 180–240 秒");
                }
                if (samples.Any(s => s.Stalled || s.Errors > 0 || !(s.Victory ^ s.Died))) failures.Add("存在卡死、错误或未正常结算的样本");
                Assert.That(failures, Is.Empty, string.Join("\n", failures));
            }
            finally
            {
                WriteCalibrationNotes(notes);
                UnityEngine.Random.state = randomBefore;
                Time.captureDeltaTime = captureBefore;
                Time.maximumDeltaTime = maximumBefore;
                if (hadStyle) PlayerPrefs.SetInt(styleKey, styleBefore);
                else PlayerPrefs.DeleteKey(styleKey);
                foreach (var (key, value) in savedTalents)
                {
                    if (value.HasValue) PlayerPrefs.SetInt(key, value.Value);
                    else PlayerPrefs.DeleteKey(key);
                }
                talentType.GetMethod("ReloadSavedTalents").Invoke(talents, null);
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
            PlayerPrefs.SetInt("style_last_id", 1); // 默认刃流派，不沿用上局毒流派探针。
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
            var startRealtime = Time.realtimeSinceStartup;
            var startGameTime = Time.time;
            var deadline = startRealtime + 240f;
            var gameDeadline = startGameTime + 600f;
            while (!(bool)finished.GetValue(driver))
            {
                if (Time.realtimeSinceStartup > deadline || Time.time > gameDeadline)
                {
                    sample.Stalled = true;
                    sample.Hp = (int)autoType.GetProperty("RemainingHp").GetValue(driver);
                    sample.MaxHp = (int)autoType.GetProperty("MaxHp").GetValue(driver);
                    sample.GameSeconds = Time.time - startGameTime;
                    sample.RealSeconds = Time.realtimeSinceStartup - startRealtime;
                    sample.Errors = (int)autoType.GetProperty("ErrorCount").GetValue(driver);
                    Debug.LogWarning($"第{level}关种子{seed}未结算，场上敌人数: "
                        + spawner.GetType().GetProperty("AliveEnemyCount").GetValue(spawner));
                    yield break;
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
            sample.Errors = (int)autoType.GetProperty("ErrorCount").GetValue(driver);
            sample.RealSeconds = (float)autoType.GetProperty("ElapsedRealtime").GetValue(driver);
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
            public float RealSeconds;
            public int Errors;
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

                File.WriteAllText(Path.Combine(directory, "campaign-perfect-autoplay.txt"), builder.ToString());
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
