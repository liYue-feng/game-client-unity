using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Gameplay;
using Game.Network;
using Game.Online;
using Game.Protocol;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class SequencedFrameTrackerContractTests
    {
        [Test]
        public void ContractBoundaryRejectsAnUnmatchedOutboundRequest()
        {
            var trackerType = typeof(RealBackendOnlineFlowTests).GetNestedType(
                "SequencedFrameTracker",
                BindingFlags.NonPublic);
            Assert.That(trackerType, Is.Not.Null);
            var tracker = (IDisposable)Activator.CreateInstance(trackerType);
            try
            {
                var observe = trackerType.GetMethod("Observe", BindingFlags.Instance | BindingFlags.NonPublic);
                var assertContract = trackerType.GetMethod("AssertContract", BindingFlags.Instance | BindingFlags.Public);
                Assert.That(observe, Is.Not.Null);
                Assert.That(assertContract, Is.Not.Null);
                observe.Invoke(tracker, new object[]
                {
                    NetworkFrameDirection.Outbound,
                    new byte[] { 10, 0, 0, 0, 0xEB, 0x03, 41, 0, 0, 0 }
                });
                observe.Invoke(tracker, new object[]
                {
                    NetworkFrameDirection.Inbound,
                    new byte[] { 10, 0, 0, 0, 0xEC, 0x03, 41, 0, 0, 0 }
                });
                observe.Invoke(tracker, new object[]
                {
                    NetworkFrameDirection.Outbound,
                    new byte[] { 10, 0, 0, 0, 0xEB, 0x03, 42, 0, 0, 0 }
                });

                var invocation = Assert.Throws<TargetInvocationException>(
                    () => assertContract.Invoke(tracker, new object[] { "unmatched" }));
                Assert.That(invocation.InnerException, Is.TypeOf<AssertionException>());
            }
            finally
            {
                tracker.Dispose();
            }
        }
    }

    public sealed class RealBackendOnlineFlowTests
    {
        private const string IntegrationEnvironmentVariable = "GAME_BACKEND_INTEGRATION";
        private const float MaxWaitSeconds = 15f;
        private const BindingFlags InstanceFlags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private RuntimeSettingsSnapshot _activeSettings;
        private OnlineSessionHost _onlineHost;

        [UnityTest]
        public IEnumerator OnlineApplication_LoginSaveAndReloadArchiveAgainstRealBackend()
        {
            RequireIntegrationOptIn();
            OnlineSessionHost host = null;
            Action archiveSavedHandler = null;
            Action archiveReloadedHandler = null;
            var archiveSaved = false;
            var archiveReloaded = false;
            PlayerArchive reloadedArchive = null;
            var expectedArchive = CreateExpectedArchive();
            var frameTracker = new SequencedFrameTracker();

            try
            {
                yield return StartOnlineSession("integration-client");
                host = _onlineHost;
                AssertNewOnlineSession(host);

                archiveSavedHandler = () => archiveSaved = true;
                archiveReloadedHandler = () =>
                {
                    archiveReloaded = true;
                    reloadedArchive = host.Archive;
                };
                host.ArchiveSaved += archiveSavedHandler;
                host.ArchiveReloaded += archiveReloadedHandler;

                // 显式保存合法选项，不依赖首次登录迁移恰好已写入默认流派。
                Assert.That(host.SaveArchive(new PlayerArchive { SchemaVersion = 2, LastStyleId = 1 }), Is.True);
                yield return WaitUntilRealtime(() => archiveSaved, "default style save acknowledgement");
                archiveSaved = false;
                var awards = expectedArchive.GetType().GetProperty("UnlockedAchievements")?.GetValue(expectedArchive) as IList;
                Assert.That(awards, Is.Not.Null);
                awards.Add("level_10");
                Assert.That(host.SaveArchive(expectedArchive), Is.True);
                yield return WaitUntilRealtime(() => archiveSaved, "archive save acknowledgement");
                Assert.That(host.ReloadArchive(), Is.True);
                yield return WaitUntilRealtime(() => archiveReloaded, "ArchiveReloaded response event");

                // SaveArchive accepts client-owned fields but must not mint server-owned rewards.
                expectedArchive.Gold = expectedArchive.Exp = 0;
                expectedArchive.BestScore = 0;
                expectedArchive.TotalKills = expectedArchive.TotalGames = 0;
                expectedArchive.HighestClearedDungeon = 0;
                // 天赋点与流派解锁也归服务端：新账号存档抬不高天赋点，只保留默认流派，
                // 未解锁的 LastStyleId 被丢弃，保留登录同步时记下的默认流派 1。
                expectedArchive.TalentPoints = 0;
                expectedArchive.LastStyleId = 1;
                ResetUnlockedStyles(expectedArchive, 1);
                Assert.That(ArchiveMatches(reloadedArchive, expectedArchive), Is.True,
                    $"reloaded archive: {reloadedArchive}");
                Assert.That(host.Progress.UnlockedAchievements, Is.Empty, "普通存档不能自行发放成就。");
                frameTracker.AssertContract("archive");
                Debug.Log("[REAL_BACKEND] ARCHIVE_ROUND_TRIP_OK");
            }
            finally
            {
                if (host != null)
                {
                    if (archiveSavedHandler != null)
                    {
                        host.ArchiveSaved -= archiveSavedHandler;
                    }

                    if (archiveReloadedHandler != null)
                    {
                        host.ArchiveReloaded -= archiveReloadedHandler;
                    }
                }

                frameTracker.Dispose();
                RestoreOfflineRuntime();
            }

            yield return FinishOfflineCleanup();
        }

        [UnityTest]
        public IEnumerator OnlineVictory_PersistsTwoRealWavesAndReloadsSameSession()
        {
            RequireIntegrationOptIn();
            const string AchievementPrefsKey = "ach_data";
            var hadAchievements = PlayerPrefs.HasKey(AchievementPrefsKey);
            var previousAchievements = PlayerPrefs.GetString(AchievementPrefsKey);
            OnlineSessionHost host = null;
            Action archiveSavedHandler = null;
            Action archiveReloadedHandler = null;
            var archiveSaveCount = 0;
            var archiveReloaded = false;
            var frameTracker = new SequencedFrameTracker();

            try
            {
                yield return StartOnlineSession("integration-battle-victory");
                host = _onlineHost;
                AssertNewOnlineSession(host);
                // 称号存在本机；新服务端账号本身不会清除旧测试留下的连击称号。
                var achievements = FindComponent(GameObject.Find("[AchievementManager]"), "AchievementManager");
                Invoke(achievements, "ResetAll");
                var client = NetworkClient.Instance;
                var uid = client.UID;
                var token = client.Token;
                archiveSavedHandler = () => archiveSaveCount++;
                host.ArchiveSaved += archiveSavedHandler;

                var startButton = FindActiveSceneButton("BtnStart");
                Assert.That(startButton.interactable, Is.True);
                startButton.onClick.Invoke();
                FindActiveSceneButton("StageNode_1").onClick.Invoke();
                var levelButton = FindActiveSceneButton("BtnEnterStage");
                Assert.That(levelButton.interactable, Is.True);
                levelButton.onClick.Invoke();
                yield return WaitForScene("BattleScene");
                yield return WaitForBattleRuntime();

                var setup = FindActiveSceneComponent("BattleSceneSetup");
                var spawner = FindActiveSceneComponent("WaveSpawner");
                var run = FindActiveSceneComponent("BattleRunController");
                var gameOver = FindActiveSceneComponent("GameOverUI");
                var resultProvider = (Func<CombatResultData>)GetField(run, "_resultDataProvider");
                SetField(run, "_resultDataProvider", new Func<CombatResultData>(() =>
                {
                    // 两波夹具保留真实胜利路径，注入等级与连击以同时验证两类成就。
                    var result = resultProvider();
                    result.playerLevel = 10;
                    result.maxCombo = 50;
                    return result;
                }));
                yield return ResetRunningWaves(spawner, setup);
                SetField(spawner, "waves", CreateTwoWaveConfiguration(spawner.GetType().Assembly));
                SetField(spawner, "waveDelay", 0f);
                Invoke(spawner, "StartWaves");

                yield return WaitForWaveAndAliveCount(spawner, 0, 1);
                var firstEnemy = GetOnlyAliveEnemy(spawner);
                Assert.That(firstEnemy.GetType().Name, Is.EqualTo("Grunt"));
                DamageToDeath(firstEnemy);

                yield return WaitForWaveAndAliveCount(spawner, 1, 1);
                var secondEnemy = GetOnlyAliveEnemy(spawner);
                Assert.That(secondEnemy.GetType().Name, Is.EqualTo("Archer"));
                var talent = FindComponent(GameObject.Find("[TalentManager]"), "TalentManager");
                var pointsBefore = (int)GetProperty(talent, "AvailablePoints");
                Assert.That(pointsBefore, Is.Zero, "新在线账号不能继承离线初始天赋点。");
                DamageToDeath(secondEnemy);

                var pendingObserved = false;
                yield return WaitForSavedSettlement(
                    gameOver,
                    () =>
                    {
                        pendingObserved = true;
                        Assert.That(GetProperty(talent, "AvailablePoints"), Is.EqualTo(pointsBefore),
                            "等待服务器结算时，客户端不得先加天赋点。");
                    },
                    "victory settlement");

                Assert.That(pendingObserved, Is.True,
                    "Victory must expose Pending before the backend save acknowledgement reaches the UI.");
                Assert.That(GetProperty(run, "State").ToString(), Is.EqualTo("Victory"));
                Assert.That(GetProperty(run, "Outcome").ToString(), Is.EqualTo("Victory"));
                Assert.That(archiveSaveCount, Is.EqualTo(1), "Victory must persist exactly one settlement archive.");
                AssertProgress(host.Progress, 10, 20, 200, 2, 1, 1);
                AssertSavedRewardUi(gameOver, 10, 20);
                Assert.That(host.Progress.UnlockedAchievements, Is.EqualTo(new[] { "level_10" }));
                Assert.That(host.Progress.TalentPoints, Is.EqualTo(pointsBefore + 5), "本局 2 点，服务端成就 3 点，连击仅称号。");
                Assert.That(GetProperty(talent, "AvailablePoints"), Is.EqualTo(pointsBefore + 5));
                var newAwardsText = FindDescendant(gameOver.transform, "AchievementReward").GetComponent<Text>().text;
                Assert.That(newAwardsText, Does.Contain("小有所成").And.Contain("连珠"));

                var menuButton = FindDescendant(gameOver.transform, "BtnMainMenu").GetComponent<Button>();
                Assert.That(menuButton.interactable, Is.True);
                menuButton.onClick.Invoke();
                yield return WaitForScene("MenuScene");

                archiveReloadedHandler = () => archiveReloaded = true;
                host.ArchiveReloaded += archiveReloadedHandler;
                Assert.That(host.ReloadArchive(), Is.True);
                yield return WaitUntilRealtime(() => archiveReloaded, "victory archive reload event");

                AssertProgress(host.Progress, 10, 20, 200, 2, 1, 1);
                Assert.That(host.Progress.SchemaVersion, Is.EqualTo(1));
                Assert.That(host.Progress.TalentPoints, Is.EqualTo(pointsBefore + 5));
                Assert.That(host.Progress.UnlockedAchievements, Is.EqualTo(new[] { "level_10" }));
                Assert.That(Invoke(achievements, "ClaimReward", "level_10"), Is.False);
                Assert.That(Invoke(achievements, "ClaimReward", "combo_50"), Is.False);
                Assert.That(GetProperty(talent, "AvailablePoints"), Is.EqualTo(pointsBefore + 5));
                FindActiveSceneButton("BtnAchievement").onClick.Invoke();
                var achievementUi = FindActiveSceneComponent("AchievementUI");
                var serverRow = FindDescendant(achievementUi.transform, "Ach_level_10");
                Assert.That(FindDescendant(serverRow.transform, "Status").GetComponent<Text>().text, Is.EqualTo("已到账"));
                var titleRow = FindDescendant(achievementUi.transform, "Ach_combo_50");
                var titleLabel = FindDescendant(titleRow.transform, "RewardText").GetComponent<Text>();
                Assert.That(titleLabel.text, Is.EqualTo("在线仅称号"));
                Assert.That(titleLabel.font.name, Is.EqualTo("MaShanZheng-Regular"));
                Assert.That(FindDescendant(titleRow.transform, "Status").GetComponent<Text>().text, Is.EqualTo("已达成"));
                Assert.That(titleRow.GetComponentsInChildren<Button>(true), Is.Empty);
                Assert.That(host.Progress.UnlockedStyles, Does.Contain(1));
                Assert.That(host.Progress.LastStyleId, Is.EqualTo(1));
                Assert.That(NetworkClient.Instance.UID, Is.EqualTo(uid));
                Assert.That(NetworkClient.Instance.Token, Is.EqualTo(token));
                frameTracker.AssertContract("victory");
                Debug.Log("[REAL_BACKEND] VICTORY_PERSISTENCE_OK");
            }
            finally
            {
                if (host != null)
                {
                    if (archiveSavedHandler != null)
                    {
                        host.ArchiveSaved -= archiveSavedHandler;
                    }

                    if (archiveReloadedHandler != null)
                    {
                        host.ArchiveReloaded -= archiveReloadedHandler;
                    }
                }

                frameTracker.Dispose();
                RestoreOfflineRuntime(() =>
                {
                    if (hadAchievements) PlayerPrefs.SetString(AchievementPrefsKey, previousAchievements);
                    else PlayerPrefs.DeleteKey(AchievementPrefsKey);
                    PlayerPrefs.Save();
                });
            }

            yield return FinishOfflineCleanup();
        }

        [UnityTest]
        public IEnumerator OnlineDefeat_PersistsOneLethalHurtboxSettlementWithoutVictoryProgress()
        {
            RequireIntegrationOptIn();
            OnlineSessionHost host = null;
            Action archiveSavedHandler = null;
            var archiveSaveCount = 0;
            var frameTracker = new SequencedFrameTracker();

            try
            {
                yield return StartOnlineSession("integration-battle-defeat");
                host = _onlineHost;
                AssertNewOnlineSession(host);
                archiveSavedHandler = () => archiveSaveCount++;
                host.ArchiveSaved += archiveSavedHandler;

                FindActiveSceneButton("BtnStart").onClick.Invoke();
                FindActiveSceneButton("StageNode_1").onClick.Invoke();
                FindActiveSceneButton("BtnEnterStage").onClick.Invoke();
                yield return WaitForScene("BattleScene");
                yield return WaitForBattleRuntime();

                var run = FindActiveSceneComponent("BattleRunController");
                var gameOver = FindActiveSceneComponent("GameOverUI");
                var playerHurtbox = FindComponent(GameObject.Find("Player"), "Hurtbox");
                Assert.That(playerHurtbox, Is.Not.Null);
                var hitResult = Invoke(
                    playerHurtbox,
                    "ReceiveHit",
                    new CombatHit(int.MaxValue, 0f, 0f, false));

                Assert.That(hitResult, Is.EqualTo(CombatHitResult.Damaged));
                Assert.That(GetProperty(gameOver, "SettlementState").ToString(), Is.EqualTo("Pending"));
                var pendingObserved = true;
                yield return WaitForSavedSettlement(
                    gameOver,
                    () => pendingObserved = true,
                    "defeat settlement");

                Assert.That(pendingObserved, Is.True);
                Assert.That(GetProperty(run, "State").ToString(), Is.EqualTo("Defeat"));
                Assert.That(GetProperty(run, "Outcome").ToString(), Is.EqualTo("Defeat"));
                Assert.That(archiveSaveCount, Is.EqualTo(1), "Defeat must persist exactly one settlement archive.");
                AssertProgress(host.Progress, 0, 0, 0, 0, 1, 0);
                AssertSavedRewardUi(gameOver, 0, 0);
                frameTracker.AssertContract("defeat");
                Debug.Log("[REAL_BACKEND] DEFEAT_SETTLEMENT_OK");
            }
            finally
            {
                if (host != null && archiveSavedHandler != null)
                {
                    host.ArchiveSaved -= archiveSavedHandler;
                }

                frameTracker.Dispose();
                RestoreOfflineRuntime();
            }

            yield return FinishOfflineCleanup();
        }

        [UnityTearDown]
        public IEnumerator RestoreOfflineAfterEachTest()
        {
            if (_activeSettings != null)
            {
                RestoreOfflineRuntime();
                yield return WaitForOfflineApplication();
                _activeSettings = null;
                _onlineHost = null;
            }

            Time.timeScale = 1f;
        }

        private IEnumerator StartOnlineSession(string identity)
        {
            Time.timeScale = 1f;
            var settings = Resources.Load("GameRuntimeSettings");
            Assert.That(settings, Is.Not.Null);
            var application = FindApplication();
            Assert.That(application, Is.Not.Null);
            _activeSettings = new RuntimeSettingsSnapshot(settings, application.GetType().Assembly);
            _activeSettings.ConfigureOnline(identity);

            ShutdownApplication(application);
            yield return null;
            InvokeEnsureApplication(_activeSettings.ApplicationAssembly);
            yield return WaitForApplicationTerminalState();

            application = FindApplication();
            Assert.That(GetApplicationProperty(application, "State")?.ToString(), Is.EqualTo("Ready"),
                $"Online GameApplication stopped at {GetApplicationProperty(application, "FailureStage")}: " +
                GetApplicationProperty(application, "FailureReason"));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("MenuScene"));
            _onlineHost = OnlineSessionHost.Instance;
            Assert.That(_onlineHost, Is.Not.Null);
            Assert.That(_onlineHost.State, Is.EqualTo(OnlineSessionState.Ready));
            Assert.That(NetworkClient.Instance.ConnectionState, Is.EqualTo(NetworkConnectionState.Ready));
        }

        private static void AssertNewOnlineSession(OnlineSessionHost host)
        {
            Assert.That(NetworkClient.Instance.UID, Is.Positive);
            Assert.That(NetworkClient.Instance.Token, Is.Not.Null.And.Not.Empty);
            Assert.That(host.Nickname, Is.Not.Null.And.Not.Empty);
            AssertProgress(host.Progress, 0, 0, 0, 0, 0, 0);
        }

        private static IEnumerator ResetRunningWaves(Component spawner, Component setup)
        {
            ((MonoBehaviour)spawner).StopAllCoroutines();
            foreach (var enemy in GetAliveEnemies(spawner))
            {
                DamageToDeath(enemy);
            }

            Assert.That((int)GetProperty(spawner, "AliveEnemyCount"), Is.Zero,
                "The scene-started wave must be retired before the integration waves begin.");
            yield return WaitForRealtimeDelay(0.7f);
            ((MonoBehaviour)spawner).StopAllCoroutines();
            SetField(setup, "_killCount", 0);
            SetField(setup, "_bossKills", 0);
            SetField(setup, "_startTime", Time.time);
        }

        private static Array CreateTwoWaveConfiguration(Assembly assembly)
        {
            var waveType = assembly.GetType("EnemySpawnGroup");
            var entryType = assembly.GetType("EnemySpawnEntry");
            Assert.That(waveType, Is.Not.Null);
            Assert.That(entryType, Is.Not.Null);
            var waves = Array.CreateInstance(waveType, 2);
            waves.SetValue(CreateWave(waveType, entryType, "grunt"), 0);
            waves.SetValue(CreateWave(waveType, entryType, "archer"), 1);
            return waves;
        }

        private static object CreateWave(Type waveType, Type entryType, string enemyType)
        {
            var wave = Activator.CreateInstance(waveType);
            var entry = Activator.CreateInstance(entryType);
            entryType.GetField("enemyType").SetValue(entry, enemyType);
            entryType.GetField("count").SetValue(entry, 1);
            var entries = Array.CreateInstance(entryType, 1);
            entries.SetValue(entry, 0);
            waveType.GetField("enemies").SetValue(wave, entries);
            waveType.GetField("spawnDelay").SetValue(wave, 0f);
            return wave;
        }

        private static IEnumerator WaitForWaveAndAliveCount(
            Component spawner,
            int expectedWave,
            int expectedAlive)
        {
            yield return WaitUntilRealtime(
                () => (int)GetProperty(spawner, "CurrentWaveIndex") == expectedWave &&
                      (int)GetProperty(spawner, "AliveEnemyCount") == expectedAlive,
                $"wave {expectedWave} alive count {expectedAlive}");
        }

        private static IEnumerator WaitForSavedSettlement(
            Component gameOver,
            Action pendingObserved,
            string description)
        {
            var deadline = Time.realtimeSinceStartup + MaxWaitSeconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                var state = GetProperty(gameOver, "SettlementState").ToString();
                if (state == "Pending")
                {
                    pendingObserved?.Invoke();
                }

                if (state == "Saved")
                {
                    yield break;
                }

                yield return null;
            }

            Assert.Fail(
                $"Timed out waiting for {description}. UI={GetProperty(gameOver, "SettlementState")}, " +
                $"Online={OnlineSessionHost.Instance?.State}, Failure={OnlineSessionHost.Instance?.FailureReason}.");
        }

        private static void AssertProgress(
            PlayerProgressState progress,
            int gold,
            int experience,
            long bestScore,
            long totalKills,
            long totalGames,
            int highestClearedDungeon)
        {
            Assert.That(progress.Gold, Is.EqualTo(gold));
            Assert.That(progress.Exp, Is.EqualTo(experience));
            Assert.That(progress.BestScore, Is.EqualTo(bestScore));
            Assert.That(progress.TotalKills, Is.EqualTo(totalKills));
            Assert.That(progress.TotalGames, Is.EqualTo(totalGames));
            Assert.That(progress.HighestClearedDungeon, Is.EqualTo(highestClearedDungeon));
        }



        private static void AssertSavedRewardUi(Component gameOver, int gold, int experience)
        {
            Assert.That(GetProperty(gameOver, "SettlementState").ToString(), Is.EqualTo("Saved"));
            Assert.That(
                FindDescendant(gameOver.transform, "Reward").GetComponent<Text>().text,
                Is.EqualTo($"\u91d1\u5e01 {gold}  \u7ecf\u9a8c {experience}"));
            Assert.That(FindDescendant(gameOver.transform, "BtnRestart").GetComponent<Button>().interactable, Is.True);
            Assert.That(FindDescendant(gameOver.transform, "BtnMainMenu").GetComponent<Button>().interactable, Is.True);
            Assert.That(FindDescendant(gameOver.transform, "BtnRetry").activeSelf, Is.False);
        }

        private static List<Component> GetAliveEnemies(Component spawner)
        {
            return ((IEnumerable)GetField(spawner, "_aliveEnemies"))
                .Cast<GameObject>()
                .Where(enemy => enemy != null)
                .Select(enemy => enemy.GetComponents<Component>()
                    .FirstOrDefault(component => IsEnemyType(component?.GetType())))
                .Where(enemy => enemy != null && !(bool)GetProperty(enemy, "IsDead"))
                .ToList();
        }

        private static Component GetOnlyAliveEnemy(Component spawner)
        {
            var alive = GetAliveEnemies(spawner);
            Assert.That(alive, Has.Count.EqualTo(1));
            return alive.Single();
        }

        private static void DamageToDeath(Component enemy)
        {
            ((Behaviour)enemy).enabled = false;
            var body = enemy.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.velocity = Vector2.zero;
                body.angularVelocity = 0f;
            }

            Invoke(enemy, "TakeDamage", int.MaxValue, 0f, 0f);
            Assert.That((bool)GetProperty(enemy, "IsDead"), Is.True);
        }

        private static bool IsEnemyType(Type type)
        {
            for (var current = type; current != null; current = current.BaseType)
            {
                if (current.Name == "EnemyBase")
                {
                    return true;
                }
            }

            return false;
        }

        private static PlayerArchive CreateExpectedArchive()
        {
            var archive = new PlayerArchive
            {
                SchemaVersion = 2,
                Gold = 7,
                Exp = 11,
                BestScore = 123,
                TotalKills = 17,
                TotalGames = 3,
                HighestClearedDungeon = 4,
                TalentPoints = 5,
                LastStyleId = 3
            };
            AddUnlockedStyles(archive, 1, 3);
            return archive;
        }

        private static bool ArchiveMatches(PlayerArchive actual, PlayerArchive expected)
        {
            return actual != null &&
                   actual.SchemaVersion == expected.SchemaVersion &&
                   actual.Gold == expected.Gold &&
                   actual.Exp == expected.Exp &&
                   actual.BestScore == expected.BestScore &&
                   actual.TotalKills == expected.TotalKills &&
                   actual.TotalGames == expected.TotalGames &&
                   actual.HighestClearedDungeon == expected.HighestClearedDungeon &&
                   actual.TalentPoints == expected.TalentPoints &&
                   actual.LastStyleId == expected.LastStyleId &&
                   ArchiveUnlockedStylesMatch(actual, expected);
        }

        private static void AddUnlockedStyles(PlayerArchive archive, params int[] styles)
        {
            var values = archive.GetType().GetProperty("UnlockedStyles")?.GetValue(archive) as IList;
            Assert.That(values, Is.Not.Null, "PlayerArchive.UnlockedStyles must remain a generated repeated field.");
            foreach (var style in styles)
            {
                values.Add(style);
            }
        }

        private static void ResetUnlockedStyles(PlayerArchive archive, params int[] styles)
        {
            var values = archive.GetType().GetProperty("UnlockedStyles")?.GetValue(archive) as IList;
            Assert.That(values, Is.Not.Null, "PlayerArchive.UnlockedStyles must remain a generated repeated field.");
            values.Clear();
            AddUnlockedStyles(archive, styles);
        }

        private static bool ArchiveUnlockedStylesMatch(PlayerArchive actual, PlayerArchive expected)
        {
            var actualStyles = actual.GetType().GetProperty("UnlockedStyles")?.GetValue(actual) as IList;
            var expectedStyles = expected.GetType().GetProperty("UnlockedStyles")?.GetValue(expected) as IList;
            return actualStyles != null &&
                   expectedStyles != null &&
                   actualStyles.Cast<int>().SequenceEqual(expectedStyles.Cast<int>());
        }

        private void RestoreOfflineRuntime(Action afterShutdown = null)
        {
            Time.timeScale = 1f;
            if (_activeSettings == null || _activeSettings.Restored)
            {
                return;
            }

            _activeSettings.Restore();
            ShutdownApplication(FindApplication());
            afterShutdown?.Invoke();
            InvokeEnsureApplication(_activeSettings.ApplicationAssembly);
        }

        private IEnumerator FinishOfflineCleanup()
        {
            yield return WaitForOfflineApplication();
            _activeSettings = null;
            _onlineHost = null;
        }

        private static void RequireIntegrationOptIn()
        {
            if (!string.Equals(
                    Environment.GetEnvironmentVariable(IntegrationEnvironmentVariable),
                    "1",
                    StringComparison.Ordinal))
            {
                Assert.Ignore($"Set {IntegrationEnvironmentVariable}=1 to run the real backend integration test.");
            }
        }

        private static IEnumerator WaitForApplicationTerminalState()
        {
            yield return WaitUntilRealtime(
                () =>
                {
                    var state = GetApplicationProperty(FindApplication(), "State")?.ToString();
                    return state == "Ready" || state == "Failed";
                },
                "GameApplication Ready or Failed");
        }

        private static IEnumerator WaitForBattleRuntime()
        {
            yield return WaitUntilRealtime(
                () => SceneManager.GetActiveScene().name == "BattleScene" &&
                      FindActiveSceneComponentOrNull("BattleRunController") != null &&
                      FindActiveSceneComponentOrNull("GameOverUI") != null,
                "BattleScene runtime");
        }

        private static IEnumerator WaitForScene(string sceneName)
        {
            yield return WaitUntilRealtime(
                () => SceneManager.GetActiveScene().name == sceneName,
                $"scene {sceneName}");
        }

        private static IEnumerator WaitForOfflineApplication()
        {
            yield return WaitUntilRealtime(
                () => SceneManager.GetActiveScene().name == "BattleScene" &&
                      GetApplicationProperty(FindApplication(), "State")?.ToString() == "Ready",
                "offline BattleScene Ready cleanup");
        }

        private static IEnumerator WaitForRealtimeDelay(float seconds)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
        }

        private static IEnumerator WaitUntilRealtime(Func<bool> predicate, string description)
        {
            var deadline = Time.realtimeSinceStartup + MaxWaitSeconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (predicate())
                {
                    yield break;
                }

                yield return null;
            }

            Assert.Fail(
                $"Timed out waiting for {description}. Application={GetApplicationProperty(FindApplication(), "State")}, " +
                $"Online={OnlineSessionHost.Instance?.State}, Scene={SceneManager.GetActiveScene().name}.");
        }

        private static Component FindActiveSceneComponent(string typeName)
        {
            var component = FindActiveSceneComponentOrNull(typeName);
            Assert.That(component, Is.Not.Null, $"Expected one active-scene {typeName}.");
            return component;
        }

        private static Component FindActiveSceneComponentOrNull(string typeName)
        {
            var activeScene = SceneManager.GetActiveScene();
            return Resources.FindObjectsOfTypeAll<Component>()
                .SingleOrDefault(component => component != null &&
                                              component.GetType().Name == typeName &&
                                              component.gameObject.scene == activeScene);
        }

        private static Button FindActiveSceneButton(string objectName)
        {
            var activeScene = SceneManager.GetActiveScene();
            var matches = Resources.FindObjectsOfTypeAll<Button>()
                .Where(button => button != null &&
                                 button.name == objectName &&
                                 button.gameObject.scene == activeScene)
                .ToArray();
            Assert.That(matches, Has.Length.EqualTo(1), $"Expected exactly one active-scene {objectName}.");
            return matches.Single();
        }

        private static GameObject FindDescendant(Transform root, string objectName)
        {
            var match = root.GetComponentsInChildren<Transform>(true)
                .SingleOrDefault(candidate => candidate.name == objectName);
            Assert.That(match, Is.Not.Null, $"Expected {objectName} below {root.name}.");
            return match.gameObject;
        }

        private static object GetField(Component component, string fieldName)
        {
            var field = component.GetType().GetField(fieldName, InstanceFlags);
            Assert.That(field, Is.Not.Null, $"Expected field {component.GetType().Name}.{fieldName}.");
            return field.GetValue(component);
        }

        private static object GetProperty(Component component, string propertyName)
        {
            var property = component.GetType().GetProperty(propertyName, InstanceFlags);
            Assert.That(property, Is.Not.Null, $"Expected property {component.GetType().Name}.{propertyName}.");
            return property.GetValue(component);
        }

        private static object Invoke(Component component, string methodName, params object[] arguments)
        {
            var methods = component.GetType().GetMethods(InstanceFlags)
                .Where(method => method.Name == methodName &&
                                 method.GetParameters().Length == arguments.Length)
                .Where(method => method.GetParameters()
                    .Select(parameter => parameter.ParameterType)
                    .Zip(arguments, (parameterType, argument) =>
                        argument == null || parameterType.IsInstanceOfType(argument))
                    .All(matches => matches))
                .ToArray();
            Assert.That(methods, Has.Length.EqualTo(1),
                $"Expected one compatible {component.GetType().Name}.{methodName} overload.");
            return methods.Single().Invoke(component, arguments);
        }

        private static Component FindComponent(GameObject owner, string typeName)
        {
            return owner?.GetComponents<Component>()
                .FirstOrDefault(component => component != null && component.GetType().Name == typeName);
        }

        private static void SetField(Component component, string fieldName, object value)
        {
            var field = component.GetType().GetField(fieldName, InstanceFlags);
            Assert.That(field, Is.Not.Null, $"Expected field {component.GetType().Name}.{fieldName}.");
            field.SetValue(component, value);
        }

        private static Component FindApplication()
        {
            var applicationObject = GameObject.Find("[GameApplication]");
            return applicationObject == null
                ? null
                : applicationObject.GetComponents<Component>()
                    .FirstOrDefault(component => component != null && component.GetType().Name == "GameApplication");
        }

        private static object GetApplicationProperty(Component application, string propertyName)
        {
            return application?.GetType()
                .GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public)
                ?.GetValue(application);
        }

        private static void ShutdownApplication(Component application)
        {
            application?.GetType()
                .GetMethod("Shutdown", BindingFlags.Instance | BindingFlags.Public)
                ?.Invoke(application, null);
        }

        private static void InvokeEnsureApplication(Assembly applicationAssembly)
        {
            applicationAssembly.GetType("Game.RuntimeBootstrap")
                ?.GetMethod("EnsureApplication", BindingFlags.Static | BindingFlags.NonPublic)
                ?.Invoke(null, null);
        }

        private sealed class RuntimeSettingsSnapshot
        {
            private readonly UnityEngine.Object _settings;
            private readonly FieldInfo _runtimeMode;
            private readonly FieldInfo _onlineScene;
            private readonly FieldInfo _serverUrl;
            private readonly FieldInfo _identity;
            private readonly FieldInfo _timeout;
            private readonly object _originalRuntimeMode;
            private readonly object _originalOnlineScene;
            private readonly object _originalServerUrl;
            private readonly object _originalIdentity;
            private readonly object _originalTimeout;

            public RuntimeSettingsSnapshot(UnityEngine.Object settings, Assembly applicationAssembly)
            {
                _settings = settings;
                ApplicationAssembly = applicationAssembly;
                _runtimeMode = FindField(settings, "_runtimeMode");
                _onlineScene = FindField(settings, "_onlineStartupSceneName");
                _serverUrl = FindField(settings, "_serverUrl");
                _identity = FindField(settings, "_editorLoginIdentity");
                _timeout = FindField(settings, "_onlineSessionTimeoutSeconds");
                _originalRuntimeMode = _runtimeMode.GetValue(settings);
                _originalOnlineScene = _onlineScene.GetValue(settings);
                _originalServerUrl = _serverUrl.GetValue(settings);
                _originalIdentity = _identity.GetValue(settings);
                _originalTimeout = _timeout.GetValue(settings);
            }

            public Assembly ApplicationAssembly { get; }
            public bool Restored { get; private set; }

            public void ConfigureOnline(string identity)
            {
                _runtimeMode.SetValue(_settings, Enum.Parse(_runtimeMode.FieldType, "Online"));
                _onlineScene.SetValue(_settings, "MenuScene");
                _serverUrl.SetValue(_settings, "ws://127.0.0.1:8080/ws");
                _identity.SetValue(_settings, identity);
                _timeout.SetValue(_settings, 10f);
            }

            public void Restore()
            {
                _runtimeMode.SetValue(_settings, _originalRuntimeMode);
                _onlineScene.SetValue(_settings, _originalOnlineScene);
                _serverUrl.SetValue(_settings, _originalServerUrl);
                _identity.SetValue(_settings, _originalIdentity);
                _timeout.SetValue(_settings, _originalTimeout);
                Restored = true;
            }

            private static FieldInfo FindField(UnityEngine.Object target, string fieldName)
            {
                var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(field, Is.Not.Null, $"Expected serialized field {fieldName}.");
                return field;
            }
        }

        private sealed class SequencedFrameTracker : IDisposable
        {
            private readonly object _gate = new object();
            private readonly HashSet<uint> _outstanding = new HashSet<uint>();
            private readonly List<string> _errors = new List<string>();
            private readonly IDisposable _subscription;
            private int _outboundCount;
            private int _responseCount;
            private int _pushCount;

            public SequencedFrameTracker()
            {
                _subscription = NetworkFrameDiagnostics.Observe(Observe);
            }

            private void Observe(NetworkFrameDirection direction, byte[] frame)
            {
                if (!Codec.TryDecode(frame, out var msgId, out var seq, out _))
                {
                    lock (_gate)
                    {
                        _errors.Add($"{direction} frame could not be decoded.");
                    }
                    return;
                }

                lock (_gate)
                {
                    if (direction == NetworkFrameDirection.Outbound)
                    {
                        _outboundCount++;
                        if (seq == 0)
                        {
                            _errors.Add($"Outbound ordinary request {msgId} used seq=0.");
                        }
                        else if (!_outstanding.Add(seq))
                        {
                            _errors.Add($"Outbound request reused outstanding seq={seq}.");
                        }
                        return;
                    }

                    if (seq == 0)
                    {
                        _pushCount++;
                        if (msgId != MsgID.PayResultNotify && msgId != MsgID.GMCommandResp)
                        {
                            _errors.Add($"Inbound seq=0 frame {msgId} is not an intentional push message.");
                        }
                        return;
                    }

                    _responseCount++;
                    if (!_outstanding.Remove(seq))
                    {
                        _errors.Add($"Inbound response {msgId} used unknown or already completed seq={seq}.");
                    }
                }
            }

            public void AssertContract(string flow)
            {
                lock (_gate)
                {
                    Assert.That(_errors, Is.Empty, string.Join(" | ", _errors));
                    Assert.That(_outboundCount, Is.GreaterThan(0));
                    Assert.That(_responseCount, Is.GreaterThan(0));
                    Assert.That(_outstanding, Is.Empty, "Every observed outbound request must complete.");
                    Assert.That(_outboundCount, Is.EqualTo(_responseCount),
                        "Observed outbound request and inbound response counts must match.");
                    Debug.Log(
                        $"[REAL_BACKEND] SEQUENCED_FRAMES_OK flow={flow} outbound={_outboundCount} " +
                        $"responses={_responseCount} pushes={_pushCount}");
                }
            }

            public void Dispose()
            {
                _subscription.Dispose();
            }
        }
    }
}
