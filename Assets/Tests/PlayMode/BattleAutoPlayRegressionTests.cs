using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
        [Timeout(720000)]
        public IEnumerator TenWaveAutoPlayClearsTheRunWithoutStallOrErrors()
        {
            _errors.Clear();
            Application.logMessageReceived += HandleLog;
            Time.timeScale = 1f;
            try
            {
                yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
                yield return null;
                yield return null;
                yield return WaitForApplicationReady();

                var spawner = FindActiveSceneComponent("WaveSpawner");
                Assert.That(spawner, Is.Not.Null, "BattleScene 必须有 WaveSpawner。");
                var autoType = spawner.GetType().Assembly.GetType("BattleAutoPlayer");
                Assert.That(autoType, Is.Not.Null, "BattleAutoPlayer 必须随客户端脚本编译。");
                var host = new GameObject("BattleAutoPlayHost");
                var driver = host.AddComponent(autoType);
                var finished = autoType.GetProperty("Finished");
                var deadline = Time.realtimeSinceStartup + 680f;
                while (!(bool)finished.GetValue(driver))
                {
                    if (Time.realtimeSinceStartup > deadline)
                    {
                        Assert.Fail("自动游玩超过 680 秒仍未结束。\n" + ReadReport(autoType, driver));
                    }

                    yield return null;
                }

                var report = ReadReport(autoType, driver);
                Debug.Log(report);
                Assert.That((bool)autoType.GetProperty("Stalled").GetValue(driver), Is.False, report);
                Assert.That((bool)autoType.GetProperty("PlayerDied").GetValue(driver), Is.False, report);
                Assert.That((bool)autoType.GetProperty("Victory").GetValue(driver), Is.True, report);
                Assert.That((int)autoType.GetProperty("ErrorCount").GetValue(driver), Is.EqualTo(0), report);
                Assert.That((bool)autoType.GetProperty("StyleRoundSucceeded").GetValue(driver), Is.True, report);
                Assert.That(_errors, Is.Empty, string.Join("\n", _errors.Take(12)));
            }
            finally
            {
                Application.logMessageReceived -= HandleLog;
                Time.timeScale = 1f;
                Time.maximumDeltaTime = 0.3333333f;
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
