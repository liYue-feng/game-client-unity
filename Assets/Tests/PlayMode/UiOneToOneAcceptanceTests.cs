using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Game.Gameplay;
using Game.Online;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// 界面层 1:1 概念稿还原验收测试（规格见 F:\ui-concepts\spec-1to1.md）：
    /// 1. 在 960x540 与 1920x1080 下验证并导出 menu / hud / levels / victory 四个界面的屏幕百分比矩形 JSON
    ///    至 Logs/layout-&lt;界面&gt;.json，同时输出 1920x1080 验收截图 Logs/accept-&lt;界面&gt;.png 及补充页面截图；
    /// 2. 验证离线正式路径排行榜绝不显示“青衫剑客”等演示数据，仅展示“需要联网”；
    /// 3. 验证设置页“操作说明”标题、三行说明与底部按钮互不重叠，以及正式水墨流派卷轴页可打开且不出现在结算页。
    /// </summary>
    public sealed class UiOneToOneAcceptanceTests
    {
        private const int LowWidth = 960;
        private const int LowHeight = 540;
        private const int FullWidth = 1920;
        private const int FullHeight = 1080;
        private const float MaxAllowedDeviationPct = 5.0f;
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private struct ExportedRect
        {
            public string Key;
            public float X0;
            public float Y0;
            public float X1;
            public float Y1;
            public bool IncludeCenter;

            public float Cx => (X0 + X1) * 0.5f;
            public float Cy => (Y0 + Y1) * 0.5f;
        }

        [UnityTest]
        public IEnumerator ExportLayoutsAndCapture1920x1080AcceptanceScreenshots()
        {
            var offlineClearedBefore = PlayerPrefs.GetInt(LevelProgressStore.OfflineKey, 0);
            var offlineGoldBefore = PlayerPrefs.GetInt("style_offline_gold", 0);
            var onboardingSkipBefore = PlayerPrefs.GetInt("jian.onboarding.onboarding.skipped", 0);
            PlayerPrefs.SetInt(LevelProgressStore.OfflineKey, 2); // 第 1、2 关已通，第 3 关可战，第 4、5 关封条，贴合概念稿展示
            PlayerPrefs.SetInt("style_offline_gold", 250);
            PlayerPrefs.SetInt("jian.onboarding.onboarding.skipped", 1); // 1:1 概念稿验收截图时关闭引导，不影响 5% 布局与色调基准
            PlayerPrefs.Save();

            GameObject tempCameraObj = null;
            try
            {
                // ====== 1. 主菜单 + 选关（第 1 章 / 第 2 章）+ 设置 + 流派 ======
                yield return SceneManager.LoadSceneAsync("MenuScene", LoadSceneMode.Single);
                yield return null;
                yield return null;

                var camera = Camera.main;
                if (camera == null)
                {
                    tempCameraObj = new GameObject("[AcceptanceCaptureCamera]");
                    camera = tempCameraObj.AddComponent<Camera>();
                    camera.orthographic = true;
                    camera.backgroundColor = new Color(0.95f, 0.93f, 0.88f, 1f);
                    camera.clearFlags = CameraClearFlags.SolidColor;
                }

                var menuCanvas = GameObject.Find("MenuCanvas").GetComponent<Canvas>();
                var menuUi = FindComponent("MainMenuUI");
                Assert.That(menuCanvas, Is.Not.Null);
                Assert.That(menuUi, Is.Not.Null);

                // 960x540 与 1920x1080 双分辨率测量并导出主菜单布局
                List<ExportedRect> menu960 = null;
                List<ExportedRect> menu1920 = null;
                yield return MeasureAndCapture(menuCanvas, camera, LowWidth, LowHeight, null,
                    () => Invoke(menuUi, "RefreshLayoutNow"),
                    () => menu960 = CollectMenuRects(menuCanvas));
                yield return MeasureAndCapture(menuCanvas, camera, FullWidth, FullHeight, "accept-menu.png",
                    () => Invoke(menuUi, "RefreshLayoutNow"),
                    () => menu1920 = CollectMenuRects(menuCanvas));

                AssertLayoutsMatchBetweenResolutions(menu960, menu1920, "menu");
                AssertMenuWithinSpec(menu1920);
                WriteLayoutJson("layout-menu.json", menu1920);

                // 打开选关第 1 章
                GameObject.Find("BtnStageSelect").GetComponent<Button>().onClick.Invoke();
                yield return null;
                var stageUi = FindComponent("StageSelectUI");
                Assert.That(stageUi, Is.Not.Null);
                Invoke(stageUi, "SelectChapter", 1);
                Invoke(stageUi, "SelectStage", 1);
                yield return null;
                var stageCanvas = stageUi.GetComponentInChildren<Canvas>(true);

                List<ExportedRect> levels960 = null;
                List<ExportedRect> levels1920 = null;
                yield return MeasureAndCapture(stageCanvas, camera, LowWidth, LowHeight, null, null,
                    () => levels960 = CollectLevelsRects(stageCanvas));
                yield return MeasureAndCapture(stageCanvas, camera, FullWidth, FullHeight, "accept-levels.png", null,
                    () => levels1920 = CollectLevelsRects(stageCanvas));

                AssertLayoutsMatchBetweenResolutions(levels960, levels1920, "levels");
                AssertLevelsWithinSpec(levels1920);
                WriteLayoutJson("layout-levels.json", levels1920);

                // 切至第 2 章拍 1920x1080 截图
                Invoke(stageUi, "SelectChapter", 2);
                yield return null;
                yield return MeasureAndCapture(stageCanvas, camera, FullWidth, FullHeight, "accept-levels-ch2.png", null, null);
                FindDescendant(stageUi.transform, "BtnBackStageSelect").GetComponent<Button>().onClick.Invoke();
                yield return null;

                // 设置页 1920x1080 截图
                GameObject.Find("BtnSettings").GetComponent<Button>().onClick.Invoke();
                yield return null;
                var settingsUi = FindComponent("SettingsUI");
                Assert.That(settingsUi, Is.Not.Null);
                SnapModalVisible(settingsUi);
                yield return null;
                yield return MeasureAndCapture(settingsUi.GetComponentInChildren<Canvas>(true), camera, FullWidth, FullHeight, "accept-settings.png", null, null);
                FindDescendant(settingsUi.transform, "BtnClose").GetComponent<Button>().onClick.Invoke();
                yield return null;

                GameObject.Find("BtnTalent").GetComponent<Button>().onClick.Invoke();
                yield return null;
                var talentUi = FindComponent("TalentTreeUI");
                Assert.That(talentUi, Is.Not.Null);
                yield return MeasureAndCapture(talentUi.GetComponentInChildren<Canvas>(true), camera,
                    FullWidth, FullHeight, "accept-talent.png", null, null);
                FindDescendant(talentUi.transform, "BtnCloseTalent").GetComponent<Button>().onClick.Invoke();
                yield return null;

                // 流派卷轴页 1920x1080 截图
                GameObject.Find("BtnStyles").GetComponent<Button>().onClick.Invoke();
                yield return null;
                var styleUi = FindComponent("StyleScrollUI");
                Assert.That(styleUi, Is.Not.Null);
                yield return MeasureAndCapture(styleUi.GetComponentInChildren<Canvas>(true), camera, FullWidth, FullHeight, "accept-styles.png", null, null);
                FindDescendant(styleUi.transform, "BtnCloseStyles").GetComponent<Button>().onClick.Invoke();
                yield return null;

                if (tempCameraObj != null)
                {
                    UnityEngine.Object.DestroyImmediate(tempCameraObj);
                    tempCameraObj = null;
                }

                // ====== 2. 战斗 HUD + 胜利结算 + 落败结算 ======
                LevelRunContext.Select(1);
                yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
                yield return null;
                yield return null;

                var battleCamera = Camera.main;
                Assert.That(battleCamera, Is.Not.Null);
                var plate = GameObject.Find("BattlePlate")?.GetComponent<SpriteRenderer>();
                Assert.That(plate?.sprite?.name, Is.EqualTo("plate-hud"),
                    "战斗 HUD 验收必须使用墨林正式战斗底图，而不是旧浅色远景。");
                var player = GameObject.FindGameObjectWithTag("Player").GetComponent<SpriteRenderer>();
                var hud = FindComponent("BattleHUD");
                Assert.That(hud, Is.Not.Null);
                var hudCanvas = hud.GetComponent<Canvas>();

                List<ExportedRect> hud960 = null;
                List<ExportedRect> hud1920 = null;
                yield return MeasureAndCapture(hudCanvas, battleCamera, LowWidth, LowHeight, null,
                    () => Invoke(hud, "RefreshLayoutNow"),
                    () => hud960 = CollectHudRects(hudCanvas));
                yield return MeasureAndCapture(hudCanvas, battleCamera, FullWidth, FullHeight, "accept-hud.png",
                    () => Invoke(hud, "RefreshLayoutNow"),
                    () =>
                    {
                        hud1920 = CollectHudRects(hudCanvas);
                        WritePlayerFraming(battleCamera, player);
                    });

                AssertLayoutsMatchBetweenResolutions(hud960, hud1920, "hud");
                AssertHudWithinSpec(hud1920);
                WriteLayoutJson("layout-hud.json", hud1920);

                // 胜利结算（第 1 关，有下一关，展示三按钮 + 4 奖励）
                var gameOver = FindComponent("GameOverUI");
                Assert.That(gameOver, Is.Not.Null);
                Invoke(gameOver, "SetRunRewardsByName", 3, new[] { "初出茅庐", "连珠" }, false);
                Invoke(gameOver, "DisplayGameOver", true, new CombatResultData
                {
                    dungeonLevel = 1,
                    killCount = 128,
                    expGained = 640,
                    maxCombo = 56,
                    survivalTime = 318,
                    playerLevel = 15
                });
                var victoryResult = CreateSettlementResult(BattleSettlementState.Saved, 180, 420);
                Invoke(gameOver, "SetSettlementResult", victoryResult);
                SnapModalVisible(gameOver);
                yield return null;

                // 确认离线金币 >= 100 时结算页绝不再弹出旧 StyleUnlockBoard
                Assert.That(FindComponent("StyleUnlockBoard"), Is.Null, "结算画面不得弹出旧流派解锁小面板。");

                var gameOverCanvas = gameOver.GetComponentInChildren<Canvas>(true);
                List<ExportedRect> vic960 = null;
                List<ExportedRect> vic1920 = null;
                yield return MeasureAndCapture(gameOverCanvas, battleCamera, LowWidth, LowHeight, null, null,
                    () => vic960 = CollectVictoryRects(gameOverCanvas));
                yield return MeasureAndCapture(gameOverCanvas, battleCamera, FullWidth, FullHeight, "accept-victory.png", null,
                    () => vic1920 = CollectVictoryRects(gameOverCanvas));

                AssertLayoutsMatchBetweenResolutions(vic960, vic1920, "victory");
                AssertVictoryWithinSpec(vic1920);
                WriteLayoutJson("layout-victory.json", vic1920);

                // 落败结算 1920x1080 截图（同时确认无 StyleUnlockBoard）
                Invoke(gameOver, "SetRunRewardsByName", 1, Array.Empty<string>(), false);
                Invoke(gameOver, "DisplayGameOver", false, new CombatResultData
                {
                    dungeonLevel = 1,
                    killCount = 34,
                    expGained = 190,
                    maxCombo = 18,
                    survivalTime = 142,
                    playerLevel = 6
                });
                Invoke(gameOver, "SetSettlementResult", CreateSettlementResult(BattleSettlementState.Saved, 60, 140));
                SnapModalVisible(gameOver);
                yield return null;
                Assert.That(FindComponent("StyleUnlockBoard"), Is.Null, "落败结算画面不得弹出旧流派解锁小面板。");
                yield return MeasureAndCapture(gameOverCanvas, battleCamera, FullWidth, FullHeight, "accept-defeat.png", null, null);

                LevelRunContext.Select(6);
                yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
                yield return null;
                yield return null;
                Assert.That(GameObject.Find("BattlePlate")?.GetComponent<SpriteRenderer>()?.sprite?.name,
                    Is.EqualTo("plate-hud-ch2-final"));
                var chapterTwoHud = FindComponent("BattleHUD");
                Assert.That(chapterTwoHud, Is.Not.Null);
                yield return MeasureAndCapture(chapterTwoHud.GetComponent<Canvas>(), Camera.main, FullWidth, FullHeight,
                    "accept-hud-ch2.png", () => Invoke(chapterTwoHud, "RefreshLayoutNow"), null);
            }
            finally
            {
                if (tempCameraObj != null)
                {
                    UnityEngine.Object.DestroyImmediate(tempCameraObj);
                }
                LevelRunContext.ResetSelection();
                PlayerPrefs.SetInt(LevelProgressStore.OfflineKey, offlineClearedBefore);
                PlayerPrefs.SetInt("style_offline_gold", offlineGoldBefore);
                if (onboardingSkipBefore != 0) PlayerPrefs.SetInt("jian.onboarding.onboarding.skipped", onboardingSkipBefore);
                else PlayerPrefs.DeleteKey("jian.onboarding.onboarding.skipped");
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator HudJoystick_PaperWashBrightensAndResetsOnRelease()
        {
            yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
            yield return null;
            var joystick = FindDescendant(FindComponent("BattleHUD").transform, "VirtualJoystick");
            var paper = joystick.transform.Find("PaperWash")?.GetComponent<Image>();
            Assert.That(paper, Is.Not.Null, "固定墨圈需要在战场底图上有单独的宣纸晕染层。");
            Assert.That(paper.raycastTarget, Is.False);
            var idle = paper.color.a;
            Assert.That(idle, Is.InRange(0.45f, 0.60f));
            var pointer = new PointerEventData(EventSystem.current) { position = Vector2.zero };
            ExecuteEvents.Execute(joystick, pointer, ExecuteEvents.pointerDownHandler);
            Assert.That(paper.color.a, Is.GreaterThan(idle));
            ExecuteEvents.Execute(joystick, pointer, ExecuteEvents.pointerUpHandler);
            Assert.That(paper.color.a, Is.EqualTo(idle));
        }

        [UnityTest]
        public IEnumerator BattleBarsContrastAgainstEightPixelsOfSurroundingBackground()
        {
            var measurements = new List<string>();
            try
            {
                foreach (var level in new[] { 1, 6 })
                {
                    LevelRunContext.Select(level);
                    yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
                    yield return null;
                    yield return null;
                    var hud = FindComponent("BattleHUD");
                    var camera = Camera.main;
                    var bossPanel = FindDescendant(hud.transform, "BossHPBar");
                    // 四种槽使用正式 HUD；首领不必等到终波，测试只注入可见性与进度。
                    bossPanel.SetActive(true);
                    var sliders = new[] { "HPBar", "StaminaBar", "ExpBar", "BossHealthSlider" }
                        .Select(name => FindDescendant(hud.transform, name).GetComponent<Slider>()).ToArray();
                    Action seedBars = () =>
                    {
                        foreach (var slider in sliders) slider.normalizedValue = 0.62f;
                    };
                    yield return MeasureAndCapture(hud.GetComponent<Canvas>(), camera, FullWidth, FullHeight,
                        $"readability-bars-ch{(level == 1 ? 1 : 2)}.png", () => Invoke(hud, "RefreshLayoutNow"), seedBars,
                        onPixels: pixels =>
                        {
                            foreach (var slider in sliders)
                            {
                                var delta = MeasureBarContrast(pixels, camera, slider.fillRect);
                                measurements.Add(FormattableString.Invariant($"{level},{slider.name},{delta:F2}"));
                            }
                        });
                }
            }
            finally
            {
                LevelRunContext.ResetSelection();
            }

            var report = string.Join("\n", measurements);
            TestContext.WriteLine(report);
            File.WriteAllText(Path.Combine(Application.dataPath, "..", "Logs", "hud-bar-contrast.csv"),
                "stage,bar,min_luma_difference\n" + report + "\n");
            Assert.That(measurements, Has.Count.EqualTo(8), "每章必须实际采样四类进度条。");
            foreach (var line in measurements)
                Assert.That(float.Parse(line.Split(',')[2], CultureInfo.InvariantCulture), Is.GreaterThanOrEqualTo(35f), line);
        }

        private static float MeasureBarContrast(Texture2D pixels, Camera camera, RectTransform fill)
        {
            var corners = new Vector3[4];
            fill.GetWorldCorners(corners);
            var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            var minimum = 100f;
            // 填充笔腹中线，对比填充盒上下沿外各 8 像素内的底色；取两侧及三处笔腹的最小差。
            foreach (var t in new[] { 0.26f, 0.50f, 0.74f })
            {
                int x = Mathf.RoundToInt(Mathf.Lerp(min.x, max.x, t));
                int centerY = Mathf.RoundToInt((min.y + max.y) * 0.5f);
                float core = MeanLuma(x, centerY - 1, centerY + 1);
                float below = MeanLuma(x, Mathf.FloorToInt(min.y) - 8, Mathf.FloorToInt(min.y) - 1);
                float above = MeanLuma(x, Mathf.CeilToInt(max.y) + 1, Mathf.CeilToInt(max.y) + 8);
                minimum = Mathf.Min(minimum, Mathf.Abs(core - below), Mathf.Abs(core - above));
            }
            return minimum;

            float MeanLuma(int x, int firstY, int lastY)
            {
                float sum = 0f;
                for (int y = firstY; y <= lastY; y++)
                for (int xx = x - 3; xx <= x + 3; xx++)
                {
                    var p = pixels.GetPixel(xx, y);
                    sum += 0.299f * p.r + 0.587f * p.g + 0.114f * p.b;
                }
                return 100f * sum / (7 * (lastY - firstY + 1));
            }
        }

        [UnityTest]
        public IEnumerator CaptureChapterOneWithGruntsWalkingAndAttacking()
        {
            var tutorialBefore = LevelProgressStore.SavedTutorialStep;
            var onboardingSkipBefore = PlayerPrefs.GetInt("jian.onboarding.onboarding.skipped", 0);
            try
            {
                LevelProgressStore.SavedTutorialStep = (int)TutorialStep.Done;
                PlayerPrefs.SetInt("jian.onboarding.onboarding.skipped", 1);
                PlayerPrefs.Save();
                LevelRunContext.Select(1);
                yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
                yield return null;
                yield return null;

                var camera = Camera.main;
                var hud = FindComponent("BattleHUD");
                Assert.That(hud, Is.Not.Null);
                Assert.That(GameObject.Find("BattlePlate")?.GetComponent<SpriteRenderer>()?.sprite?.name,
                    Is.EqualTo("plate-hud"));
                yield return MeasureAndCapture(hud.GetComponent<Canvas>(), camera, FullWidth, FullHeight,
                    "grunt-battle-ch1-1920x1080.png", () => Invoke(hud, "RefreshLayoutNow"), null,
                    WaitForGruntWalkAndAttack(camera));
            }
            finally
            {
                LevelRunContext.ResetSelection();
                LevelProgressStore.SavedTutorialStep = tutorialBefore;
                if (onboardingSkipBefore != 0) PlayerPrefs.SetInt("jian.onboarding.onboarding.skipped", onboardingSkipBefore);
                else PlayerPrefs.DeleteKey("jian.onboarding.onboarding.skipped");
                PlayerPrefs.Save();
            }
        }

        private static IEnumerator WaitForGruntWalkAndAttack(Camera camera)
        {
            var animatorType = FindType("CombatSpriteFrameAnimator");
            var gruntType = FindType("Grunt");
            var actionProperty = animatorType.GetProperty("CurrentAction");
            var frameProperty = animatorType.GetProperty("CurrentFrameIndex");
            var stateProperty = gruntType.GetProperty("CurrentState");
            var facingProperty = gruntType.GetProperty("FacingDirection");
            var lastWalkDirection = new Dictionary<GameObject, int>();
            var deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline)
            {
                // 在下一次 EnemyBase.Update 改写旧图翻转前，检查动画器上一帧的 LateUpdate 输出。
                yield return new WaitForFixedUpdate();
                var frustum = GeometryUtility.CalculateFrustumPlanes(camera);
                SpriteRenderer walker = null;
                SpriteRenderer attacker = null;
                foreach (var enemy in GameObject.FindGameObjectsWithTag("Enemy"))
                {
                    var grunt = enemy.GetComponent(gruntType);
                    if (grunt == null) continue;
                    var renderer = enemy.GetComponent<SpriteRenderer>();
                    if (!GeometryUtility.TestPlanesAABB(frustum, renderer.bounds)) continue;
                    var animator = enemy.GetComponent(animatorType);
                    var action = (string)actionProperty.GetValue(animator);
                    var frame = (int)frameProperty.GetValue(animator);
                    var state = stateProperty.GetValue(grunt).ToString();
                    var velocity = enemy.GetComponent<Rigidbody2D>().velocity.x;
                    int direction = Mathf.Abs(velocity) > 0.02f ? (velocity > 0 ? 1 : -1) : 0;
                    lastWalkDirection.TryGetValue(enemy, out var previousDirection);
                    lastWalkDirection[enemy] = direction;
                    bool walking = action == "Walk" && (state == "Patrol" || state == "Chase")
                        && direction != 0 && direction == previousDirection;
                    bool biting = action == "Attack" && frame == 1 && state == "Attack";
                    if (!walking && !biting) continue;

                    var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/DeferredAssets/BattleAnimation/Enemies/Grunt/{action}/{frame:00}.png");
                    Assert.That(asset, Is.Not.Null, action);
                    Assert.That(renderer.sprite.texture, Is.SameAs(asset.texture), action);
                    bool right = walking ? direction > 0 : (int)facingProperty.GetValue(grunt) > 0;
                    Assert.That(renderer.flipX, Is.EqualTo(right), $"{action} 的原图向左，仅朝右时应翻转。");
                    if (walking) walker = renderer;
                    else attacker = renderer;
                }
                if (walker != null && attacker != null && !walker.bounds.Intersects(attacker.bounds)) yield break;
            }
            Assert.Fail("未在第 1 关正式波次中同时拍到不重叠的行走及扑咬小墨团。");
        }

        [UnityTest]
        public IEnumerator OfflineRankPanel_NeverDisplaysDemoEntriesAndShowsNetworkRequired()
        {
            yield return SceneManager.LoadSceneAsync("MenuScene", LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameObject.Find("BtnRank").GetComponent<Button>().onClick.Invoke();
            yield return null;

            var rankUi = FindComponent("RankPanelUI");
            Assert.That(rankUi, Is.Not.Null);

            var allTexts = rankUi.GetComponentsInChildren<Text>(true).Select(t => t.text ?? string.Empty).ToArray();
            var demoNames = new[] { "青衫剑客", "墨池行者", "断崖刀客", "竹林散人", "孤烟行者" };
            foreach (var demo in demoNames)
            {
                Assert.That(allTexts.Any(t => t.Contains(demo)), Is.False,
                    $"正式离线路径排行榜不得出现测试演示名“{demo}”。");
            }

            var emptyState = rankUi.GetComponentsInChildren<Text>(true).Single(t => t.name == "EmptyState");
            Assert.That(emptyState.text, Is.EqualTo("需要联网"));
            var myRank = rankUi.GetComponentsInChildren<Text>(true).Single(t => t.name == "MyRank");
            Assert.That(myRank.text, Does.Contain("需要联网"));
            var rankRows = rankUi.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Rank_")).ToArray();
            Assert.That(rankRows, Is.Empty, "离线路径排行榜条目数必须为 0。");

            FindDescendant(rankUi.transform, "BtnCloseRank").GetComponent<Button>().onClick.Invoke();
            yield return null;
        }

        [UnityTest]
        public IEnumerator SettingsGuideDoesNotOverlap_AndStyleScrollUnlocksInFormalPage()
        {
            var goldBefore = PlayerPrefs.GetInt("style_offline_gold", 0);
            var unlockedBefore = PlayerPrefs.GetString("style_unlocked_ids", string.Empty);
            var lastStyleBefore = PlayerPrefs.GetInt("style_last_id", 1);
            PlayerPrefs.SetInt("style_offline_gold", 200);
            PlayerPrefs.DeleteKey("style_unlocked_ids");
            PlayerPrefs.DeleteKey("style_last_id");
            PlayerPrefs.Save();

            try
            {
                yield return SceneManager.LoadSceneAsync("MenuScene", LoadSceneMode.Single);
                yield return null;
                yield return null;

                // 1. 验证设置页“操作说明”标题、说明正文、底部按钮互不重叠
                GameObject.Find("BtnSettings").GetComponent<Button>().onClick.Invoke();
                yield return null;
                var settingsUi = FindComponent("SettingsUI");
                Assert.That(settingsUi, Is.Not.Null);
                Canvas.ForceUpdateCanvases();

                var panelRect = FindDescendant(settingsUi.transform, "SettingsPanel").GetComponent<RectTransform>();
                var ctrlRect = FindDescendant(settingsUi.transform, "CtrlLabel").GetComponent<RectTransform>();
                var guideRect = FindDescendant(settingsUi.transform, "Guide").GetComponent<RectTransform>();
                var closeRect = FindDescendant(settingsUi.transform, "BtnClose").GetComponent<RectTransform>();
                var resetTutRect = FindDescendant(settingsUi.transform, "BtnResetTutorial").GetComponent<RectTransform>();

                var ctrlBounds = BoundsInParent(ctrlRect, panelRect);
                var guideBounds = BoundsInParent(guideRect, panelRect);
                var closeBounds = BoundsInParent(closeRect, panelRect);
                var resetBounds = BoundsInParent(resetTutRect, panelRect);

                Assert.That(ctrlBounds.Overlaps(guideBounds), Is.False, "设置页“操作说明”标题与正文不得重叠。");
                Assert.That(guideBounds.Overlaps(closeBounds), Is.False, "设置页“操作说明”正文与关闭按钮不得重叠。");
                Assert.That(guideBounds.Overlaps(resetBounds), Is.False, "设置页“操作说明”正文与重看指引按钮不得重叠。");

                FindDescendant(settingsUi.transform, "BtnClose").GetComponent<Button>().onClick.Invoke();
                yield return null;

                // 2. 验证正式水墨流派卷轴页可从主菜单打开、套用 ScrollPanel 装裱并支持解锁
                GameObject.Find("BtnStyles").GetComponent<Button>().onClick.Invoke();
                yield return null;
                var styleUi = FindComponent("StyleScrollUI");
                Assert.That(styleUi, Is.Not.Null);
                Assert.That(FindDescendant(styleUi.transform, "StyleListScroll"), Is.Not.Null);
                Assert.That(FindDescendant(styleUi.transform, "StyleDetailScroll"), Is.Not.Null);

                // 选中“毒”流派并点击解封
                FindDescendant(styleUi.transform, "StyleCard_Poison").GetComponent<Button>().onClick.Invoke();
                yield return null;
                FindDescendant(styleUi.transform, "BtnStyleAction").GetComponent<Button>().onClick.Invoke();
                yield return null;

                var isUnlocked = (bool)FindType("StyleUnlockStore")
                    .GetMethod("IsUnlocked", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new[] { Enum.Parse(FindType("CombatStyleID"), "Poison") });
                Assert.That(isUnlocked, Is.True, "在正式流派卷轴页点击解封按钮后应成功解锁该流派。");

                FindDescendant(styleUi.transform, "BtnCloseStyles").GetComponent<Button>().onClick.Invoke();
                yield return null;
                Assert.That(FindComponent("StyleScrollUI"), Is.Null);
            }
            finally
            {
                PlayerPrefs.SetInt("style_offline_gold", goldBefore);
                if (string.IsNullOrEmpty(unlockedBefore)) PlayerPrefs.DeleteKey("style_unlocked_ids");
                else PlayerPrefs.SetString("style_unlocked_ids", unlockedBefore);
                PlayerPrefs.SetInt("style_last_id", lastStyleBefore);
                PlayerPrefs.Save();
            }
        }

        private static void WritePlayerFraming(Camera camera, SpriteRenderer player)
        {
            var frame = player.sprite;
            // 动画器按脚底调整 Pivot，保留原始帧纹理；确认截图不是旧立绘。
            var resource = $"BattleAnimation/Player/Idle/{frame.name}";
            var png = $"Assets/DeferredAssets/{resource}.png";
            var importedFrame = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(png);
            Assert.That(importedFrame, Is.Not.Null, resource);
            Assert.That(frame.texture, Is.SameAs(importedFrame.texture));
            Assert.That(GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera), player.bounds), Is.True);
            var line = FormattableString.Invariant(
                $"{png},{frame.pixelsPerUnit},{Mathf.Abs(player.transform.lossyScale.y)},{camera.orthographicSize * 2f}");
            var path = Path.Combine(Application.dataPath, "..", "Logs", "accept-hud-player-frame.csv");
            File.WriteAllText(path, "asset,ppu,scaleY,cameraHeight\n" + line, new UTF8Encoding(false));
        }

        private static List<ExportedRect> CollectMenuRects(Canvas canvas)
        {
            var root = canvas.GetComponent<RectTransform>();
            return new List<ExportedRect>
            {
                Measure("menu.title_frame", FindDescendant(canvas.transform, "TitleCartouche"), root),
                Measure("menu.seal", FindDescendant(canvas.transform, "TitleSeal"), root),
                Measure("menu.btn_start", FindDescendant(canvas.transform, "BtnStart"), root),
                Measure("menu.btn_1", FindDescendant(canvas.transform, "BtnStageSelect"), root),
                Measure("menu.btn_2", FindDescendant(canvas.transform, "BtnTalent"), root),
                Measure("menu.btn_3", FindDescendant(canvas.transform, "BtnAchievement"), root),
                Measure("menu.btn_4", FindDescendant(canvas.transform, "BtnRank"), root)
            };
        }

        private static List<ExportedRect> CollectHudRects(Canvas canvas)
        {
            var root = canvas.GetComponent<RectTransform>();
            return new List<ExportedRect>
            {
                Measure("hud.avatar", FindDescendant(canvas.transform, "AvatarCluster"), root),
                Measure("hud.hp", FindDescendant(canvas.transform, "HPBar"), root),
                Measure("hud.qi", FindDescendant(canvas.transform, "StaminaBar"), root),
                Measure("hud.wave", FindDescendant(canvas.transform, "WaveObjectiveView"), root),
                Measure("hud.pause", FindDescendant(canvas.transform, "BtnPause"), root),
                Measure("hud.joystick", FindDescendant(canvas.transform, "VirtualJoystick"), root),
                Measure("hud.exp_seal", FindDescendant(canvas.transform, "LevelSeal"), root),
                Measure("hud.exp_bar", FindDescendant(canvas.transform, "ExpBar"), root)
            };
        }

        private static List<ExportedRect> CollectLevelsRects(Canvas canvas)
        {
            var root = canvas.GetComponent<RectTransform>();
            return new List<ExportedRect>
            {
                Measure("levels.title", FindDescendant(canvas.transform, "ChapterTitleScroll"), root),
                Measure("levels.back", FindDescendant(canvas.transform, "BtnBackStageSelect"), root),
                Measure("levels.node_1", FindDescendant(canvas.transform, "StageNode_1"), root, includeCenter: true),
                Measure("levels.node_2", FindDescendant(canvas.transform, "StageNode_2"), root, includeCenter: true),
                Measure("levels.node_3", FindDescendant(canvas.transform, "StageNode_3"), root, includeCenter: true),
                Measure("levels.node_4", FindDescendant(canvas.transform, "StageNode_4"), root, includeCenter: true),
                Measure("levels.node_5", FindDescendant(canvas.transform, "StageNode_5"), root, includeCenter: true)
            };
        }

        private static List<ExportedRect> CollectVictoryRects(Canvas canvas)
        {
            var root = canvas.GetComponent<RectTransform>();
            return new List<ExportedRect>
            {
                Measure("victory.panel", FindDescendant(canvas.transform, "ResultPanel"), root),
                Measure("victory.title", FindDescendant(canvas.transform, "TitleCartouche"), root),
                Measure("victory.seal", FindDescendant(canvas.transform, "ResultSeal"), root),
                Measure("victory.btn_next", FindDescendant(canvas.transform, "BtnNextStage"), root),
                Measure("victory.btn_retry", FindDescendant(canvas.transform, "BtnRestart"), root),
                Measure("victory.btn_back", FindDescendant(canvas.transform, "BtnMainMenu"), root)
            };
        }

        private static ExportedRect Measure(string key, GameObject go, RectTransform canvasRoot, bool includeCenter = false)
        {
            Assert.That(go, Is.Not.Null, $"布局导出未找到元素 {key}。");
            var rt = go.GetComponent<RectTransform>();
            var layoutType = FindType("InkUiLayout");
            var method = layoutType.GetMethod("GetScreenPercentRect", BindingFlags.Public | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            var vec = (Vector4)method.Invoke(null, new object[] { rt, canvasRoot });
            return new ExportedRect
            {
                Key = key,
                X0 = vec.x,
                Y0 = vec.y,
                X1 = vec.z,
                Y1 = vec.w,
                IncludeCenter = includeCenter
            };
        }

        private static void AssertLayoutsMatchBetweenResolutions(List<ExportedRect> r960, List<ExportedRect> r1920, string scope)
        {
            Assert.That(r960.Count, Is.EqualTo(r1920.Count));
            for (int i = 0; i < r960.Count; i++)
            {
                Assert.That(Mathf.Abs(r960[i].X0 - r1920[i].X0), Is.LessThanOrEqualTo(0.25f), $"{scope}/{r960[i].Key} x0 跨分辨率漂移");
                Assert.That(Mathf.Abs(r960[i].Y0 - r1920[i].Y0), Is.LessThanOrEqualTo(0.25f), $"{scope}/{r960[i].Key} y0 跨分辨率漂移");
                Assert.That(Mathf.Abs(r960[i].X1 - r1920[i].X1), Is.LessThanOrEqualTo(0.25f), $"{scope}/{r960[i].Key} x1 跨分辨率漂移");
                Assert.That(Mathf.Abs(r960[i].Y1 - r1920[i].Y1), Is.LessThanOrEqualTo(0.25f), $"{scope}/{r960[i].Key} y1 跨分辨率漂移");
            }
        }

        private static void AssertMenuWithinSpec(List<ExportedRect> rects)
        {
            var map = rects.ToDictionary(r => r.Key);
            AssertRectClose(map["menu.title_frame"], 41.7f, 0.0f, 95.8f, 40.0f);
            AssertRectClose(map["menu.seal"], 93.8f, 5.9f, 97.5f, 19.3f);
            AssertRectClose(map["menu.btn_start"], 57.5f, 42.2f, 89.2f, 55.6f);
            AssertRectClose(map["menu.btn_1"], 64.8f, 58.5f, 81.3f, 63.7f);
            AssertRectClose(map["menu.btn_2"], 64.8f, 65.9f, 81.3f, 71.1f);
            AssertRectClose(map["menu.btn_3"], 64.8f, 73.6f, 81.3f, 78.8f);
            AssertRectClose(map["menu.btn_4"], 64.8f, 81.0f, 81.3f, 86.2f);
        }

        private static void AssertHudWithinSpec(List<ExportedRect> rects)
        {
            var map = rects.ToDictionary(r => r.Key);
            AssertRectClose(map["hud.avatar"], 2.1f, 3.7f, 7.1f, 14.1f);
            AssertRectClose(map["hud.hp"], 7.7f, 4.4f, 29.6f, 8.6f);
            AssertRectClose(map["hud.qi"], 7.7f, 9.6f, 28.3f, 13.6f);
            AssertRectClose(map["hud.wave"], 36.7f, 3.3f, 63.3f, 13.0f);
            AssertRectClose(map["hud.pause"], 92.7f, 3.7f, 98.2f, 13.3f);
            AssertRectClose(map["hud.joystick"], 2.5f, 68.1f, 18.8f, 94.8f);
            AssertRectClose(map["hud.exp_seal"], 27.8f, 88.9f, 31.3f, 95.6f);
            AssertRectClose(map["hud.exp_bar"], 31.5f, 90.7f, 73.3f, 94.1f);
        }

        private static void AssertLevelsWithinSpec(List<ExportedRect> rects)
        {
            var map = rects.ToDictionary(r => r.Key);
            AssertRectClose(map["levels.title"], 31.0f, 6.2f, 68.5f, 17.8f);
            AssertRectClose(map["levels.back"], 7.5f, 5.9f, 12.5f, 11.9f);
            AssertCenterClose(map["levels.node_1"], 13.75f, 51.9f);
            AssertCenterClose(map["levels.node_2"], 32.50f, 54.0f);
            AssertCenterClose(map["levels.node_3"], 48.75f, 48.1f);
            AssertCenterClose(map["levels.node_4"], 67.00f, 50.0f);
            AssertCenterClose(map["levels.node_5"], 85.00f, 51.0f);
        }

        private static void AssertVictoryWithinSpec(List<ExportedRect> rects)
        {
            var map = rects.ToDictionary(r => r.Key);
            AssertRectClose(map["victory.panel"], 40.8f, 31.9f, 98.3f, 94.8f);
            AssertRectClose(map["victory.title"], 53.3f, 22.2f, 85.8f, 41.5f);
            AssertRectClose(map["victory.seal"], 81.3f, 21.5f, 84.6f, 29.6f);
            AssertRectClose(map["victory.btn_next"], 60.2f, 75.9f, 81.0f, 85.9f);
            AssertRectClose(map["victory.btn_retry"], 45.8f, 81.8f, 58.3f, 88.1f);
            AssertRectClose(map["victory.btn_back"], 83.1f, 81.8f, 95.6f, 88.1f);
        }

        private static void AssertRectClose(ExportedRect actual, float x0, float y0, float x1, float y1)
        {
            Assert.That(Mathf.Abs(actual.X0 - x0), Is.LessThanOrEqualTo(MaxAllowedDeviationPct), $"{actual.Key}.x0={actual.X0:F2} vs {x0:F2}");
            Assert.That(Mathf.Abs(actual.Y0 - y0), Is.LessThanOrEqualTo(MaxAllowedDeviationPct), $"{actual.Key}.y0={actual.Y0:F2} vs {y0:F2}");
            Assert.That(Mathf.Abs(actual.X1 - x1), Is.LessThanOrEqualTo(MaxAllowedDeviationPct), $"{actual.Key}.x1={actual.X1:F2} vs {x1:F2}");
            Assert.That(Mathf.Abs(actual.Y1 - y1), Is.LessThanOrEqualTo(MaxAllowedDeviationPct), $"{actual.Key}.y1={actual.Y1:F2} vs {y1:F2}");
        }

        private static void AssertCenterClose(ExportedRect actual, float cx, float cy)
        {
            Assert.That(Mathf.Abs(actual.Cx - cx), Is.LessThanOrEqualTo(MaxAllowedDeviationPct), $"{actual.Key}.cx={actual.Cx:F2} vs {cx:F2}");
            Assert.That(Mathf.Abs(actual.Cy - cy), Is.LessThanOrEqualTo(MaxAllowedDeviationPct), $"{actual.Key}.cy={actual.Cy:F2} vs {cy:F2}");
        }

        private static void WriteLayoutJson(string fileName, List<ExportedRect> rects)
        {
            var logsDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(logsDir);
            var sb = new StringBuilder();
            sb.AppendLine("{");
            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];
                string comma = i < rects.Count - 1 ? "," : string.Empty;
                if (r.IncludeCenter)
                {
                    sb.AppendLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "  \"{0}\": {{ \"x0\": {1:F2}, \"y0\": {2:F2}, \"x1\": {3:F2}, \"y1\": {4:F2}, \"cx\": {5:F2}, \"cy\": {6:F2} }}{7}",
                        r.Key, r.X0, r.Y0, r.X1, r.Y1, r.Cx, r.Cy, comma));
                }
                else
                {
                    sb.AppendLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "  \"{0}\": {{ \"x0\": {1:F2}, \"y0\": {2:F2}, \"x1\": {3:F2}, \"y1\": {4:F2} }}{5}",
                        r.Key, r.X0, r.Y0, r.X1, r.Y1, comma));
                }
            }
            sb.AppendLine("}");
            File.WriteAllText(Path.Combine(logsDir, fileName), sb.ToString(), new UTF8Encoding(false));
        }

        private static IEnumerator MeasureAndCapture(
            Canvas canvas,
            Camera camera,
            int width,
            int height,
            string pngFileName,
            Action onCanvasResized,
            Action onMeasure,
            IEnumerator beforeCapture = null,
            Action<Texture2D> onPixels = null)
        {
            Assert.That(canvas, Is.Not.Null);
            Assert.That(camera, Is.Not.Null);

            var origMode = canvas.renderMode;
            var origCam = canvas.worldCamera;
            var origPlane = canvas.planeDistance;
            var origTarget = camera.targetTexture;
            var origActive = RenderTexture.active;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            Texture2D tex = null;
            try
            {
                rt.Create();
                camera.targetTexture = rt;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = Mathf.Max(1f, camera.nearClipPlane + 0.1f);
                Canvas.ForceUpdateCanvases();
                yield return null;

                onCanvasResized?.Invoke();
                Canvas.ForceUpdateCanvases();
                yield return null;

                if (beforeCapture != null) yield return beforeCapture;
                onMeasure?.Invoke();

                if (!string.IsNullOrEmpty(pngFileName))
                {
                    var logsDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
                    Directory.CreateDirectory(logsDir);
                    tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                    RenderTexture.active = rt;
                    camera.Render();
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                    tex.Apply(false, false);
                    onPixels?.Invoke(tex);
                    var bytes = EncodePng(tex);
                    var outputPath = Path.Combine(logsDir, pngFileName);
                    File.WriteAllBytes(outputPath, bytes);
                    Assert.That(File.Exists(outputPath), Is.True);
                    Assert.That(bytes.Length, Is.GreaterThan(8192), $"{pngFileName} 截图过小。");
                }
            }
            finally
            {
                camera.targetTexture = origTarget;
                RenderTexture.active = origActive;
                canvas.renderMode = origMode;
                canvas.worldCamera = origCam;
                canvas.planeDistance = origPlane;
                Canvas.ForceUpdateCanvases();
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static BattleSettlementResult CreateSettlementResult(BattleSettlementState state, int gold, int exp)
        {
            var result = new BattleSettlementResult();
            typeof(BattleSettlementResult).GetProperty("State", InstanceFlags).SetValue(result, state);
            typeof(BattleSettlementResult).GetProperty("RewardGold", InstanceFlags).SetValue(result, gold);
            typeof(BattleSettlementResult).GetProperty("RewardExp", InstanceFlags).SetValue(result, exp);
            return result;
        }

        private static void SnapModalVisible(Component owner)
        {
            var modal = owner.GetComponentInChildren(FindType("InkModal"), true);
            if (modal != null) Invoke(modal, "SnapVisible");
        }

        private static Rect BoundsInParent(RectTransform child, RectTransform parent)
        {
            var corners = new Vector3[4];
            child.GetWorldCorners(corners);
            var first = parent.InverseTransformPoint(corners[0]);
            var min = new Vector2(first.x, first.y);
            var max = min;
            for (int i = 1; i < corners.Length; i++)
            {
                var pt = parent.InverseTransformPoint(corners[i]);
                min = Vector2.Min(min, pt);
                max = Vector2.Max(max, pt);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static byte[] EncodePng(Texture2D texture)
        {
            var type = Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule", false);
            var method = type.GetMethod("EncodeToPNG", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(Texture2D) }, null);
            return (byte[])method.Invoke(null, new object[] { texture });
        }

        private static GameObject FindDescendant(Transform root, string name)
        {
            return root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == name)
                ?.gameObject;
        }

        private static Component FindComponent(string typeName)
        {
            return Resources.FindObjectsOfTypeAll<Component>()
                .FirstOrDefault(c => c != null && c.gameObject.scene.IsValid() && c.GetType().Name == typeName);
        }

        private static Type FindType(string name)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(name))
                .FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, $"Type '{name}' not found.");
            return type;
        }

        private static object Invoke(Component target, string methodName, params object[] args)
        {
            var methods = target.GetType().GetMethods(InstanceFlags).Where(m => m.Name == methodName).ToArray();
            var match = methods.FirstOrDefault(m => m.GetParameters().Length == args.Length) ?? methods.FirstOrDefault();
            Assert.That(match, Is.Not.Null, $"Method '{methodName}' not found on {target.GetType().Name}.");
            return match.Invoke(target, args);
        }
    }
}
