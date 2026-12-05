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
                            cleared = true;
                            notes.Add($"第{level}关 用时{elapsed:F1}s 血量{hp}/{maxHp} 失败{failures}");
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
