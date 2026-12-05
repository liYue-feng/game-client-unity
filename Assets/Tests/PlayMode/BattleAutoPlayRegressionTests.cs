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
        private const string CalibrationLevelsEnvironmentVariable = "GAME_CAMPAIGN_CALIBRATION_LEVELS";
        private const string TempleStallEnvironmentVariable = "GAME_TEMPLE_STALL_PROBE";
        private readonly List<string> _errors = new List<string>();

        [UnityTest]
        public IEnumerator NormalPlayer_AttacksWhenTwoNearbyTargetsAlternateAsNearest()
        {
            var maximumBefore = Time.maximumDeltaTime;
            var captureBefore = Time.captureDeltaTime;
            GameObject host = null;
            try
            {
                LevelRunContext.Select(8);
                yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
                yield return null;
                yield return WaitForApplicationReady();
                var spawner = FindActiveSceneComponent("WaveSpawner");
                ((MonoBehaviour)spawner).StopAllCoroutines();
                var assembly = spawner.GetType().Assembly;
                var player = GameObject.FindGameObjectWithTag("Player");
                var playerBody = player.GetComponent<Rigidbody2D>();
                playerBody.simulated = false;
                var enemyBase = assembly.GetType("EnemyBase");
                foreach (Component existing in UnityEngine.Object.FindObjectsOfType(enemyBase))
                    existing.gameObject.SetActive(false);

                var spawn = spawner.GetType().GetMethod("SpawnEnemyAt",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var entry = Activator.CreateInstance(assembly.GetType("EnemySpawnEntry"));
                entry.GetType().GetField("enemyType").SetValue(entry, "paper_doll");
                var origin = player.transform.position;
                spawn.Invoke(spawner, new object[] { entry, origin + Vector3.left * 0.49f });
                spawn.Invoke(spawner, new object[] { entry, origin + Vector3.right * 0.51f });
                var enemies = UnityEngine.Object.FindObjectsOfType(enemyBase).Cast<Component>()
                    .OrderBy(c => c.transform.position.x).ToArray();
                Assert.That(enemies.Length, Is.EqualTo(2));
                foreach (var enemy in enemies)
                {
                    enemy.GetComponent<Rigidbody2D>().simulated = false;
                    ((Behaviour)enemy).enabled = false;
                }

                var autoType = assembly.GetType("BattleAutoPlayer");
                host = new GameObject("TargetChoiceProbe");
                var driver = host.AddComponent(autoType);
                autoType.GetField("style").SetValue(driver, Enum.Parse(assembly.GetType("BattleAutoPlayStyle"), "Normal"));
                autoType.GetField("playbackMultiplier").SetValue(driver, 1f);
                Time.captureDeltaTime = 0.025f;
                var input = FindActiveSceneComponent("InputMediator");
                var attack = input.GetType().GetProperty("AttackPressed");
                var direction = 1f;
                var until = Time.time + 1.5f;
                var didAttack = false;
                while (Time.time < until && !didAttack)
                {
                    enemies[0].transform.position = origin + Vector3.left * (0.50f + direction * 0.01f);
                    enemies[1].transform.position = origin + Vector3.right * (0.50f - direction * 0.01f);
                    yield return null;
                    didAttack = (bool)attack.GetValue(input);
                    direction = -direction;
                }
                Assert.That(didAttack, Is.True,
                    "两只静止纸人交替处于玩家左右 0.49/0.51 的近身距离，不能无限重置反应计时。");
            }
            finally
            {
                if (host != null) UnityEngine.Object.Destroy(host);
                LevelRunContext.ResetSelection();
                Time.captureDeltaTime = captureBefore;
                Time.maximumDeltaTime = maximumBefore;
            }
        }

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

            var selection = Environment.GetEnvironmentVariable(CalibrationLevelsEnvironmentVariable);
            var levels = string.IsNullOrWhiteSpace(selection)
                ? Enumerable.Range(1, 10).ToArray()
                : selection.Split(',').Select(value => int.Parse(value.Trim(), System.Globalization.CultureInfo.InvariantCulture))
                    .Distinct().OrderBy(level => level).ToArray();
            Assert.That(levels.All(level => level >= 1 && level <= 10), Is.True, CalibrationLevelsEnvironmentVariable);
            yield return RunNormalCalibration(false, levels);
        }

        [UnityTest]
        [Timeout(90000)]
        public IEnumerator NormalPlayer_TempleAmbushSeedsSettle()
        {
            if (Environment.GetEnvironmentVariable(TempleStallEnvironmentVariable) != "1")
            {
                Assert.Ignore("寺道卡局诊断须设置 " + TempleStallEnvironmentVariable + "=1 后单独运行。");
            }

            yield return RunNormalCalibration(true, new[] { 8 });
        }

        private static IEnumerator RunNormalCalibration(bool templeProbe, int[] levels)
        {
            var outputFile = templeProbe ? "temple-stall-probe.txt" : levels.Length == 10
                ? "normal-player-calibration.txt" : $"normal-player-calibration-{string.Join("-", levels)}.txt";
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
                foreach (var level in levels)
                {
                    var lastSeed = templeProbe ? 5 : level == 2 ? 20 : 10;
                    for (var seed = templeProbe ? 4 : 1; seed <= lastSeed; seed++)
                    {
                        var sample = new CalibrationSample { Level = level, Seed = seed };
                        yield return RunScriptedAttempt(level, "Normal", seed, sample, templeProbe);
                        samples.Add(sample);
                        notes.Add(
                            $"普通 第{level}关 种子{seed} {(sample.Victory ? "胜利" : "失败")} "
                            + $"游戏用时{sample.GameSeconds:F1}s 血量{sample.Hp}/{sample.MaxHp} "
                            + $"墙钟{sample.RealSeconds:F1}s 卡死{sample.Stalled} 阵亡{sample.Died} 错误{sample.Errors}");
                        WriteNotes(notes, outputFile);
                    }
                }

                if (templeProbe)
                {
                    Assert.That(samples.All(s => !s.Stalled && s.Errors == 0 && (s.Victory ^ s.Died)), Is.True,
                        string.Join("\n", notes));
                    yield break;
                }

                foreach (var level in levels)
                {
                    var group = samples.Where(sample => sample.Level == level).ToArray();
                    Assert.That(group.Length, Is.EqualTo(level == 2 ? 20 : 10), $"第 {level} 关样本数");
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
                WriteNotes(notes, outputFile);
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

        private static IEnumerator RunScriptedAttempt(int level, string styleName, int seed, CalibrationSample sample, bool trace)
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
            var nextTrace = startGameTime + 30f;
            while (!(bool)finished.GetValue(driver))
            {
                if (trace && Time.time >= nextTrace)
                {
                    Debug.Log($"[寺道探针 {seed}] {Time.time - startGameTime:F1}s " + DescribeBattle(spawner, playerState));
                    nextTrace += 30f;
                }
                if (Time.realtimeSinceStartup > deadline || Time.time > gameDeadline)
                {
                    sample.Stalled = true;
                    sample.Hp = (int)autoType.GetProperty("RemainingHp").GetValue(driver);
                    sample.MaxHp = (int)autoType.GetProperty("MaxHp").GetValue(driver);
                    sample.GameSeconds = Time.time - startGameTime;
                    sample.RealSeconds = Time.realtimeSinceStartup - startRealtime;
                    sample.Errors = (int)autoType.GetProperty("ErrorCount").GetValue(driver);
                    Debug.LogWarning($"第{level}关种子{seed}未结算: " + DescribeBattle(spawner, playerState));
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

        private static string DescribeBattle(Component spawner, Component playerState)
        {
            var player = playerState.gameObject;
            var input = player.GetComponents<Component>().First(c => c.GetType().Name == "InputMediator");
            var stats = player.GetComponents<Component>().First(c => c.GetType().Name == "CharacterStats");
            var controller = player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerController");
            var enemyBase = spawner.GetType().Assembly.GetType("EnemyBase");
            var enemies = UnityEngine.Object.FindObjectsOfType(enemyBase).Cast<Component>()
                .OrderBy(c => Vector2.Distance(c.transform.position, player.transform.position))
                .Select(c => $"{c.GetType().Name}@{c.transform.position:F2} 状态{c.GetType().GetProperty("CurrentState").GetValue(c)}"
                    + $" 血{enemyBase.GetField("hp").GetValue(c)} 格挡{c.GetType().GetProperty("BlockFeedbackCount")?.GetValue(c)}");
            return $"波{spawner.GetType().GetProperty("CurrentWaveIndex").GetValue(spawner)} "
                + $"场上{spawner.GetType().GetProperty("AliveEnemyCount").GetValue(spawner)} "
                + $"玩家@{player.transform.position:F2} 速{player.GetComponent<Rigidbody2D>().velocity:F2} "
                + $"状态{playerState.GetType().GetProperty("CurrentState").GetValue(playerState)} "
                + $"朝向{controller.GetType().GetProperty("FacingDirection").GetValue(controller)} "
                + $"耐力{stats.GetType().GetField("currentStamina").GetValue(stats)} "
                + $"走{input.GetType().GetProperty("MoveInput").GetValue(input)} "
                + $"攻{input.GetType().GetProperty("AttackPressed").GetValue(input)} "
                + $"重{input.GetType().GetProperty("HeavyAttackPressed").GetValue(input)}: {string.Join("; ", enemies)}";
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
