using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class Chapter2AutoBattleTests
    {
        [UnityTest]
        [Timeout(480000)]
        public IEnumerator SwarmAndBellSoulAreWinnableWhileLosingHealth()
        {
            var lines = new List<string>();
            var swarmWins = 0;
            var swarmChallenged = 0;
            for (var trial = 1; trial <= 3; trial++)
            {
                var report = string.Empty;
                yield return RunTrial(false, 32f, trial, value => report = value);
                lines.Add(report.TrimEnd());
                if (report.Contains("胜利: True"))
                {
                    swarmWins++;
                }

                if (LostHealth(report))
                {
                    swarmChallenged++;
                }
            }

            var bossWins = 0;
            var bossChallenged = 0;
            for (var trial = 1; trial <= 2; trial++)
            {
                var report = string.Empty;
                yield return RunTrial(true, 48f, trial, value => report = value);
                lines.Add(report.TrimEnd());
                if (report.Contains("胜利: True"))
                {
                    bossWins++;
                }

                if (LostHealth(report))
                {
                    bossChallenged++;
                }
            }

            var summary = string.Join("\n---\n", lines);
            WriteSummary(summary);
            Assert.That(swarmWins, Is.EqualTo(3), "纸人群+墨僧胜率不足。\n" + summary);
            Assert.That(swarmChallenged, Is.GreaterThan(0), "纸人群+墨僧没有造成伤害。\n" + summary);
            Assert.That(bossWins, Is.EqualTo(2), "钟魂胜率不足。\n" + summary);
            Assert.That(bossChallenged, Is.GreaterThan(0), "钟魂没有造成伤害。\n" + summary);
        }

        private static IEnumerator RunTrial(
            bool boss,
            float stallSeconds,
            int trial,
            System.Action<string> completed)
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
            yield return null;
            yield return WaitUntilReady();
            var host = new GameObject("Chapter2AutoBattle");
            var driverType = FindRuntimeType("Chapter2AutoBattleDriver");
            var driver = host.AddComponent(driverType);
            driverType.GetField("playbackMultiplier").SetValue(driver, 4f);
            driverType.GetMethod("Begin").Invoke(driver, new object[] { boss, stallSeconds });
            yield return WaitUntil(
                () => (bool)driverType.GetProperty("Finished").GetValue(driver),
                boss ? 70f : 50f,
                "自动战斗没有结束。");
            var report = (string)driverType.GetProperty("Report").GetValue(driver);
            var label = (boss ? "钟魂" : "纸人群+墨僧") + " 第" + trial + "场";
            completed(label + "\n" + report);
            UnityEngine.Object.Destroy(host);
        }

        private static Type FindRuntimeType(string name)
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (var index = 0; index < assemblies.Length; index++)
            {
                var type = assemblies[index].GetType(name);
                if (type != null)
                {
                    return type;
                }
            }

            Assert.Fail("找不到运行时类型 " + name);
            return null;
        }

        private static bool LostHealth(string report)
        {
            var min = ReadInt(report, "最低 ");
            var start = ReadInt(report, "起始 ");
            return min >= 0 && start >= 0 && min < start;
        }

        private static int ReadInt(string report, string marker)
        {
            var index = report.LastIndexOf(marker, System.StringComparison.Ordinal);
            if (index < 0)
            {
                return -1;
            }

            index += marker.Length;
            var end = index;
            while (end < report.Length && char.IsDigit(report[end]))
            {
                end++;
            }

            return end > index && int.TryParse(report.Substring(index, end - index), out var value)
                ? value
                : -1;
        }

        private static void WriteSummary(string summary)
        {
            var directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "chapter2-evidence"));
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "autobattle-summary.txt"), summary, Encoding.UTF8);
        }

        private static IEnumerator WaitUntilReady()
        {
            for (var frame = 0; frame < 120; frame++)
            {
                var applicationHost = GameObject.Find("[GameApplication]");
                if (applicationHost != null)
                {
                    var components = applicationHost.GetComponents<Component>();
                    for (var index = 0; index < components.Length; index++)
                    {
                        var state = components[index].GetType().GetProperty("State")?.GetValue(components[index])?.ToString();
                        if (state == "Ready")
                        {
                            var scene = SceneManager.GetActiveScene();
                            var found = Resources.FindObjectsOfTypeAll<Component>();
                            for (var componentIndex = 0; componentIndex < found.Length; componentIndex++)
                            {
                                var component = found[componentIndex];
                                if (component != null
                                    && component.GetType().Name == "BattleTimeController"
                                    && component.gameObject.scene == scene)
                                {
                                    component.GetType().GetMethod("SetPlaybackMultiplier")
                                        ?.Invoke(component, new object[] { 1f });
                                }
                            }

                            yield break;
                        }
                    }
                }

                yield return null;
            }

            Assert.Fail("GameApplication 没有进入 Ready。");
        }

        private static IEnumerator WaitUntil(System.Func<bool> predicate, float seconds, string message)
        {
            var deadline = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (predicate())
                {
                    yield break;
                }

                yield return null;
            }

            Assert.Fail(message);
        }
    }
}
