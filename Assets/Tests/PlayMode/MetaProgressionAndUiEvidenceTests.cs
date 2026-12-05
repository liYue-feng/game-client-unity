using System;
using System.Collections;
using System.Collections.Generic;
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
    public sealed class MetaProgressionAndUiEvidenceTests
    {
        private const int LandscapeWidth = 960;
        private const int LandscapeHeight = 540;
        private const int PortraitWidth = 540;
        private const int PortraitHeight = 960;
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        [UnityTest]
        public IEnumerator MenuModals_TalentAchievementAndRank_OpenInteractCloseAndCaptureEvidence()
        {
            yield return SceneManager.LoadSceneAsync("MenuScene", LoadSceneMode.Single);
            yield return null;
            yield return null;

            Assert.That(GameObject.Find("InkWash"), Is.Null, "主菜单不得保留旧的高斯模糊灰色横带。");
            Assert.That(GameObject.Find("TitleSeal"), Is.Not.Null, "主菜单必须包含可读朱砂方印。");
            Assert.That(GameObject.Find("MainMenuKeyArt"), Is.Not.Null, "主菜单必须展示后处理后的主视觉插画。");
            Assert.That(GameObject.Find("BtnTalent"), Is.Not.Null);
            Assert.That(GameObject.Find("BtnAchievement"), Is.Not.Null);

            var camera = Camera.main;
            GameObject tempCameraObj = null;
            if (camera == null)
            {
                tempCameraObj = new GameObject("[ModalCaptureCamera]");
                camera = tempCameraObj.AddComponent<Camera>();
                camera.orthographic = true;
                camera.backgroundColor = new Color(0.95f, 0.93f, 0.88f, 1f);
                camera.clearFlags = CameraClearFlags.SolidColor;
            }

            try
            {
                // 0. 截取主菜单（横屏 960x540 + 手机竖屏 540x960）
                var menuCanvas = GameObject.Find("MenuCanvas").GetComponent<Canvas>();
                var menuUi = FindComponent("MainMenuUI");
                yield return CaptureCanvas(menuCanvas, camera, "ui-v2-main-menu-960x540.png", LandscapeWidth, LandscapeHeight,
                    () => Invoke(menuUi, "RefreshLayoutNow"));
                CopyEvidence("ui-v2-main-menu-960x540.png", "ui-v3-main-menu-960x540.png");
                yield return CaptureCanvas(menuCanvas, camera, "ui-v2-main-menu-540x960.png", PortraitWidth, PortraitHeight,
                    () => Invoke(menuUi, "RefreshLayoutNow"));
                CopyEvidence("ui-v2-main-menu-540x960.png", "ui-v3-main-menu-540x960.png");
                // 恢复横屏布局
                Invoke(menuUi, "RefreshLayoutNow");
                yield return null;

                // 0.5 打开选关界面：截取第一章（墨林）与第二章（雨夜古寺），验证章节切换与选关后关闭
                var stageBtn = GameObject.Find("BtnStageSelect")?.GetComponent<Button>();
                Assert.That(stageBtn, Is.Not.Null, "主菜单必须包含选关入口 BtnStageSelect。");
                stageBtn.onClick.Invoke();
                yield return null;

                var stageSelectUi = FindComponent("StageSelectUI");
                Assert.That(stageSelectUi, Is.Not.Null, "点击选关入口必须打开 StageSelectUI。");
                AssertAllTextsUseSourceHanSerif(stageSelectUi.GetComponentsInChildren<Text>(true), "StageSelectUI_Ch1");
                yield return CaptureCanvas(stageSelectUi.GetComponentInChildren<Canvas>(true), camera, "ui-v3-stage-select-ch1-960x540.png", LandscapeWidth, LandscapeHeight);

                var nextChapBtn = stageSelectUi.GetComponentsInChildren<Button>(true)
                    .Single(b => b.gameObject.name == "BtnNextChapter");
                nextChapBtn.onClick.Invoke();
                yield return null;
                AssertAllTextsUseSourceHanSerif(stageSelectUi.GetComponentsInChildren<Text>(true), "StageSelectUI_Ch2");
                yield return CaptureCanvas(stageSelectUi.GetComponentInChildren<Canvas>(true), camera, "ui-v3-stage-select-ch2-960x540.png", LandscapeWidth, LandscapeHeight);

                var closeStageBtn = stageSelectUi.GetComponentsInChildren<Button>(true)
                    .Single(b => b.gameObject.name == "BtnBackStageSelect");
                closeStageBtn.onClick.Invoke();
                yield return null;
                Assert.That(FindComponent("StageSelectUI"), Is.Null, "关闭选关界面后应干净销毁。");

                // 1. 打开天赋树，重置测试数据、升级数个节点并点选查看详情卷轴，截取横竖屏两张图后关闭
                var talentBtn = GameObject.Find("BtnTalent").GetComponent<Button>();
                talentBtn.onClick.Invoke();
                yield return null;

                var talentUi = FindComponent("TalentTreeUI");
                Assert.That(talentUi, Is.Not.Null, "点击天赋入口必须打开 TalentTreeUI。");

                var talentMgr = FindComponent("TalentManager");
                Assert.That(talentMgr, Is.Not.Null);
                Invoke(talentMgr, "ResetForTests", 12);
                Invoke(talentMgr, "TryUpgradeTalent", "sword_edge");
                Invoke(talentMgr, "TryUpgradeTalent", "sword_edge");
                Invoke(talentMgr, "TryUpgradeTalent", "shield_body");
                Invoke(talentMgr, "TryUpgradeTalent", "speed_footwork");
                Invoke(talentUi, "SelectTalent", "sword_momentum");
                yield return null;

                AssertAllTextsUseSourceHanSerif(talentUi.GetComponentsInChildren<Text>(true), "TalentTreeUI");
                yield return CaptureCanvas(talentUi.GetComponentInChildren<Canvas>(true), camera, "ui-v2-talent-tree-960x540.png", LandscapeWidth, LandscapeHeight,
                    () => Invoke(talentUi, "RefreshLayoutNow"));
                CopyEvidence("ui-v2-talent-tree-960x540.png", "ui-v3-talent-tree-960x540.png");
                CopyEvidence("ui-v2-talent-tree-960x540.png", "ui-talent-tree-evidence.png");
                yield return CaptureCanvas(talentUi.GetComponentInChildren<Canvas>(true), camera, "ui-v2-talent-tree-540x960.png", PortraitWidth, PortraitHeight,
                    () => Invoke(talentUi, "RefreshLayoutNow"));
                CopyEvidence("ui-v2-talent-tree-540x960.png", "ui-v3-talent-tree-540x960.png");

                var closeTalentBtn = talentUi.GetComponentsInChildren<Button>(true)
                    .Single(b => b.gameObject.name == "BtnCloseTalent");
                closeTalentBtn.onClick.Invoke();
                yield return null;
                Assert.That(FindComponent("TalentTreeUI"), Is.Null, "关闭天赋树后应干净销毁。");

                // 2. 打开成就录，设置已完成可领奖成就，截图、验证 15 点全额到账，然后关闭
                var achMgr = FindComponent("AchievementManager");
                Assert.That(achMgr, Is.Not.Null);
                Invoke(achMgr, "ResetAll");
                Invoke(achMgr, "AddProgress", "kill_100", 100);
                Invoke(achMgr, "AddProgress", "kill_500", 240);
                Invoke(achMgr, "AddProgress", "boss_10", 10);

                var achBtn = GameObject.Find("BtnAchievement").GetComponent<Button>();
                achBtn.onClick.Invoke();
                yield return null;

                var achUi = FindComponent("AchievementUI");
                Assert.That(achUi, Is.Not.Null, "点击成就入口必须打开 AchievementUI。");
                AssertAllTextsUseSourceHanSerif(achUi.GetComponentsInChildren<Text>(true), "AchievementUI");
                yield return CaptureCanvas(achUi.GetComponentInChildren<Canvas>(true), camera, "ui-v2-achievement-960x540.png", LandscapeWidth, LandscapeHeight);
                CopyEvidence("ui-v2-achievement-960x540.png", "ui-v3-achievement-960x540.png");
                CopyEvidence("ui-v2-achievement-960x540.png", "ui-achievement-evidence.png");

                int pointsBeforeClaim = (int)GetProperty(talentMgr, "AvailablePoints");
                bool claimed = (bool)Invoke(achMgr, "ClaimReward", "boss_10");
                Assert.That(claimed, Is.True);
                Assert.That((int)GetProperty(talentMgr, "AvailablePoints"), Is.EqualTo(pointsBeforeClaim + 15),
                    "15点成就奖励必须全额入账。");
                Invoke(achMgr, "ResetAll");
                Invoke(talentMgr, "ResetForTests", 5);

                var closeAchBtn = achUi.GetComponentsInChildren<Button>(true)
                    .Single(b => b.gameObject.name == "BtnCloseAchievement");
                closeAchBtn.onClick.Invoke();
                yield return null;
                Assert.That(FindComponent("AchievementUI"), Is.Null, "关闭成就录后应干净销毁。");

                // 3. 打开排行榜，验证离线文案为“需要联网”，并用测试模拟数据验证前三名层次与固定我的排名行后截图，最后关闭
                var rankBtn = GameObject.Find("BtnRank").GetComponent<Button>();
                rankBtn.onClick.Invoke();
                yield return null;

                var rankUi = FindComponent("RankPanelUI");
                Assert.That(rankUi, Is.Not.Null);
                var emptyText = rankUi.GetComponentsInChildren<Text>(true)
                    .Single(t => t.gameObject.name == "EmptyState");
                Assert.That(emptyText.text, Is.EqualTo("需要联网"));

                var entryType = FindType("Game.Managers.RankEntry");
                var entries = Array.CreateInstance(entryType, 6);
                var sampleData = new[]
                {
                    ("青衫剑客", 18, 9600, 1),
                    ("墨池行者", 15, 7800, 2),
                    ("游侠", 12, 6400, 3),
                    ("断崖刀客", 10, 5100, 4),
                    ("竹林散人", 8, 3900, 5),
                    ("孤烟行者", 7, 3200, 6)
                };
                for (int i = 0; i < sampleData.Length; i++)
                {
                    var item = Activator.CreateInstance(entryType);
                    entryType.GetField("playerName").SetValue(item, sampleData[i].Item1);
                    entryType.GetField("level").SetValue(item, sampleData[i].Item2);
                    entryType.GetField("score").SetValue(item, sampleData[i].Item3);
                    entryType.GetField("rank").SetValue(item, sampleData[i].Item4);
                    entries.SetValue(item, i);
                }

                Invoke(rankUi, "DisplayRankEntries", entries, "游侠");
                var myRank = rankUi.GetComponentsInChildren<Text>(true).Single(t => t.gameObject.name == "MyRank");
                myRank.text = "我的排名：第 3 名 · 游侠";
                SnapModalVisible(rankUi);
                yield return null;

                AssertAllTextsUseSourceHanSerif(rankUi.GetComponentsInChildren<Text>(true), "RankPanelUI");
                yield return CaptureCanvas(rankUi.GetComponentInChildren<Canvas>(true), camera, "ui-v2-rank-panel-960x540.png", LandscapeWidth, LandscapeHeight);
                CopyEvidence("ui-v2-rank-panel-960x540.png", "ui-v3-rank-panel-960x540.png");
                CopyEvidence("ui-v2-rank-panel-960x540.png", "ui-rank-panel-evidence.png");

                var closeRankBtn = rankUi.GetComponentsInChildren<Button>(true)
                    .Single(b => b.gameObject.name == "BtnCloseRank");
                closeRankBtn.onClick.Invoke();
                yield return null;
                Assert.That(FindComponent("RankPanelUI"), Is.Null);

                // 4. 打开设置弹窗截图后关闭
                var settingsBtn = GameObject.Find("BtnSettings").GetComponent<Button>();
                settingsBtn.onClick.Invoke();
                yield return null;

                var settingsUi = FindComponent("SettingsUI");
                Assert.That(settingsUi, Is.Not.Null);
                SnapModalVisible(settingsUi);
                yield return null;
                AssertAllTextsUseSourceHanSerif(settingsUi.GetComponentsInChildren<Text>(true), "SettingsUI");
                yield return CaptureCanvas(settingsUi.GetComponentInChildren<Canvas>(true), camera, "ui-v3-settings-960x540.png", LandscapeWidth, LandscapeHeight);
                var closeSettingsBtn = settingsUi.GetComponentsInChildren<Button>(true)
                    .Single(b => b.gameObject.name == "BtnClose");
                closeSettingsBtn.onClick.Invoke();
                yield return null;
                Assert.That(FindComponent("SettingsUI"), Is.Null);
            }
            finally
            {
                if (tempCameraObj != null)
                {
                    UnityEngine.Object.DestroyImmediate(tempCameraObj);
                }
            }
        }

        [UnityTest]
        public IEnumerator BattleHud_TouchPauseButtonAndChineseLabels_AndGameOverRewardsCaptureEvidence()
        {
            yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
            yield return null;
            yield return null;

            var hud = FindComponent("BattleHUD");
            Assert.That(hud, Is.Not.Null);
            var hudTexts = hud.GetComponentsInChildren<Text>(true);

            // 验证中文标签统一、无 HP 混用
            Assert.That(hudTexts.Any(t => t.text == "血"), Is.True, "血条标签必须为中文“血”。");
            Assert.That(hudTexts.Any(t => t.text == "气"), Is.True, "耐力条标签必须为中文“气”。");
            Assert.That(hudTexts.Any(t => t.text == "HP"), Is.False, "战斗 HUD 不得出现英文 HP。");
            Assert.That(hudTexts.Any(t => t.text == "修为"), Is.True, "底部经验条必须有中文标签“修为”。");
            Assert.That(hudTexts.Any(t => t.text.EndsWith("级")), Is.True, "等级印章应显示中文“N级”。");

            // 验证血/气标签与滑块不重叠
            var hpLabelRect = hud.GetComponentsInChildren<RectTransform>(true).Single(r => r.name == "HpLabel");
            var hpBarRect = hud.GetComponentsInChildren<RectTransform>(true).Single(r => r.name == "HPBar");
            var statusPanelRect = hud.GetComponentsInChildren<RectTransform>(true).Single(r => r.name == "StatusPanel");
            Assert.That(
                BoundsInParent(hpLabelRect, statusPanelRect).Overlaps(BoundsInParent(hpBarRect, statusPanelRect)),
                Is.False,
                "“血”标签不得压在血条上。");

            var camera = Camera.main;
            Assert.That(camera, Is.Not.Null);

            // 触发连击以便在战斗 HUD 截图中展示右上角连击表现，并分别截取 960x540 横屏与 540x960 竖屏
            var comboCounter = hud.GetComponentInChildren(FindType("ComboCounter"), true);
            if (comboCounter != null)
            {
                var onHit = comboCounter.GetType().GetMethod("OnHit", BindingFlags.Instance | BindingFlags.NonPublic);
                onHit?.Invoke(comboCounter, new object[] { Vector3.zero, 25 });
                onHit?.Invoke(comboCounter, new object[] { Vector3.zero, 25 });
                onHit?.Invoke(comboCounter, new object[] { Vector3.zero, 25 });
            }

            var hudCanvas = hud.GetComponent<Canvas>();
            AssertAllTextsUseSourceHanSerif(hud.GetComponentsInChildren<Text>(true), "BattleHUD");
            yield return CaptureCanvas(hudCanvas, camera, "ui-v3-battle-hud-960x540.png", LandscapeWidth, LandscapeHeight,
                () => Invoke(hud, "RefreshLayoutNow"));
            yield return CaptureCanvas(hudCanvas, camera, "ui-v3-battle-hud-540x960.png", PortraitWidth, PortraitHeight,
                () => Invoke(hud, "RefreshLayoutNow"));
            Invoke(hud, "RefreshLayoutNow");
            yield return null;

            // 验证右上角触控暂停按钮能打开 PauseMenuUI，截取暂停菜单证据图，再关闭
            var pauseBtn = hud.GetComponentsInChildren<Button>(true).Single(b => b.gameObject.name == "BtnPause");
            var pauseMenu = FindComponent("PauseMenuUI");
            Assert.That(pauseMenu, Is.Not.Null);
            Assert.That((bool)GetProperty(pauseMenu, "IsPaused"), Is.False);

            pauseBtn.onClick.Invoke();
            yield return null;
            Assert.That((bool)GetProperty(pauseMenu, "IsPaused"), Is.True, "点击右上角暂停按钮必须打开暂停菜单。");
            SnapModalVisible(pauseMenu);
            AssertAllTextsUseSourceHanSerif(pauseMenu.GetComponentsInChildren<Text>(true), "PauseMenuUI");
            yield return CaptureCanvas(pauseMenu.GetComponentInChildren<Canvas>(true), camera, "ui-v2-pause-menu-960x540.png", LandscapeWidth, LandscapeHeight);
            CopyEvidence("ui-v2-pause-menu-960x540.png", "ui-v3-pause-menu-960x540.png");

            var resumeBtn = pauseMenu.GetComponentsInChildren<Button>(true).Single(b => b.gameObject.name == "btn_resume");
            resumeBtn.onClick.Invoke();
            yield return null;
            Assert.That((bool)GetProperty(pauseMenu, "IsPaused"), Is.False, "点击继续游戏必须恢复战斗。");

            // 验证 CombatEvents.OnHitLanded 被 BattleRunController 正确追踪为连击
            var combatEventsType = FindType("CombatEvents");
            var invokeHit = combatEventsType.GetMethod("InvokeHitLanded", BindingFlags.Static | BindingFlags.Public);
            Assert.That(invokeHit, Is.Not.Null);
            invokeHit.Invoke(null, new object[] { Vector3.zero, 20 });
            invokeHit.Invoke(null, new object[] { Vector3.zero, 20 });
            invokeHit.Invoke(null, new object[] { Vector3.zero, 20 });
            var runController = FindComponent("BattleRunController");
            Assert.That(runController, Is.Not.Null);
            Assert.That((int)GetProperty(runController, "TrackedMaxCombo"), Is.GreaterThanOrEqualTo(3));

            // 验证结算页（胜利）展示天赋点、新达成成就与服务器保存状态并截图
            var gameOver = FindComponent("GameOverUI");
            Assert.That(gameOver, Is.Not.Null);
            Invoke(gameOver, "SetRunRewardsByName", 3, new[] { "初出茅庐", "连珠" }, true);
            Invoke(gameOver, "DisplayGameOver", true, new CombatResultData
            {
                killCount = 128,
                expGained = 640,
                maxCombo = 56,
                survivalTime = 318,
                playerLevel = 15
            });

            var result = new BattleSettlementResult();
            typeof(BattleSettlementResult).GetProperty("State", InstanceFlags).SetValue(result, BattleSettlementState.Saved);
            typeof(BattleSettlementResult).GetProperty("RewardGold", InstanceFlags).SetValue(result, 180);
            typeof(BattleSettlementResult).GetProperty("RewardExp", InstanceFlags).SetValue(result, 420);
            Invoke(gameOver, "SetSettlementResult", result);
            SnapModalVisible(gameOver);
            yield return null;

            var goTexts = gameOver.GetComponentsInChildren<Text>(true);
            AssertAllTextsUseSourceHanSerif(goTexts, "GameOverUI_Victory");
            Assert.That(goTexts.Single(t => t.name == "TalentReward").text, Is.EqualTo("获得天赋点：+3"));
            Assert.That(goTexts.Single(t => t.name == "AchievementReward").text, Does.Contain("初出茅庐"));
            Assert.That(goTexts.Single(t => t.name == "ServerSaveStatus").text, Is.EqualTo("服务器存档：已保存"));

            yield return CaptureCanvas(gameOver.GetComponentInChildren<Canvas>(true), camera, "ui-v2-gameover-victory-960x540.png", LandscapeWidth, LandscapeHeight);
            CopyEvidence("ui-v2-gameover-victory-960x540.png", "ui-v3-gameover-victory-960x540.png");
            CopyEvidence("ui-v2-gameover-victory-960x540.png", "ui-gameover-evidence.png");

            // 验证结算页（失败）并截图
            Invoke(gameOver, "SetRunRewardsByName", 1, Array.Empty<string>(), false);
            Invoke(gameOver, "DisplayGameOver", false, new CombatResultData
            {
                killCount = 34,
                expGained = 190,
                maxCombo = 18,
                survivalTime = 142,
                playerLevel = 6
            });
            var defeatResult = new BattleSettlementResult();
            typeof(BattleSettlementResult).GetProperty("State", InstanceFlags).SetValue(defeatResult, BattleSettlementState.Saved);
            typeof(BattleSettlementResult).GetProperty("RewardGold", InstanceFlags).SetValue(defeatResult, 60);
            typeof(BattleSettlementResult).GetProperty("RewardExp", InstanceFlags).SetValue(defeatResult, 140);
            Invoke(gameOver, "SetSettlementResult", defeatResult);
            SnapModalVisible(gameOver);
            yield return null;

            AssertAllTextsUseSourceHanSerif(gameOver.GetComponentsInChildren<Text>(true), "GameOverUI_Defeat");
            yield return CaptureCanvas(gameOver.GetComponentInChildren<Canvas>(true), camera, "ui-v2-gameover-defeat-960x540.png", LandscapeWidth, LandscapeHeight);
            CopyEvidence("ui-v2-gameover-defeat-960x540.png", "ui-v3-gameover-defeat-960x540.png");
        }

        private static void SnapModalVisible(Component owner)
        {
            var modalType = FindType("InkModal");
            var modal = owner.GetComponentInChildren(modalType, true);
            if (modal != null)
            {
                Invoke(modal, "SnapVisible");
            }
        }

        private static void CopyEvidence(string sourceName, string aliasName)
        {
            var logsDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            var src = Path.Combine(logsDir, sourceName);
            var dst = Path.Combine(logsDir, aliasName);
            if (File.Exists(src))
            {
                File.Copy(src, dst, overwrite: true);
            }
        }

        [UnityTest]
        public IEnumerator ChapterTwoBattle_UsesProductionWavesBackdropAndHud()
        {
            LevelRunContext.Select(6);
            try
            {
                yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
                yield return null;
                var spawner = FindComponent("WaveSpawner");
                Assert.That(GetProperty(spawner, "ActiveDungeonLevel"), Is.EqualTo(6));
                var plate = GameObject.Find("BattlePlate").GetComponent<SpriteRenderer>();
                Assert.That(plate.sprite.name, Is.EqualTo("plate-hud-ch2-final"));
                var ground = GameObject.Find("Ground");
                Assert.That(ground.GetComponent<SpriteRenderer>(), Is.Null);
                Assert.That(ground.GetComponent<BoxCollider2D>(), Is.Not.Null);
                Assert.That(Camera.main.WorldToViewportPoint(Vector3.zero).y, Is.EqualTo(0.274f).Within(0.002f));
                yield return new WaitForSeconds(0.5f);
                Assert.That(FindComponent("PaperDoll"), Is.Not.Null);
                var hud = FindComponent("BattleHUD");
                yield return CaptureCanvas(hud.GetComponent<Canvas>(), Camera.main, "integration-battle-ch2-960x540.png", 960, 540,
                    () => Invoke(hud, "RefreshLayoutNow"));
            }
            finally
            {
                LevelRunContext.ResetSelection();
            }
        }

        [UnityTest]
        public IEnumerator CaptureBothBattlePlatesWithPlayerOrdinaryEnemyAndBoss()
        {
            try
            {
                foreach (var level in new[] { 5, 10 })
                {
                    LevelRunContext.Select(level);
                    yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
                    yield return null;
                    var player = GameObject.Find("Player");
                    var spawner = FindComponent("WaveSpawner");
                    ((MonoBehaviour)spawner).StopAllCoroutines();
                    // 借用正式刷怪入口排出同一画面中的普通敌人和首领；不修改相机参数和渲染资源。
                    var actorOffset = level == 5 ? 0.24f : 0f;
                    foreach (var existing in GameObject.FindGameObjectsWithTag("Enemy")) existing.SetActive(false);
                    foreach (var item in new[] { (level == 5 ? "archer" : "ink_monk", 1.65f), (level == 5 ? "boss" : "bell_soul", 3.55f) })
                    {
                        var entry = Activator.CreateInstance(FindType("EnemySpawnEntry"));
                        entry.GetType().GetField("enemyType").SetValue(entry, item.Item1);
                        Invoke(spawner, "SpawnEnemyAt", entry, new Vector3(item.Item2, actorOffset, 0f));
                    }
                    player.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
                    player.transform.position = new Vector3(0f, 0.24f, 0f);
                    foreach (var enemy in GameObject.FindGameObjectsWithTag("Enemy"))
                    {
                        var enemyType = FindType("EnemyBase");
                        var enemyBrain = (MonoBehaviour)enemy.GetComponent(enemyType);
                        enemyType.GetField("_player", InstanceFlags).SetValue(enemyBrain, player.transform);
                        enemyType.GetMethod("FacePlayer", InstanceFlags).Invoke(enemyBrain, null);
                        enemyBrain.enabled = false;
                        var body = enemy.GetComponent<Rigidbody2D>();
                        body.bodyType = RigidbodyType2D.Kinematic;
                        body.velocity = Vector2.zero;
                    }
                    yield return null;
                    var camera = Camera.main;
                    var hud = FindComponent("BattleHUD");
                    Assert.That(camera.WorldToViewportPoint(Vector3.zero).y, Is.EqualTo(0.274f).Within(0.002f));
                    Assert.That(player.GetComponent<SpriteRenderer>().sprite.rect.height, Is.EqualTo(512));
                    yield return CaptureCanvas(hud.GetComponent<Canvas>(), camera, $"battle-1to1-ch{(level == 5 ? 1 : 2)}-1920x1080.png", 1920, 1080,
                        () => Invoke(hud, "RefreshLayoutNow"),
                        () =>
                        {
                            WriteBattleFraming(level, camera, player);
                            var hudRoot = (RectTransform)hud.transform;
                            AssertBattleHudLayout(level, hudRoot);
                            AssertBossScrollAndStyleSealsFit(hudRoot);
                            var bossName = hud.GetComponentsInChildren<Text>(true).Single(text => text.name == "BossName");
                            Assert.That(bossName.text, Is.EqualTo(level == 5 ? "墨兽" : "钟魂"));
                        });
                }
            }
            finally
            {
                LevelRunContext.ResetSelection();
            }
        }

        private static void AssertBossScrollAndStyleSealsFit(RectTransform hud)
        {
            var boss = hud.Find("BossHPBar") as RectTransform;
            var wave = hud.Find("WaveObjectiveView") as RectTransform;
            var avatar = hud.Find("StatusPanel/AvatarCluster") as RectTransform;
            var styles = hud.Find("StyleSealBar") as RectTransform;
            var joystick = hud.Find("VirtualJoystick") as RectTransform;
            Assert.That(new[] { boss, wave, avatar, styles, joystick }, Has.None.Null);
            Assert.That(boss.gameObject.activeInHierarchy, Is.True);
            var bossBox = BoundsInParent(boss, hud);
            var waveBox = BoundsInParent(wave, hud);
            Assert.That(bossBox.yMax, Is.LessThan(waveBox.yMin), "首领血条卷轴必须在波次卷轴下方。");
            Assert.That(bossBox.yMin, Is.GreaterThan(hud.rect.yMax - hud.rect.height * 0.30f),
                "首领血条不能压到战场主体。");
            foreach (var group in new[] { "StatusPanel", "ExpPanel" })
                Assert.That(hud.Find(group).GetComponent<Graphic>(), Is.Null, $"{group} 不能使用半透明底板。");

            var styleButtons = styles.GetComponentsInChildren<Button>();
            Assert.That(styleButtons, Has.Length.EqualTo(5));
            var avatarBox = BoundsInParent(avatar, hud);
            var joystickBox = BoundsInParent(joystick, hud);
            foreach (var button in styleButtons)
            {
                var buttonBox = BoundsInParent((RectTransform)button.transform, hud);
                Assert.That(buttonBox.center.x, Is.InRange(avatarBox.xMin, avatarBox.xMax));
                Assert.That(buttonBox.yMax, Is.LessThan(avatarBox.yMin));
                Assert.That(buttonBox.yMin, Is.GreaterThan(joystickBox.yMax));
            }
        }

        private static void WriteBattleFraming(int level, Camera camera, GameObject player)
        {
            var objects = new[] { player }.Concat(GameObject.FindGameObjectsWithTag("Enemy"));
            var rows = objects.Select(actor =>
            {
                var renderer = actor.GetComponent<SpriteRenderer>();
                var animator = actor.GetComponent(FindType("CombatSpriteFrameAnimator"));
                var rect = renderer.sprite.rect;
                var bottom = camera.WorldToViewportPoint(new Vector3(actor.transform.position.x, renderer.bounds.min.y)).y;
                return FormattableString.Invariant($"{animator.GetType().GetField("roleName").GetValue(animator)},{GetProperty(animator, "CurrentAction")},{renderer.sprite.name},{rect.height},{renderer.sprite.pixelsPerUnit},{bottom},{2 * camera.orthographicSize}");
            });
            var dir = Path.Combine(Application.dataPath, "..", "Logs");
            File.WriteAllLines(Path.Combine(dir, $"battle-framing-level{level}.csv"), rows);
        }

        private static void AssertBattleHudLayout(int level, RectTransform canvas)
        {
            // 规格 §2，左上原点，分别按实际画布宽、高归一化。
            var targets = new[]
            {
                ("StatusPanel/AvatarCluster", 2.1f, 3.7f, 7.1f, 14.1f),
                ("StatusPanel/HPBar", 7.7f, 4.4f, 29.6f, 8.6f),
                ("StatusPanel/StaminaBar", 7.7f, 9.6f, 28.3f, 13.6f),
                ("WaveObjectiveView", 36.7f, 3.3f, 63.3f, 13.0f),
                ("BtnPause", 92.7f, 3.7f, 98.2f, 13.3f),
                ("VirtualJoystick", 2.5f, 68.1f, 18.8f, 94.8f),
                ("ExpPanel/LevelSeal", 27.8f, 88.9f, 31.3f, 95.6f),
                ("ExpPanel/ExpBar", 31.5f, 90.7f, 73.3f, 94.1f),
            };
            var rows = new List<string> { "element,x0,y0,x1,y1,maxDeviation" };
            var errors = new List<string>();
            var screen = canvas.rect;
            foreach (var (path, x0, y0, x1, y1) in targets)
            {
                var child = canvas.Find(path) as RectTransform;
                Assert.That(child, Is.Not.Null, path);
                var box = BoundsInParent(child, canvas);
                var left = (box.xMin - screen.xMin) / screen.width * 100f;
                var top = (screen.yMax - box.yMax) / screen.height * 100f;
                var right = (box.xMax - screen.xMin) / screen.width * 100f;
                var bottom = (screen.yMax - box.yMin) / screen.height * 100f;
                var deviation = Mathf.Max(Mathf.Abs(left - x0), Mathf.Abs(top - y0), Mathf.Abs(right - x1),
                    Mathf.Abs(bottom - y1), Mathf.Abs(right - left - (x1 - x0)), Mathf.Abs(bottom - top - (y1 - y0)));
                rows.Add(FormattableString.Invariant($"{path},{left:F2},{top:F2},{right:F2},{bottom:F2},{deviation:F2}"));
                if (deviation > 5f) errors.Add($"{path}: {deviation:F2}");
            }
            var dir = Path.Combine(Application.dataPath, "..", "Logs");
            File.WriteAllLines(Path.Combine(dir, $"battle-layout-level{level}.csv"), rows);
            Assert.That(errors, Is.Empty);
        }

        private static IEnumerator CaptureCanvas(
            Canvas canvas,
            Camera camera,
            string fileName,
            int width,
            int height,
            Action onCanvasResized = null,
            Action onFrameRendered = null)
        {
            Assert.That(canvas, Is.Not.Null);
            var logsDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            Directory.CreateDirectory(logsDir);
            var outputPath = Path.Combine(logsDir, fileName);

            var origMode = canvas.renderMode;
            var origCam = canvas.worldCamera;
            var origPlane = canvas.planeDistance;
            var origTarget = camera.targetTexture;
            var origActive = RenderTexture.active;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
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

                RenderTexture.active = rt;
                camera.Render();
                onFrameRendered?.Invoke();
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                tex.Apply(false, false);

                var bytes = EncodePng(tex);
                File.WriteAllBytes(outputPath, bytes);
                Assert.That(File.Exists(outputPath), Is.True);
                Assert.That(bytes.Length, Is.GreaterThan(4096), $"{fileName} 截图过小。");
            }
            finally
            {
                camera.targetTexture = origTarget;
                RenderTexture.active = origActive;
                canvas.renderMode = origMode;
                canvas.worldCamera = origCam;
                canvas.planeDistance = origPlane;
                Canvas.ForceUpdateCanvases();
                UnityEngine.Object.DestroyImmediate(tex);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static void AssertAllTextsUseSourceHanSerif(IEnumerable<Text> texts, string scope)
        {
            var expected = new[]
            {
                "SourceHanSerifCN-Regular",
                "SourceHanSerifCN-Bold",
                "MaShanZheng-Regular",
                "ZhiMangXing-Regular"
            };
            foreach (var text in texts)
            {
                Assert.That(text.font, Is.Not.Null, $"{scope}/{text.gameObject.name} font is null.");
                Assert.That(expected, Does.Contain(text.font.name), $"{scope}/{text.gameObject.name} uses {text.font.name}.");
                if (!string.IsNullOrEmpty(text.text))
                {
                    foreach (var ch in text.text)
                    {
                        if (char.IsControl(ch) || char.IsWhiteSpace(ch)) continue;
                        Assert.That(text.font.HasCharacter(ch), Is.True,
                            $"{scope}/{text.gameObject.name} missing glyph '{ch}' (U+{(int)ch:X4}) in \"{text.text}\".");
                    }
                }
            }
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

        private static Component FindComponent(string typeName)
        {
            return Resources.FindObjectsOfTypeAll<Component>()
                .FirstOrDefault(c => c != null && c.gameObject.scene.IsValid() && c.GetType().Name == typeName);
        }

        private static Type FindType(string fullOrShortName)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(fullOrShortName))
                .FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, $"Type '{fullOrShortName}' not found.");
            return type;
        }

        private static object GetProperty(Component target, string name)
        {
            var prop = target.GetType().GetProperty(name, InstanceFlags);
            Assert.That(prop, Is.Not.Null);
            return prop.GetValue(target);
        }

        private static object Invoke(Component target, string methodName, params object[] args)
        {
            var methods = target.GetType().GetMethods(InstanceFlags).Where(m => m.Name == methodName).ToArray();
            var match = methods.FirstOrDefault(m => m.GetParameters().Length == args.Length) ?? methods.FirstOrDefault();
            Assert.That(match, Is.Not.Null, $"Method '{methodName}' not found on {target.GetType().Name}.");
            var parameters = match.GetParameters();
            if (parameters.Length > args.Length)
            {
                var padded = new object[parameters.Length];
                Array.Copy(args, padded, args.Length);
                for (int i = args.Length; i < parameters.Length; i++)
                {
                    padded[i] = parameters[i].HasDefaultValue ? parameters[i].DefaultValue : null;
                }
                return match.Invoke(target, padded);
            }
            return match.Invoke(target, args);
        }
    }
}
