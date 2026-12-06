using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.Gameplay;
using Game.Online;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// 选关、指引、手机操作和胜利结算的 960x540 取证。
    /// 这些界面在 Assembly-CSharp，测试程序集只能按类型名调用。
    /// </summary>
    public sealed class LevelPresentationEvidenceTests
    {
        [UnityTest]
        public IEnumerator CaptureLevelSelectTutorialMobileChromeAndVictory()
        {
            var offlineBefore = PlayerPrefs.GetInt(LevelProgressStore.OfflineKey, 0);
            var tutorialBefore = PlayerPrefs.GetInt(LevelProgressStore.TutorialKey, 0);
            SetStatic("InkTouchControls", "ForceMobileChrome", false);
            LevelRunContext.ResetSelection();
            PlayerPrefs.SetInt(LevelProgressStore.OfflineKey, 2);
            PlayerPrefs.SetInt(LevelProgressStore.TutorialKey, 0);
            PlayerPrefs.Save();
            try
            {
                yield return LoadScene("MenuScene");
                yield return null;
                InvokeStatic("LevelSelectUI", "Show");
                yield return null;
                Canvas.ForceUpdateCanvases();

                var selectCanvas = GameObject.Find("LevelSelectCanvas").GetComponent<Canvas>();
                Assert.That(selectCanvas.transform.Find("InkWash"), Is.Null);
                var paper = (Texture2D)selectCanvas.transform.Find("Paper").GetComponent<RawImage>().texture;
                var opaquePaper = paper.GetPixels32().Where(pixel => pixel.a == 255).Distinct().ToArray();
                Assert.That(opaquePaper, Has.Length.EqualTo(1), "宣纸底色不叠加占位图形。");

                var levelOne = GameObject.Find("LevelButton_1");
                Assert.That(levelOne, Is.Not.Null);
                Assert.That(levelOne.GetComponent<Button>().interactable, Is.True);
                if (!UsesOnlineRecord())
                {
                    Assert.That(Label(levelOne, "State"), Is.EqualTo("已破"));
                    Assert.That(Label(GameObject.Find("LevelButton_3"), "State"), Is.EqualTo("可入"));
                    Assert.That(GameObject.Find("LevelButton_5").GetComponent<Button>().interactable, Is.False);
                    Assert.That(Label(GameObject.Find("LevelButton_5"), "State"), Is.EqualTo("未启"));
                }

                yield return Capture(selectCanvas, "level-select.png");

                LevelRunContext.Select(1);
                yield return LoadScene("BattleScene");
                yield return null;
                var staleTutorial = GameObject.Find("[TutorialPresenter]");
                if (staleTutorial != null)
                {
                    UnityEngine.Object.DestroyImmediate(staleTutorial);
                }

                // 进场后若摇杆轴有漂移，第一条指引会在等待期间被走完。
                // 停表后重置引导并重建，截到的就是刚进入第 1 关时的移动提示。
                Time.timeScale = 0f;
                PlayerPrefs.SetInt(LevelProgressStore.TutorialKey, 0);
                var hostType = ClientType("OnboardingHost");
                var host = hostType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
                hostType.GetMethod("ResetAllAndRefresh", BindingFlags.Public | BindingFlags.Instance).Invoke(host, null);
                hostType.GetMethod("BeginBattleRun", BindingFlags.Public | BindingFlags.Instance).Invoke(host, new object[] { 1, false });
                var tutorialHost = new GameObject("[TutorialPresenter]");
                tutorialHost.AddComponent(ClientType("TutorialPresenter"));
                yield return null;
                var tutorialCanvas = GameObject.Find("TutorialCanvas");
                Assert.That(tutorialCanvas, Is.Not.Null, "第 1 关应显示操作指引。");
                var hint = tutorialCanvas.GetComponentsInChildren<Text>(true)
                    .FirstOrDefault(t => t.gameObject.name == "Hint");
                Assert.That(hint, Is.Not.Null);
                Assert.That(hint.text, Does.Contain("方向键"));
                var keycaps = tutorialCanvas.GetComponentsInChildren<Text>(true)
                    .Select(t => t.text).ToArray();
                Assert.That(keycaps.Any(t => t.Contains("A / D")), Is.True);
                var overlay = tutorialHost.GetComponentInChildren(ClientType("OnboardingOverlayView"), true);
                overlay?.GetType().GetMethod("SnapVisibleForCapture")?.Invoke(overlay, null);
                yield return Capture(GameObject.Find("TutorialCanvas").GetComponent<Canvas>(), "level1-tutorial.png");

                SetStatic("InkTouchControls", "ForceMobileChrome", true);
                yield return null;
                yield return null;
                var touchCanvas = GameObject.Find("InkTouchCanvas");
                var origin = touchCanvas.transform.Find("JoystickOrigin");
                Assert.That(origin, Is.Not.Null);
                Assert.That(origin.gameObject.activeInHierarchy, Is.False, "待机只显示固定 HUD 摇杆，不叠加浮动圈。");
                var fixedJoystick = GameObject.Find("VirtualJoystick");
                Assert.That(fixedJoystick?.transform.Find("PaperWash"), Is.Not.Null);
                var inputMediator = FindSceneComponent("InputMediator");
                Assert.That(inputMediator.GetType().GetProperty("HudJoystick").GetValue(inputMediator),
                    Is.SameAs(fixedJoystick.GetComponent(ClientType("InkVirtualJoystick"))));
                Assert.That(hint.text, Does.Contain("左半屏"));
                yield return Capture(touchCanvas.GetComponent<Canvas>(), "mobile-controls.png");

                var gameOver = FindSceneComponent("GameOverUI");
                gameOver.GetType().GetMethod("DisplayGameOver").Invoke(gameOver, new object[]
                {
                    true,
                    new CombatResultData
                    {
                        dungeonLevel = 1,
                        killCount = 3,
                        expGained = 8,
                        survivalTime = 95,
                        playerLevel = 1
                    }
                });
                MarkSaved(gameOver, 8, 12);
                yield return null;
                var next = GameObject.Find("BtnNextStage");
                Assert.That(next, Is.Not.Null);
                Assert.That(next.activeInHierarchy, Is.True);
                Assert.That(next.GetComponentInChildren<Text>().text, Is.EqualTo("下一关"));
                Assert.That(GameObject.Find("BtnRestart").GetComponentInChildren<Text>().text, Is.EqualTo("重试本关"));
                yield return Capture(GameObject.Find("OverlayCanvas").GetComponent<Canvas>(), "victory-next-level.png");
            }
            finally
            {
                SetStatic("InkTouchControls", "ForceMobileChrome", false);
                LevelRunContext.ResetSelection();
                PlayerPrefs.SetInt(LevelProgressStore.OfflineKey, offlineBefore);
                PlayerPrefs.SetInt(LevelProgressStore.TutorialKey, tutorialBefore);
                PlayerPrefs.Save();
                Time.timeScale = 1f;
                Time.maximumDeltaTime = 0.3333333f;
            }
        }

        private static bool UsesOnlineRecord()
        {
            return (bool)ClientType("LevelAccess").GetProperty("UsesOnlineRecord").GetValue(null);
        }

        private static string Label(GameObject owner, string childName)
        {
            Assert.That(owner, Is.Not.Null, childName);
            return owner.transform.Find(childName).GetComponent<Text>().text;
        }

        private static void MarkSaved(Component gameOver, int gold, int experience)
        {
            var result = new BattleSettlementResult();
            Set(result, "State", BattleSettlementState.Saved);
            Set(result, "RewardGold", gold);
            Set(result, "RewardExp", experience);
            gameOver.GetType().GetMethod("SetSettlementResult").Invoke(gameOver, new object[] { result });
        }

        private static void Set(object target, string propertyName, object value)
        {
            var property = target.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
            Assert.That(property, Is.Not.Null, propertyName);
            property.SetValue(target, value);
        }

        private static void InvokeStatic(string typeName, string methodName)
        {
            ClientType(typeName).GetMethod(methodName, BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
        }

        private static void SetStatic(string typeName, string fieldName, object value)
        {
            var field = ClientType(typeName).GetField(fieldName, BindingFlags.Public | BindingFlags.Static);
            Assert.That(field, Is.Not.Null, typeName + "." + fieldName);
            field.SetValue(null, value);
        }

        private static Type ClientType(string typeName)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Where(assembly => assembly.GetName().Name == "Assembly-CSharp")
                .Select(assembly => assembly.GetType(typeName))
                .FirstOrDefault(candidate => candidate != null);
            Assert.That(type, Is.Not.Null, typeName);
            return type;
        }

        private static Component FindSceneComponent(string typeName)
        {
            var scene = SceneManager.GetActiveScene();
            var component = Resources.FindObjectsOfTypeAll<Component>()
                .FirstOrDefault(item => item != null
                    && item.GetType().Name == typeName
                    && item.gameObject.scene == scene);
            Assert.That(component, Is.Not.Null, typeName);
            return component;
        }

        private static byte[] EncodePng(Texture2D texture)
        {
            var imageConversionType = Type.GetType(
                "UnityEngine.ImageConversion, UnityEngine.ImageConversionModule",
                false);
            if (imageConversionType == null)
            {
                throw new InvalidOperationException("UnityEngine.ImageConversionModule is not loaded.");
            }

            var encodeMethod = imageConversionType.GetMethod(
                "EncodeToPNG",
                BindingFlags.Static | BindingFlags.Public,
                null,
                new[] { typeof(Texture2D) },
                null);
            var bytes = encodeMethod.Invoke(null, new object[] { texture }) as byte[];
            if (bytes == null || bytes.Length == 0)
            {
                throw new InvalidOperationException("Unity ImageConversion returned an empty PNG.");
            }

            return bytes;
        }

        private static IEnumerator LoadScene(string sceneName)
        {
            var operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            while (!operation.isDone)
            {
                yield return null;
            }
        }

        private static IEnumerator Capture(Canvas canvas, string fileName)
        {
            var camera = Camera.main;
            GameObject temporaryCamera = null;
            if (camera == null)
            {
                // 主菜单没有相机，选关是纯屏幕空间画布。取证时临时补一台相机。
                temporaryCamera = new GameObject("EvidenceCamera");
                camera = temporaryCamera.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 5.4f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.93f, 0.89f, 0.8f, 1f);
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 50f;
            }

            Assert.That(camera, Is.Not.Null);
            Assert.That(canvas, Is.Not.Null);
            var originalMode = canvas.renderMode;
            var originalCamera = canvas.worldCamera;
            var originalPlane = canvas.planeDistance;
            var originalTarget = camera.targetTexture;
            var originalActive = RenderTexture.active;
            RenderTexture target = null;
            Texture2D texture = null;
            try
            {
                target = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
                target.Create();
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = Mathf.Max(1f, camera.nearClipPlane + 0.1f);
                Canvas.ForceUpdateCanvases();
                yield return null;

                texture = new Texture2D(960, 540, TextureFormat.RGBA32, false);
                RenderTexture.active = target;
                camera.Render();
                texture.ReadPixels(new Rect(0, 0, 960, 540), 0, 0, false);
                texture.Apply(false, false);
                var directory = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "evidence");
                Directory.CreateDirectory(directory);
                var path = Path.Combine(directory, fileName);
                File.WriteAllBytes(path, EncodePng(texture));
                Assert.That(new FileInfo(path).Length, Is.GreaterThan(1000), path);
            }
            finally
            {
                camera.targetTexture = originalTarget;
                RenderTexture.active = originalActive;
                canvas.renderMode = originalMode;
                canvas.worldCamera = originalCamera;
                canvas.planeDistance = originalPlane;
                if (texture != null)
                {
                    UnityEngine.Object.Destroy(texture);
                }

                if (target != null)
                {
                    target.Release();
                    UnityEngine.Object.Destroy(target);
                }

                Canvas.ForceUpdateCanvases();
                if (temporaryCamera != null)
                {
                    UnityEngine.Object.Destroy(temporaryCamera);
                }
            }
        }
    }
}
