using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class Chapter2VisualEvidenceTests
    {
        private const int Width = 960;
        private const int Height = 540;
        private const BindingFlags Instance =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Static =
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator CaptureChapterTwoEnemyFrames()
        {
            yield return LoadBattleScene();
            SilenceChapterOneWaves();
            yield return null;
            var player = GameObject.FindGameObjectWithTag("Player");
            Freeze(player);
            var focus = player.transform.position;

            var papers = new Component[6];
            var offsets = new[] { -2.05f, -1.35f, -0.7f, 0.75f, 1.4f, 2.1f };
            for (var index = 0; index < offsets.Length; index++)
            {
                papers[index] = Spawn("paper_doll", focus + new Vector3(offsets[index], 0f, 0f));
            }

            yield return null;
            for (var index = 0; index < papers.Length; index++)
            {
                Hold(papers[index], focus + new Vector3(offsets[index], 0f, 0f));
            }

            SpawnHazard(
                focus + new Vector3(1.4f, 0.15f, 0f),
                Chapter2AttackPlans.PaperDollInkBurst(Chapter2EnemyBalance.InkBurstDamage));
            yield return null;
            yield return new WaitForSeconds(0.08f);
            var swarmPath = EvidencePath("paper-swarm.png");
            AssertDarkPixels(Capture(focus, swarmPath), swarmPath);

            ClearActors();
            yield return null;
            var monk = Spawn("ink_monk", focus + new Vector3(0.9f, 0f, 0f));
            yield return null;
            Hold(monk, focus + new Vector3(0.9f, 0f, 0f));
            Invoke(monk, "FacePlayer");
            Invoke(monk, "HoldBlockPresentation");
            var monkPath = EvidencePath("ink-monk-block.png");
            AssertDarkPixels(Capture(focus, monkPath), monkPath);

            ClearActors();
            yield return null;
            var bell = Spawn("bell_soul", focus + new Vector3(1.55f, 0f, 0f));
            yield return null;
            bell.transform.position = focus + new Vector3(1.55f, 0f, 0f);
            Invoke(bell, "ForceNextAttack", "bell_wave");
            Assert.That((bool)Invoke(bell, "TryStartPreparedAttack"), Is.True);
            yield return null;
            yield return new WaitForSeconds(0.12f);
            var phaseOnePath = EvidencePath("bell-soul-phase1.png");
            AssertDarkPixels(Capture(focus, phaseOnePath), phaseOnePath);

            Invoke(bell, "CancelCombatActions");
            yield return null;
            var maxHp = (int)GetField(bell, "maxHp");
            SetField(bell, "hp", maxHp / 2 - 1);
            Invoke(bell, "RefreshPhaseFromHealth");
            Assert.That((int)GetProperty(bell, "CurrentPhase"), Is.EqualTo(2));
            bell.transform.position = focus + new Vector3(1.35f, 0f, 0f);
            Invoke(bell, "ForceNextAttack", "bell_rain");
            Assert.That((bool)Invoke(bell, "TryStartPreparedAttack"), Is.True);
            yield return null;
            yield return new WaitForSeconds(0.12f);
            var phaseTwoPath = EvidencePath("bell-soul-phase2.png");
            AssertDarkPixels(Capture(focus, phaseTwoPath), phaseTwoPath);
        }

        private static int Capture(Vector3 focus, string path)
        {
            var camera = Camera.main;
            Assert.That(camera, Is.Not.Null, "战斗场景没有主相机。");
            var originalPosition = camera.transform.position;
            var originalSize = camera.orthographicSize;
            var originalTarget = camera.targetTexture;
            var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>();
            var canvasEnabled = new bool[canvases.Length];
            RenderTexture target = null;
            Texture2D texture = null;
            var previousActive = RenderTexture.active;
            try
            {
                for (var index = 0; index < canvases.Length; index++)
                {
                    canvasEnabled[index] = canvases[index].enabled;
                    canvases[index].enabled = false;
                }

                camera.orthographic = true;
                camera.orthographicSize = 1.55f;
                camera.transform.position = new Vector3(focus.x, focus.y + 0.28f, originalPosition.z);
                target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                target.Create();
                texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                camera.targetTexture = target;
                RenderTexture.active = target;
                camera.Render();
                texture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0, false);
                texture.Apply(false, false);
                File.WriteAllBytes(path, EncodePng(texture));
                return CountDarkPixels(texture);
            }
            finally
            {
                camera.transform.position = originalPosition;
                camera.orthographicSize = originalSize;
                camera.targetTexture = originalTarget;
                RenderTexture.active = previousActive;
                for (var index = 0; index < canvases.Length; index++)
                {
                    if (canvases[index] != null)
                    {
                        canvases[index].enabled = canvasEnabled[index];
                    }
                }

                if (texture != null)
                {
                    UnityEngine.Object.DestroyImmediate(texture);
                }

                if (target != null)
                {
                    target.Release();
                    UnityEngine.Object.DestroyImmediate(target);
                }
            }
        }

        private static void AssertDarkPixels(int darkPixels, string path)
        {
            var length = new FileInfo(path).Length;
            Assert.That(length, Is.GreaterThan(1000), path);
            Assert.That(darkPixels, Is.GreaterThan(200), path + " 里几乎没有墨色剪影。");
        }

        private static int CountDarkPixels(Texture2D texture)
        {
            var pixels = texture.GetPixels32();
            var dark = 0;
            for (var index = 0; index < pixels.Length; index++)
            {
                var pixel = pixels[index];
                var luminance = (pixel.r * 299 + pixel.g * 587 + pixel.b * 114) / 1000;
                if (pixel.a >= 200 && luminance <= 90)
                {
                    dark++;
                }
            }

            return dark;
        }

        private static byte[] EncodePng(Texture2D texture)
        {
            var imageConversionType = Type.GetType(
                "UnityEngine.ImageConversion, UnityEngine.ImageConversionModule",
                false);
            Assert.That(imageConversionType, Is.Not.Null);
            var encode = imageConversionType.GetMethod(
                "EncodeToPNG",
                Static,
                null,
                new[] { typeof(Texture2D) },
                null);
            var bytes = encode.Invoke(null, new object[] { texture }) as byte[];
            Assert.That(bytes, Is.Not.Null.And.Not.Empty);
            return bytes;
        }

        private static string EvidencePath(string fileName)
        {
            var directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "chapter2-evidence"));
            Directory.CreateDirectory(directory);
            return Path.Combine(directory, fileName);
        }

        private static void SpawnHazard(Vector3 position, EnemyAttackPlan plan)
        {
            var type = FindRuntimeType("Chapter2FrozenHazard");
            var spawn = type.GetMethod("Spawn", Static);
            spawn.Invoke(null, new object[] { position, plan, 0.5f, 0f });
        }

        private static void Hold(Component actor, Vector3 position)
        {
            actor.transform.position = position;
            var body = actor.GetComponent<Rigidbody2D>();
            body.velocity = Vector2.zero;
            body.gravityScale = 0f;
            body.isKinematic = true;
            ((Behaviour)actor).enabled = false;
        }

        private static void ClearActors()
        {
            var behaviours = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>();
            for (var index = 0; index < behaviours.Length; index++)
            {
                var behaviour = behaviours[index];
                if (behaviour == null)
                {
                    continue;
                }

                var name = behaviour.GetType().Name;
                if (name == "PaperDoll" || name == "InkMonk" || name == "BellSoul" || name == "Chapter2FrozenHazard")
                {
                    UnityEngine.Object.Destroy(behaviour.gameObject);
                }
            }
        }

        private static void Freeze(GameObject target)
        {
            var body = target.GetComponent<Rigidbody2D>();
            body.velocity = Vector2.zero;
            body.gravityScale = 0f;
            body.isKinematic = true;
        }

        private static IEnumerator LoadBattleScene()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
            yield return null;
            for (var frame = 0; frame < 120; frame++)
            {
                var host = GameObject.Find("[GameApplication]");
                if (host != null)
                {
                    var components = host.GetComponents<Component>();
                    for (var index = 0; index < components.Length; index++)
                    {
                        var state = components[index].GetType().GetProperty("State")?.GetValue(components[index])?.ToString();
                        if (state == "Ready")
                        {
                            yield break;
                        }
                    }
                }

                yield return null;
            }

            Assert.Fail("GameApplication 没有进入 Ready。");
        }

        private static void SilenceChapterOneWaves()
        {
            var scene = SceneManager.GetActiveScene();
            var components = Resources.FindObjectsOfTypeAll<MonoBehaviour>();
            for (var index = 0; index < components.Length; index++)
            {
                var behaviour = components[index];
                if (behaviour == null || behaviour.gameObject.scene != scene)
                {
                    continue;
                }

                if (behaviour.GetType().Name == "WaveSpawner")
                {
                    behaviour.StopAllCoroutines();
                    behaviour.enabled = false;
                }

                if (IsEnemy(behaviour))
                {
                    UnityEngine.Object.Destroy(behaviour.gameObject);
                }
            }
        }

        private static bool IsEnemy(MonoBehaviour behaviour)
        {
            for (var type = behaviour.GetType(); type != null; type = type.BaseType)
            {
                if (type.Name == "EnemyBase")
                {
                    return true;
                }
            }

            return false;
        }

        private static Component Spawn(string enemyType, Vector3 position)
        {
            var registry = FindRuntimeType("Chapter2EnemyRegistry");
            var enemy = registry.GetMethod("Spawn", Static).Invoke(null, new object[] { enemyType, position }) as Component;
            Assert.That(enemy, Is.Not.Null, enemyType);
            return enemy;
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

        private static object Invoke(object target, string name, params object[] args)
        {
            var parameterCount = args == null ? 0 : args.Length;
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var methods = type.GetMethods(Instance | BindingFlags.DeclaredOnly);
                for (var index = 0; index < methods.Length; index++)
                {
                    var method = methods[index];
                    if (method.Name == name && method.GetParameters().Length == parameterCount)
                    {
                        return method.Invoke(target, args);
                    }
                }
            }

            throw new MissingMethodException(target.GetType().Name, name);
        }

        private static object GetField(object target, string name)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, Instance);
                if (field != null)
                {
                    return field.GetValue(target);
                }
            }

            throw new MissingFieldException(target.GetType().Name, name);
        }

        private static void SetField(object target, string name, object value)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, Instance);
                if (field != null)
                {
                    field.SetValue(target, value);
                    return;
                }
            }

            throw new MissingFieldException(target.GetType().Name, name);
        }

        private static object GetProperty(object target, string name)
        {
            return target.GetType().GetProperty(name, Instance).GetValue(target);
        }
    }
}
