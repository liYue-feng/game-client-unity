using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class CombatUiFontAssignmentTests
    {
        private const int CaptureWidth = 960;
        private const int CaptureHeight = 540;
        private static readonly string[] ExpectedFontNames =
        {
            "SourceHanSerifCN-Regular",
            "SourceHanSerifCN-Bold",
            "MaShanZheng-Regular",
            "ZhiMangXing-Regular"
        };

        [UnityTest]
        public IEnumerator MenuSceneUsesSourceHanSerifAndCapturesEvidence()
        {
            var outputPath = PrepareOutput("font-menu-evidence.png");
            yield return SceneManager.LoadSceneAsync("MenuScene", LoadSceneMode.Single);
            yield return null;
            yield return null;

            var menuCanvasObject = GameObject.Find("MenuCanvas");
            Assert.That(menuCanvasObject, Is.Not.Null, "MenuCanvas must exist in MenuScene.");
            var canvas = menuCanvasObject.GetComponent<Canvas>();
            Assert.That(canvas, Is.Not.Null);

            var texts = menuCanvasObject.GetComponentsInChildren<Text>(true);
            Assert.That(texts.Length, Is.GreaterThanOrEqualTo(8), "MenuScene must create title, status and button labels.");
            AssertAllTextsUseSourceHanSerif(texts, "MenuScene");

            var titleText = texts.FirstOrDefault(t => t.gameObject.name == "Title");
            Assert.That(titleText, Is.Not.Null);
            Assert.That(titleText.font.name, Is.EqualTo("ZhiMangXing-Regular"));
            Assert.That(titleText.font.HasCharacter('剑'), Is.True);

            var startLabel = GameObject.Find("BtnStart")?.GetComponentsInChildren<Text>(true)
                .FirstOrDefault(t => t.gameObject.name == "Label");
            Assert.That(startLabel, Is.Not.Null);
            Assert.That(startLabel.font.name, Is.EqualTo("MaShanZheng-Regular"));

            var camera = Camera.main;
            GameObject tempCameraObj = null;
            if (camera == null)
            {
                tempCameraObj = new GameObject("[MenuFontCaptureCamera]");
                camera = tempCameraObj.AddComponent<Camera>();
                camera.orthographic = true;
                camera.backgroundColor = new Color(0.95f, 0.94f, 0.91f, 1f);
                camera.clearFlags = CameraClearFlags.SolidColor;
            }

            var originalRenderMode = canvas.renderMode;
            var originalWorldCamera = canvas.worldCamera;
            var originalPlaneDistance = canvas.planeDistance;
            try
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = Mathf.Max(1f, camera.nearClipPlane + 0.1f);
                Canvas.ForceUpdateCanvases();
                yield return null;
                yield return null;

                CaptureAndAssertPng(camera, outputPath, "MenuScene");
            }
            finally
            {
                canvas.renderMode = originalRenderMode;
                canvas.worldCamera = originalWorldCamera;
                canvas.planeDistance = originalPlaneDistance;
                Canvas.ForceUpdateCanvases();
                if (tempCameraObj != null)
                {
                    UnityEngine.Object.DestroyImmediate(tempCameraObj);
                }
            }
        }

        [UnityTest]
        public IEnumerator BattleHudAndDamageNumberUseSourceHanSerifAndCaptureEvidence()
        {
            var outputPath = PrepareOutput("font-battle-hud-evidence.png");
            yield return LoadBattleScene();

            var activeScene = SceneManager.GetActiveScene();
            var battleHud = Resources.FindObjectsOfTypeAll<Component>()
                .FirstOrDefault(c => c != null && c.GetType().Name == "BattleHUD" && c.gameObject.scene == activeScene);
            Assert.That(battleHud, Is.Not.Null, "Active BattleHUD must exist in BattleScene.");

            // 触发连击文字，确保截图中右上角连击中文("连")清晰可见
            var comboCounter = battleHud.GetComponentInChildren(FindType("ComboCounter"), true);
            if (comboCounter != null)
            {
                var onHit = comboCounter.GetType().GetMethod("OnHit", BindingFlags.Instance | BindingFlags.NonPublic);
                onHit?.Invoke(comboCounter, new object[] { Vector3.zero, 25 });
                onHit?.Invoke(comboCounter, new object[] { Vector3.zero, 25 });
                onHit?.Invoke(comboCounter, new object[] { Vector3.zero, 25 });
            }

            var hudTexts = battleHud.GetComponentsInChildren<Text>(true);
            Assert.That(hudTexts.Length, Is.GreaterThanOrEqualTo(6));
            AssertAllTextsUseSourceHanSerif(hudTexts, "BattleHUD");

            var waveText = hudTexts.FirstOrDefault(t => t.gameObject.name == "WaveText");
            Assert.That(waveText, Is.Not.Null);
            Assert.That(waveText.preferredHeight, Is.LessThanOrEqualTo(waveText.rectTransform.rect.height + 1f),
                "WaveText height must fit Source Han Serif line metrics without truncation.");

            // 验证 DamageNumber 世界空间飘字也使用思源宋体且材质同步
            var damageObj = new GameObject("[FontDamageNumberProbe]");
            try
            {
                var damageType = FindType("DamageNumber");
                var damageTypeEnum = FindType("DamageType");
                var dn = damageObj.AddComponent(damageType);
                var initMethod = damageType.GetMethod("Init", BindingFlags.Instance | BindingFlags.Public);
                Assert.That(initMethod, Is.Not.Null);
                initMethod.Invoke(dn, new object[]
                {
                    "弹反",
                    new Vector2(0f, 1f),
                    Enum.Parse(damageTypeEnum, "Parry")
                });

                var textMesh = damageObj.GetComponentInChildren<TextMesh>(true);
                Assert.That(textMesh, Is.Not.Null);
                Assert.That(textMesh.font, Is.Not.Null);
                Assert.That(ExpectedFontNames, Does.Contain(textMesh.font.name));
                Assert.That(textMesh.font.HasCharacter('弹'), Is.True);
                Assert.That(textMesh.font.HasCharacter('反'), Is.True);
                Assert.That(textMesh.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(textMesh.font.material));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(damageObj);
            }

            var hudCanvas = battleHud.GetComponent<Canvas>();
            Assert.That(hudCanvas, Is.Not.Null);
            var camera = Camera.main;
            Assert.That(camera, Is.Not.Null);

            var originalRenderMode = hudCanvas.renderMode;
            var originalWorldCamera = hudCanvas.worldCamera;
            var originalPlaneDistance = hudCanvas.planeDistance;
            try
            {
                hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                hudCanvas.worldCamera = camera;
                hudCanvas.planeDistance = Mathf.Max(1f, camera.nearClipPlane + 0.1f);
                Canvas.ForceUpdateCanvases();
                yield return null;
                yield return null;

                CaptureAndAssertPng(camera, outputPath, "BattleHUD");
            }
            finally
            {
                hudCanvas.renderMode = originalRenderMode;
                hudCanvas.worldCamera = originalWorldCamera;
                hudCanvas.planeDistance = originalPlaneDistance;
                Canvas.ForceUpdateCanvases();
            }
        }

        [UnityTest]
        public IEnumerator CommonAndModalUiComponentsUseSourceHanSerif()
        {
            yield return SceneManager.LoadSceneAsync("MenuScene", LoadSceneMode.Single);
            yield return null;

            var createdObjects = new List<GameObject>();
            try
            {
                var settingsType = FindType("SettingsUI");
                var settingsShow = settingsType.GetMethod("Show", BindingFlags.Static | BindingFlags.Public);
                var settingsUi = settingsShow.Invoke(null, null) as Component;
                Assert.That(settingsUi, Is.Not.Null);
                createdObjects.Add(settingsUi.gameObject);
                AssertAllTextsUseSourceHanSerif(settingsUi.GetComponentsInChildren<Text>(true), "SettingsUI");

                var rankType = FindType("RankPanelUI");
                var rankShow = rankType.GetMethod("Show", BindingFlags.Static | BindingFlags.Public);
                var rankUi = rankShow.Invoke(null, new object[] { null }) as Component;
                Assert.That(rankUi, Is.Not.Null);
                createdObjects.Add(rankUi.gameObject);
                AssertAllTextsUseSourceHanSerif(rankUi.GetComponentsInChildren<Text>(true), "RankPanelUI");

                var stageSelectType = FindType("StageSelectUI");
                var stageSelectShow = stageSelectType.GetMethod("Show", BindingFlags.Static | BindingFlags.Public);
                var stageSelectUi = stageSelectShow.Invoke(null, new object[] { 1 }) as Component;
                Assert.That(stageSelectUi, Is.Not.Null);
                createdObjects.Add(stageSelectUi.gameObject);
                AssertAllTextsUseSourceHanSerif(stageSelectUi.GetComponentsInChildren<Text>(true), "StageSelectUI");

                var pauseObj = new GameObject("[PauseMenuFontProbe]");
                createdObjects.Add(pauseObj);
                pauseObj.AddComponent(FindType("PauseMenuUI"));
                AssertAllTextsUseSourceHanSerif(pauseObj.GetComponentsInChildren<Text>(true), "PauseMenuUI");

                var inputObj = new GameObject("[InkInputFontProbe]");
                createdObjects.Add(inputObj);
                inputObj.AddComponent(FindType("InkInputField"));
                AssertAllTextsUseSourceHanSerif(inputObj.GetComponentsInChildren<Text>(true), "InkInputField");

                yield return null;
            }
            finally
            {
                foreach (var obj in createdObjects)
                {
                    if (obj != null)
                    {
                        UnityEngine.Object.DestroyImmediate(obj);
                    }
                }
            }
        }

        private static void AssertAllTextsUseSourceHanSerif(IEnumerable<Text> texts, string scope)
        {
            var builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var list = texts.ToArray();
            Assert.That(list, Is.Not.Empty, $"{scope} must contain at least one Text component.");

            foreach (var text in list)
            {
                Assert.That(text.font, Is.Not.Null, $"{scope}/{text.gameObject.name} has null font.");
                Assert.That(text.font, Is.Not.SameAs(builtin),
                    $"{scope}/{text.gameObject.name} is still using LegacyRuntime.ttf.");
                Assert.That(ExpectedFontNames, Does.Contain(text.font.name),
                    $"{scope}/{text.gameObject.name} uses unexpected font '{text.font.name}'.");

                if (!string.IsNullOrEmpty(text.text))
                {
                    foreach (var ch in text.text)
                    {
                        if (char.IsControl(ch) || char.IsWhiteSpace(ch))
                        {
                            continue;
                        }

                        Assert.That(
                            text.font.HasCharacter(ch),
                            Is.True,
                            $"{scope}/{text.gameObject.name} font '{text.font.name}' missing glyph '{ch}' (U+{(int)ch:X4}) for text \"{text.text}\".");
                    }
                }
            }
        }

        private static IEnumerator LoadBattleScene()
        {
            yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
            yield return null;
            yield return null;

            for (var frame = 0; frame < 120; frame++)
            {
                var applicationObject = GameObject.Find("[GameApplication]");
                var application = applicationObject == null
                    ? null
                    : applicationObject.GetComponents<Component>()
                        .FirstOrDefault(c => c != null && c.GetType().Name == "GameApplication");
                if (application?.GetType().GetProperty("State")?.GetValue(application)?.ToString() == "Ready")
                {
                    yield break;
                }

                yield return null;
            }

            Assert.Fail("GameApplication did not reach Ready within 120 frames.");
        }

        private static void CaptureAndAssertPng(Camera camera, string outputPath, string label)
        {
            var originalTarget = camera.targetTexture;
            var originalActive = RenderTexture.active;
            RenderTexture target = null;
            Texture2D texture = null;
            try
            {
                target = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32);
                target.Create();
                texture = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGBA32, false);
                camera.targetTexture = target;
                RenderTexture.active = target;
                camera.Render();
                texture.ReadPixels(new Rect(0, 0, CaptureWidth, CaptureHeight), 0, 0, false);
                texture.Apply(false, false);

                var bytes = EncodePng(texture);
                File.WriteAllBytes(outputPath, bytes);

                Assert.That(File.Exists(outputPath), Is.True);
                Assert.That(bytes.Length, Is.GreaterThan(4096), $"{label} screenshot too small.");
                Assert.That(texture.width, Is.EqualTo(CaptureWidth));
                Assert.That(texture.height, Is.EqualTo(CaptureHeight));

                var pixels = texture.GetPixels32();
                var dark = 0;
                var light = 0;
                foreach (var pixel in pixels)
                {
                    var lum = (pixel.r * 299 + pixel.g * 587 + pixel.b * 114) / 1000;
                    if (lum <= 90) dark++;
                    if (lum >= 180) light++;
                }

                Assert.That(dark, Is.GreaterThan(500), $"{label} capture should contain dark ink/glyph pixels.");
                Assert.That(light, Is.GreaterThan(5000), $"{label} capture should contain rice-paper background pixels.");
                Debug.Log($"[CombatUiFontAssignmentTests] {label} captured {CaptureWidth}x{CaptureHeight} ({bytes.Length} bytes, dark={dark}, light={light}) -> {outputPath}");
            }
            finally
            {
                camera.targetTexture = originalTarget;
                RenderTexture.active = originalActive;
                if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
                if (target != null)
                {
                    target.Release();
                    UnityEngine.Object.DestroyImmediate(target);
                }
            }
        }

        private static byte[] EncodePng(Texture2D texture)
        {
            var imageConversionType = Type.GetType(
                "UnityEngine.ImageConversion, UnityEngine.ImageConversionModule",
                false);
            Assert.That(imageConversionType, Is.Not.Null);
            var encodeMethod = imageConversionType.GetMethod(
                "EncodeToPNG",
                BindingFlags.Static | BindingFlags.Public,
                null,
                new[] { typeof(Texture2D) },
                null);
            Assert.That(encodeMethod, Is.Not.Null);
            return encodeMethod.Invoke(null, new object[] { texture }) as byte[];
        }

        private static string PrepareOutput(string fileName)
        {
            var logsDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(logsDirectory);
            var outputPath = Path.Combine(logsDirectory, fileName);
            if (File.Exists(outputPath))
            {
                File.Delete(outputPath);
            }

            return outputPath;
        }

        private static Type FindType(string typeName)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(typeName))
                .FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, $"Could not find runtime type '{typeName}'.");
            return type;
        }
    }
}
