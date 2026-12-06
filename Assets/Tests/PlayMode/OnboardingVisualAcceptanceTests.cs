using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.Gameplay;
using Game.Gameplay.Onboarding;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// 新手引导 16 步全流程接线验收与 1920x1080 水墨截图录制：
    /// 1. 新存档从主菜单启程 -> 1-1 初阵四步（含触屏）-> 升级三选一 -> 换流派 -> 精英 -> 墨兽 -> 低血量
    ///    -> 1-1 通关首获天赋点 -> 点亮天赋 -> 解封流派 -> 成就 -> 首章通关 -> 无尽入口；
    /// 2. 每步至少输出一张 1920x1080 合成截图到 docs/onboarding-shots/；
    /// 3. 校验字体（Calligraphy 20px >= 18px）、零报错、不阻塞、自动游玩期间隐藏且不写进度。
    /// </summary>
    public sealed class OnboardingVisualAcceptanceTests
    {
        private const int ShotWidth = 1920;
        private const int ShotHeight = 1080;
        private const BindingFlags AllInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator FullOnboardingFlow_CapturesAll16StepsAt1920x1080()
        {
            var shotsDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "onboarding-shots"));
            Directory.CreateDirectory(shotsDir);

            var errors = new List<string>();
            Application.LogCallback onLog = (cond, trace, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                {
                    errors.Add($"{type}: {cond}");
                }
            };
            Application.logMessageReceived += onLog;

            SetStatic("InkTouchControls", "ForceMobileChrome", false);
            ResetOnboardingAndProgress();

            try
            {
                // ====== 1. 新存档首次进入主菜单 -> MainMenu ======
                yield return LoadScene("MenuScene");
                yield return WaitFrames(3);

                var host = GetOnboardingHost();
                var director = GetDirector(host);
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.MainMenu), "新档进主菜单应展示启程提示。");
                AssertOverlayTypographyAndNoMissingGlyphs(GetMetaOverlay(host));
                yield return CaptureComposite(Path.Combine(shotsDir, "01-main-menu.png"), GetMetaOverlay(host));

                // 点击开始战斗 -> 启程完成 -> 打开选关
                var startBtn = GameObject.Find("BtnStart")?.GetComponent<Button>();
                Assert.That(startBtn, Is.Not.Null);
                startBtn.onClick.Invoke();
                yield return WaitFrames(2);
                Assert.That(IsOnboardingKeySeen("menu.first"), Is.True, "点击开始战斗后应记录 menu.first。");

                // 从选关确认进入 1-1
                var enterBtn = GameObject.Find("BtnEnterStage")?.GetComponent<Button>();
                Assert.That(enterBtn, Is.Not.Null);
                LevelRunContext.Select(1);
                yield return LoadScene("BattleScene");
                yield return WaitFrames(4);

                var battleOverlay = GetBattleOverlay();
                Assert.That(battleOverlay, Is.Not.Null, "战斗场景应挂载 OnboardingOverlayView。");

                // 暂停刷怪协程避免截图过程中玩家被打死或怪把画面搅乱，按步骤精确控制事件
                var spawner = FindComponent("WaveSpawner");
                Assert.That(spawner, Is.Not.Null);
                ((MonoBehaviour)spawner).StopAllCoroutines();

                // ====== 2. 初阵四步：Move（键盘 + 触屏）======
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.Move), "第 1 关开局应提示移动。");
                AssertOverlayTypographyAndNoMissingGlyphs(battleOverlay);
                yield return CaptureComposite(Path.Combine(shotsDir, "02-move-keyboard.png"), battleOverlay);

                SetStatic("InkTouchControls", "ForceMobileChrome", true);
                yield return WaitFrames(3);
                Assert.That(GameObject.Find("GestureHints"), Is.Null, "触屏模式不应显示旧的右上角手势文字残留。");
                AssertOverlayTypographyAndNoMissingGlyphs(battleOverlay);
                yield return CaptureComposite(Path.Combine(shotsDir, "02b-move-touch.png"), battleOverlay);
                SetStatic("InkTouchControls", "ForceMobileChrome", false);
                yield return WaitFrames(2);

                // 完成移动（0.65s 输入 + 0.85s 完成停留） -> Attack
                director.ObserveTutorialInput(1f, false, false, false, 0.65f);
                Assert.That(director.IsTutorialLingering, Is.True, "移动达标后应进入已成停留态。");
                director.ObserveTutorialInput(0f, false, false, false, 0.9f);
                yield return WaitFrames(2);

                // ====== 3. Attack ======
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.Attack));
                yield return CaptureComposite(Path.Combine(shotsDir, "03-attack.png"), battleOverlay);

                director.ObserveTutorialInput(0f, true, false, false, 0.05f);
                director.ObserveTutorialInput(0f, false, false, false, 0.9f);
                yield return WaitFrames(2);

                // ====== 4. Dash ======
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.Dash));
                yield return CaptureComposite(Path.Combine(shotsDir, "04-dash.png"), battleOverlay);

                director.ObserveTutorialInput(0f, false, true, false, 0.05f);
                director.ObserveTutorialInput(0f, false, false, false, 0.9f);
                yield return WaitFrames(2);

                // ====== 5. Parry ======
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.Parry));
                yield return CaptureComposite(Path.Combine(shotsDir, "05-parry.png"), battleOverlay);

                director.ObserveTutorialInput(0f, false, false, true, 0.05f);
                director.ObserveTutorialInput(0f, false, false, false, 0.9f);
                yield return WaitFrames(2);
                Assert.That(IsOnboardingKeySeen("tutorial.parry"), Is.True, "初阵四步全部完成后应写盘。");

                // ====== 6. 升级三选一 FirstUpgrade ======
                var upgradeManager = FindComponent("UpgradeManager");
                Assert.That(upgradeManager, Is.Not.Null);
                var levelUpUi = upgradeManager.GetType().GetField("levelUpUI").GetValue(upgradeManager) as Component;
                Assert.That(levelUpUi, Is.Not.Null);
                var playerObj = GameObject.FindGameObjectWithTag("Player");
                var stats = playerObj.GetComponent(ClientType("CharacterStats"));
                int expNeeded = (int)stats.GetType().GetProperty("ExpToNextLevel").GetValue(stats);
                Invoke(stats, "AddExp", Mathf.Max(1, expNeeded));
                yield return WaitFrames(3);
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.FirstUpgrade), "升级弹出三选一时应展示 FirstUpgrade。");
                yield return CaptureComposite(Path.Combine(shotsDir, "06-first-upgrade.png"), battleOverlay);

                int safety = 0;
                while ((bool)levelUpUi.GetType().GetProperty("IsOpen").GetValue(levelUpUi) && safety++ < 10)
                {
                    Invoke(levelUpUi, "TrySelectFirstOption");
                    yield return WaitFrames(2);
                }
                Assert.That(IsOnboardingKeySeen("battle.upgrade"), Is.True);

                // ====== 7. 换流派与蓄力 FirstStyleSwitch ======
                var styleUnlockStore = ClientType("StyleUnlockStore");
                styleUnlockStore.GetMethod("SetOfflineGold", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { 200 });
                var styleEnum = ClientType("CombatStyleID");
                var poisonStyle = Enum.Parse(styleEnum, "Poison");
                var tryUnlockArgs = new object[] { poisonStyle, null };
                styleUnlockStore.GetMethod("TryUnlock", BindingFlags.Public | BindingFlags.Static).Invoke(null, tryUnlockArgs);

                var styleMgr = ClientType("StyleManager").GetProperty("Instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
                Invoke(styleMgr, "SwitchStyle", poisonStyle);
                Invoke(styleMgr, "AddSpecialResource", 40);
                director.NotifyStyleSwitched();
                yield return WaitFrames(2);
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.FirstStyleSwitch));
                yield return CaptureComposite(Path.Combine(shotsDir, "07-first-style-switch.png"), battleOverlay);
                director.TickVisibleHint(3.2f);
                yield return WaitFrames(2);

                // ====== 8. 精英现身 FirstElite ======
                var spawnMethod = spawner.GetType().GetMethod("SpawnEnemyAt", AllInstance);
                var entryType = ClientType("EnemySpawnEntry");
                var eliteEntry = Activator.CreateInstance(entryType);
                entryType.GetField("enemyType").SetValue(eliteEntry, "elite");
                Vector3 elitePos = playerObj.transform.position + new Vector3(2.2f, 0f, 0f);
                spawnMethod.Invoke(spawner, new object[] { eliteEntry, (Vector3?)elitePos });
                yield return WaitFrames(3);
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.FirstElite));
                yield return CaptureComposite(Path.Combine(shotsDir, "08-first-elite.png"), battleOverlay);
                director.TickVisibleHint(3.2f);
                yield return WaitFrames(2);

                // ====== 9. 墨兽登场 FirstBoss ======
                var bossEntry = Activator.CreateInstance(entryType);
                entryType.GetField("enemyType").SetValue(bossEntry, "boss");
                Vector3 bossPos = playerObj.transform.position + new Vector3(2.8f, 0f, 0f);
                spawnMethod.Invoke(spawner, new object[] { bossEntry, (Vector3?)bossPos });
                yield return WaitFrames(3);
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.FirstBoss));
                yield return CaptureComposite(Path.Combine(shotsDir, "09-first-boss.png"), battleOverlay);
                director.TickVisibleHint(3.2f);
                yield return WaitFrames(2);

                // ====== 10. 濒危 LowHealth ======
                int maxHp = (int)stats.GetType().GetField("maxHp").GetValue(stats);
                int curHp = (int)stats.GetType().GetField("currentHp").GetValue(stats);
                int payAmount = Mathf.Max(1, curHp - Mathf.Max(1, maxHp / 5));
                Invoke(stats, "PayHealth", payAmount);
                yield return WaitFrames(2);
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.LowHealth));
                yield return CaptureComposite(Path.Combine(shotsDir, "10-low-health.png"), battleOverlay);
                director.TickVisibleHint(3.2f);
                yield return WaitFrames(2);

                // ====== 11. 1-1 通关首获天赋点 -> 返回主菜单 FirstTalentPoint ======
                ClientType("LevelAccess").GetMethod("CommitVictory", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { 1 });
                var talentMgr = ClientType("TalentManager").GetProperty("Instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
                Invoke(talentMgr, "AddBattleTalentPoints", 3, false);
                director.NotifyTalentPointGained();
                Invoke(host, "EndBattleRun");

                yield return LoadScene("MenuScene");
                yield return WaitFrames(3);
                var metaOverlay = GetMetaOverlay(host);
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.FirstTalentPoint), "1-1 通关获天赋点回主菜单应指天赋按钮。");
                yield return CaptureComposite(Path.Combine(shotsDir, "11-first-talent-point.png"), metaOverlay);

                // ====== 12. 点亮天赋 TalentTree ======
                GameObject.Find("BtnTalent").GetComponent<Button>().onClick.Invoke();
                yield return WaitFrames(3);
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.TalentTree), "打开天赋树且有可学节点应展示 TalentTree。");
                var talentUi = FindComponent("TalentTreeUI");
                Assert.That(talentUi, Is.Not.Null);
                Invoke(talentUi, "SelectTalent", "sword_edge");
                yield return WaitFrames(2);
                yield return CaptureComposite(Path.Combine(shotsDir, "12-talent-tree.png"), metaOverlay);

                // 实际点击研习点亮一个节点 -> 完成 TalentTree
                GameObject.Find("BtnLearnTalent").GetComponent<Button>().onClick.Invoke();
                yield return WaitFrames(2);
                Assert.That(IsOnboardingKeySeen("meta.talenttree"), Is.True, "点亮天赋后应记录 meta.talenttree。");
                GameObject.Find("BtnCloseTalent").GetComponent<Button>().onClick.Invoke();
                yield return WaitFrames(2);

                // ====== 13. 解封流派 StyleUnlocked ======
                GameObject.Find("BtnStyles").GetComponent<Button>().onClick.Invoke();
                yield return WaitFrames(3);
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.StyleUnlocked), "在流派卷轴页应展示 StyleUnlocked 并指新流派卡。");
                yield return CaptureComposite(Path.Combine(shotsDir, "13-style-unlocked.png"), metaOverlay);
                director.TickVisibleHint(3.2f);
                yield return WaitFrames(2);
                GameObject.Find("BtnCloseStyles").GetComponent<Button>().onClick.Invoke();
                yield return WaitFrames(2);

                // ====== 14. 初成一功 Achievement ======
                var achMgr = ClientType("AchievementManager").GetProperty("ExistingInstance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                if (achMgr != null)
                {
                    Invoke(achMgr, "AddProgress", "kill_100", 100);
                }
                else
                {
                    director.NotifyAchievementCompleted();
                }
                yield return WaitFrames(2);
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.Achievement), "成就达成后主菜单应指向成就按钮。");
                yield return CaptureComposite(Path.Combine(shotsDir, "14-achievement.png"), metaOverlay);

                GameObject.Find("BtnAchievement").GetComponent<Button>().onClick.Invoke();
                yield return WaitFrames(2);
                Assert.That(IsOnboardingKeySeen("meta.achievement"), Is.True);
                GameObject.Find("BtnCloseAchievement").GetComponent<Button>().onClick.Invoke();
                yield return WaitFrames(2);

                // ====== 15. 首章通关 ChapterCleared ======
                ClientType("LevelAccess").GetMethod("CommitVictory", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, new object[] { 5 });
                director.NotifyChapterCleared(1);
                yield return WaitFrames(2);
                GameObject.Find("BtnStageSelect").GetComponent<Button>().onClick.Invoke();
                yield return WaitFrames(3);
                var stageUi = FindComponent("StageSelectUI");
                Assert.That(stageUi, Is.Not.Null);
                Invoke(stageUi, "SelectChapter", 2);
                yield return WaitFrames(3);
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.ChapterCleared));
                yield return CaptureComposite(Path.Combine(shotsDir, "15-chapter-cleared.png"), metaOverlay);
                director.TickVisibleHint(3.2f);
                yield return WaitFrames(2);
                GameObject.Find("BtnBackStageSelect").GetComponent<Button>().onClick.Invoke();
                yield return WaitFrames(2);

                // ====== 16. 无尽入口 EndlessUnlocked（无 BtnEndless 控件时优雅回落仅显示纸条不报错） ======
                director.NotifyEndlessUnlocked();
                yield return WaitFrames(2);
                Assert.That(director.CurrentHint?.Id, Is.EqualTo(OnboardingStepId.EndlessUnlocked));
                yield return CaptureComposite(Path.Combine(shotsDir, "16-endless-unlocked.png"), metaOverlay);

                Assert.That(errors, Is.Empty, "全流程不得产生任何 Error/Exception：\n" + string.Join("\n", errors));
            }
            finally
            {
                Application.logMessageReceived -= onLog;
                SetStatic("InkTouchControls", "ForceMobileChrome", false);
                LevelRunContext.ResetSelection();
                Time.timeScale = 1f;
            }
        }

        [UnityTest]
        public IEnumerator AutomatedBattle_HidesOnboardingAndNeverPersistsProgress()
        {
            ResetOnboardingAndProgress();
            LevelRunContext.Select(1);
            yield return LoadScene("BattleScene");
            yield return WaitFrames(3);

            var player = GameObject.FindGameObjectWithTag("Player");
            var input = player.GetComponent(ClientType("InputMediator"));
            var host = GetOnboardingHost();
            var director = GetDirector(host);

            // 模拟自动游玩注入脚本输入
            var supplierField = input.GetType().GetField("ScriptedInputSupplier");
            var scriptedType = ClientType("ScriptedBattleInput");
            var genericFuncType = typeof(Func<>).MakeGenericType(scriptedType);
            var del = Delegate.CreateDelegate(
                genericFuncType,
                new ScriptedInputHolder(scriptedType),
                typeof(ScriptedInputHolder).GetMethod(nameof(ScriptedInputHolder.Supply)).MakeGenericMethod(scriptedType));
            supplierField.SetValue(input, del);

            yield return WaitFrames(8);

            Assert.That((bool)host.GetType().GetProperty("IsAutomated").GetValue(host), Is.True, "注入脚本输入后应进入自动化模式。");
            Assert.That(director.CurrentHint, Is.Null, "自动游玩期间当前提示必须为空（隐藏）。");
            Assert.That(IsOnboardingKeySeen("tutorial.move"), Is.False, "自动游玩期间不得写入引导进度键。");
            Assert.That(LevelProgressStore.SavedTutorialStep, Is.EqualTo(0), "自动游玩期间不得写入旧初阵进度。");

            supplierField.SetValue(input, null);
            LevelRunContext.ResetSelection();
        }

        private sealed class ScriptedInputHolder
        {
            private readonly Type _type;
            public ScriptedInputHolder(Type type) => _type = type;
            public T Supply<T>()
            {
                object boxed = Activator.CreateInstance(_type);
                _type.GetField("Move").SetValue(boxed, 1f);
                return (T)boxed;
            }
        }

        private static void AssertOverlayTypographyAndNoMissingGlyphs(Component overlay)
        {
            Assert.That(overlay, Is.Not.Null);
            var hintText = overlay.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "Hint");
            Assert.That(hintText, Is.Not.Null);
            Assert.That(hintText.fontSize, Is.GreaterThanOrEqualTo(18), "提示纸条字号不得小于 18px。");
            Assert.That(hintText.font, Is.Not.Null);
            Assert.That(hintText.font.name, Is.EqualTo("MaShanZheng-Regular"), "提示纸条文字应使用 Calligraphy 角色（马善政楷书）。");
            foreach (char c in hintText.text)
            {
                if (char.IsWhiteSpace(c)) continue;
                Assert.That(hintText.font.HasCharacter(c), Is.True, $"字体缺少字符 '{c}'（文本：{hintText.text}）");
            }
        }

        private static IEnumerator CaptureComposite(string outputPath, Component activeOverlay)
        {
            var cam = Camera.main;
            GameObject tempCamObj = null;
            if (cam == null)
            {
                tempCamObj = new GameObject("[OnboardingShotCamera]");
                cam = tempCamObj.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5.4f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.95f, 0.93f, 0.88f, 1f);
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 100f;
            }

            var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>()
                .Where(c => c != null && c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay)
                .OrderBy(c => c.sortingOrder)
                .ToList();

            var backups = new List<(Canvas c, RenderMode mode, Camera cam, float plane)>(canvases.Count);
            var origTarget = cam.targetTexture;
            var origActive = RenderTexture.active;
            var origNear = cam.nearClipPlane;
            var origFar = cam.farClipPlane;
            var rt = new RenderTexture(ShotWidth, ShotHeight, 24, RenderTextureFormat.ARGB32);
            Texture2D tex = null;

            try
            {
                rt.Create();
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = Mathf.Max(100f, cam.farClipPlane);
                cam.targetTexture = rt;

                int count = canvases.Count;
                for (int i = 0; i < count; i++)
                {
                    var c = canvases[i];
                    backups.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    // sortingOrder 越高 planeDistance 越小（越靠前）
                    float t = count <= 1 ? 0f : i / (float)(count - 1);
                    c.planeDistance = Mathf.Lerp(8f, 1f, t);
                }

                Canvas.ForceUpdateCanvases();
                yield return null;

                if (activeOverlay != null)
                {
                    Invoke(activeOverlay, "SnapVisibleForCapture");
                }
                Canvas.ForceUpdateCanvases();
                yield return null;

                AssertStripMarginsAndTextFit(activeOverlay, outputPath);

                tex = new Texture2D(ShotWidth, ShotHeight, TextureFormat.RGBA32, false);
                RenderTexture.active = rt;
                cam.Render();
                tex.ReadPixels(new Rect(0, 0, ShotWidth, ShotHeight), 0, 0, false);
                tex.Apply(false, false);

                var bytes = EncodePng(tex);
                File.WriteAllBytes(outputPath, bytes);
                Assert.That(File.Exists(outputPath), Is.True, outputPath);
                Assert.That(bytes.Length, Is.GreaterThan(8192), $"截图过小：{outputPath}");
            }
            finally
            {
                cam.targetTexture = origTarget;
                cam.nearClipPlane = origNear;
                cam.farClipPlane = origFar;
                RenderTexture.active = origActive;

                for (int i = 0; i < backups.Count; i++)
                {
                    var b = backups[i];
                    if (b.c != null)
                    {
                        b.c.renderMode = b.mode;
                        b.c.worldCamera = b.cam;
                        b.c.planeDistance = b.plane;
                    }
                }
                Canvas.ForceUpdateCanvases();

                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                if (tempCamObj != null) UnityEngine.Object.DestroyImmediate(tempCamObj);
            }
        }

        private static void AssertStripMarginsAndTextFit(Component overlay, string outputPath)
        {
            if (overlay == null)
            {
                return;
            }

            var canvas = overlay.GetComponentInChildren<Canvas>(true);
            var canvasRt = canvas != null ? canvas.GetComponent<RectTransform>() : null;
            var strip = overlay.GetComponentsInChildren<RectTransform>(true)
                .FirstOrDefault(rt => rt.name == "TutorialStrip");
            var hintText = overlay.GetComponentsInChildren<Text>(true)
                .FirstOrDefault(t => t.name == "Hint");
            if (canvasRt == null || strip == null || !strip.gameObject.activeInHierarchy || hintText == null)
            {
                return;
            }

            float scaleTo1080p = ShotWidth / Mathf.Max(1f, canvasRt.rect.width);
            float leftPx = strip.anchoredPosition.x * scaleTo1080p;
            float rightMarginPx = (canvasRt.rect.width - (strip.anchoredPosition.x + strip.rect.width)) * scaleTo1080p;
            Assert.That(leftPx, Is.GreaterThanOrEqualTo(24f - 0.5f),
                $"引导纸条左边距不足 24px（1920x1080）：实际 {leftPx:F1}px ({outputPath})");
            Assert.That(rightMarginPx, Is.GreaterThanOrEqualTo(24f - 0.5f),
                $"引导纸条右边距不足 24px（1920x1080）：实际 {rightMarginPx:F1}px ({outputPath})");

            float hintAvailableWidth = hintText.rectTransform.rect.width;
            Assert.That(hintText.preferredWidth, Is.LessThanOrEqualTo(hintAvailableWidth + 1f),
                $"引导正文宽度 {hintText.preferredWidth:F1} 超过纸条文本区宽度 {hintAvailableWidth:F1}（文本：{hintText.text}，{outputPath}）");
        }

        private static void ResetOnboardingAndProgress()
        {
            ClientType("OnboardingHost").GetMethod("ResetStaticState", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, null);
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            LevelRunContext.ResetSelection();
            var talentMgr = FindComponent("TalentManager");
            if (talentMgr != null) UnityEngine.Object.DestroyImmediate(talentMgr.gameObject);
            var styleMgr = FindComponent("StyleManager");
            if (styleMgr != null) UnityEngine.Object.DestroyImmediate(styleMgr.gameObject);
        }

        private static bool IsOnboardingKeySeen(string onceKey)
        {
            return PlayerPrefs.GetInt("jian.onboarding." + onceKey, 0) != 0;
        }

        private static Component GetOnboardingHost()
        {
            var hostType = ClientType("OnboardingHost");
            return (Component)hostType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
        }

        private static OnboardingDirector GetDirector(Component host)
        {
            return (OnboardingDirector)host.GetType().GetProperty("Director", BindingFlags.Public | BindingFlags.Instance).GetValue(host);
        }

        private static Component GetMetaOverlay(Component host)
        {
            return (Component)host.GetType().GetProperty("MetaOverlay", BindingFlags.Public | BindingFlags.Instance).GetValue(host);
        }

        private static Component GetBattleOverlay()
        {
            var presenter = FindComponent("TutorialPresenter");
            return presenter?.GetType().GetProperty("Overlay", BindingFlags.Public | BindingFlags.Instance)?.GetValue(presenter) as Component;
        }

        private static IEnumerator LoadScene(string sceneName)
        {
            var op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            while (!op.isDone)
            {
                yield return null;
            }
        }

        private static IEnumerator WaitFrames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private static byte[] EncodePng(Texture2D texture)
        {
            var type = Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule", false);
            var method = type.GetMethod("EncodeToPNG", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(Texture2D) }, null);
            return (byte[])method.Invoke(null, new object[] { texture });
        }

        private static void SetStatic(string typeName, string fieldName, object value)
        {
            var field = ClientType(typeName).GetField(fieldName, BindingFlags.Public | BindingFlags.Static);
            Assert.That(field, Is.Not.Null, typeName + "." + fieldName);
            field.SetValue(null, value);
        }

        private static Component FindComponent(string typeName)
        {
            return Resources.FindObjectsOfTypeAll<Component>()
                .FirstOrDefault(c => c != null && c.gameObject.scene.IsValid() && c.GetType().Name == typeName);
        }

        private static Type ClientType(string typeName)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(typeName))
                .FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, $"Type '{typeName}' not found.");
            return type;
        }

        private static object Invoke(object target, string methodName, params object[] args)
        {
            var methods = target.GetType().GetMethods(AllInstance).Where(m => m.Name == methodName).ToArray();
            var match = methods.FirstOrDefault(m => m.GetParameters().Length == args.Length) ?? methods.FirstOrDefault();
            Assert.That(match, Is.Not.Null, $"Method '{methodName}' not found on {target.GetType().Name}.");
            return match.Invoke(target, args);
        }
    }
}
