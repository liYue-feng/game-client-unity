using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    /// <summary>
    /// 第二轮 UI 打磨自动化门槛测试：
    /// 1. 遍历所有 UI 预制体与运行时创建的 Text，断言参考分辨率 960x540 下字号 >= 16，按钮文字 >= 20；
    /// 2. 断言全部 CanvasScaler 统一使用 960x540 + ScaleWithScreenSize + MatchWidthOrHeight(0.5)；
    /// 3. 断言所有弹窗均挂载 InkModal（淡墨晕染遮罩 + 150~250ms 墨晕淡入）；
    /// 4. 断言天赋树点选节点 -> 卷轴详情 -> 研习交互完整可用。
    /// </summary>
    public sealed class UiReadabilityAndMobileLayoutTests
    {
        private const int MinFontSizeAt960x540 = 16;
        private const int MinButtonFontSizeAt960x540 = 20;
        private const BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        [Test]
        public void AllUiPrefabs_TextFontSizesAreAtLeast16()
        {
            var prefabs = Resources.LoadAll<GameObject>("Prefabs");
            Assert.That(prefabs, Is.Not.Empty, "Resources/Prefabs 应包含项目预制体。");

            int checkedTexts = 0;
            foreach (var prefab in prefabs)
            {
                if (prefab == null) continue;
                var texts = prefab.GetComponentsInChildren<Text>(true);
                foreach (var text in texts)
                {
                    checkedTexts++;
                    Assert.That(
                        text.fontSize,
                        Is.GreaterThanOrEqualTo(MinFontSizeAt960x540),
                        $"预制体 {prefab.name}/{text.gameObject.name} 字号 {text.fontSize} 小于 16px。");
                }
            }

            Debug.Log($"[UiReadability] Checked {prefabs.Length} prefabs ({checkedTexts} prefab Text components).");
        }

        [UnityTest]
        public IEnumerator MenuSceneAndModals_AllRuntimeTextsMeetMin16PxAndUniformInkComponents()
        {
            yield return SceneManager.LoadSceneAsync("MenuScene", LoadSceneMode.Single);
            yield return null;
            yield return null;

            // 1. 主菜单：主视觉插画、去模糊竖晕、字号与缩放
            var menuCanvas = GameObject.Find("MenuCanvas");
            Assert.That(menuCanvas, Is.Not.Null);
            AssertCanvasScalerStandard(menuCanvas.GetComponent<CanvasScaler>(), "MainMenuUI");
            AssertAllTextsReadable(menuCanvas, "MainMenuUI");

            Assert.That(GameObject.Find("InkWash"), Is.Null, "不得存在旧模糊横带 InkWash。");
            Assert.That(GameObject.Find("TitleBrushStroke"), Is.Null, "标题“剑”后方模糊竖晕必须移除。");
            var keyArt = GameObject.Find("MainMenuKeyArt")?.GetComponent<Image>();
            Assert.That(keyArt, Is.Not.Null, "主菜单必须包含可替换主视觉槽位 MainMenuKeyArt。");
            Assert.That(keyArt.sprite, Is.Not.Null, "主菜单主视觉插画必须成功加载。");

            // 1.5 选关界面：960x540、全字号 >= 16、无西式图标、卷轴地图与出战主按钮
            var stageBtn = GameObject.Find("BtnStageSelect")?.GetComponent<Button>();
            Assert.That(stageBtn, Is.Not.Null, "主菜单必须包含选关入口 BtnStageSelect。");
            stageBtn.onClick.Invoke();
            yield return null;

            var stageSelectUi = FindComponent("StageSelectUI");
            Assert.That(stageSelectUi, Is.Not.Null, "点击选关入口必须打开 StageSelectUI。");
            AssertCanvasScalerStandard(stageSelectUi.GetComponentInChildren<CanvasScaler>(true), "StageSelectUI");
            AssertAllTextsReadable(stageSelectUi.gameObject, "StageSelectUI");
            Assert.That(FindDescendant(stageSelectUi.transform, "MapScrollPanel"), Is.Not.Null, "选关界面必须包含横向卷轴地图 MapScrollPanel。");
            Assert.That(FindDescendant(stageSelectUi.transform, "BtnEnterStage"), Is.Not.Null, "选关界面必须包含朱砂出战按钮 BtnEnterStage。");
            FindDescendant(stageSelectUi.transform, "BtnBackStageSelect").GetComponent<Button>().onClick.Invoke();
            yield return null;

            // 2. 天赋树：墨圈/印章、毛笔前置连线、侧边卷轴详情、点选研习、字号 >= 16
            var talentBtn = GameObject.Find("BtnTalent").GetComponent<Button>();
            talentBtn.onClick.Invoke();
            yield return null;

            var talentUi = FindComponent("TalentTreeUI");
            Assert.That(talentUi, Is.Not.Null);
            AssertCanvasScalerStandard(talentUi.GetComponentInChildren<CanvasScaler>(true), "TalentTreeUI");
            AssertAllTextsReadable(talentUi.gameObject, "TalentTreeUI");

            Assert.That(FindDescendant(talentUi.transform, "BrushConnections"), Is.Not.Null, "天赋树必须包含毛笔前置连线层。");
            Assert.That(FindDescendant(talentUi.transform, "DetailScroll"), Is.Not.Null, "天赋树必须包含旧纸卷轴详情区。");
            Assert.That(FindDescendant(talentUi.transform, "BtnLearnTalent"), Is.Not.Null, "详情卷轴必须包含研习主按钮。");

            var talentMgr = FindComponent("TalentManager");
            Invoke(talentMgr, "ResetForTests", 10);
            Invoke(talentUi, "SelectTalent", "sword_edge");
            yield return null;

            var learnBtn = FindDescendant(talentUi.transform, "BtnLearnTalent").GetComponent<Button>();
            Assert.That(learnBtn.interactable, Is.True);
            int spentBefore = (int)GetProperty(talentMgr, "TotalSpentPoints");
            learnBtn.onClick.Invoke();
            yield return null;
            Assert.That((int)GetProperty(talentMgr, "TotalSpentPoints"), Is.EqualTo(spentBefore + 1),
                "点选节点后点击卷轴中的研习按钮必须成功升级天赋。");

            FindDescendant(talentUi.transform, "BtnCloseTalent").GetComponent<Button>().onClick.Invoke();
            yield return null;

            // 3. 成就录：去方框改一笔墨迹分隔、朱砂小印领取、字号 >= 16
            var achMgr = FindComponent("AchievementManager");
            Invoke(achMgr, "ResetAll");
            Invoke(achMgr, "AddProgress", "kill_100", 100);
            GameObject.Find("BtnAchievement").GetComponent<Button>().onClick.Invoke();
            yield return null;

            var achUi = FindComponent("AchievementUI");
            Assert.That(achUi, Is.Not.Null);
            AssertCanvasScalerStandard(achUi.GetComponentInChildren<CanvasScaler>(true), "AchievementUI");
            AssertAllTextsReadable(achUi.gameObject, "AchievementUI");
            Assert.That(FindDescendant(achUi.transform, "RowInkDivider"), Is.Not.Null, "成就录每行必须使用墨迹分隔。");
            var claimBtnGo = FindDescendant(achUi.transform, "BtnClaim");
            Assert.That(claimBtnGo, Is.Not.Null);
            var claimInkBtn = claimBtnGo.GetComponent(FindType("InkButton"));
            Assert.That(claimInkBtn, Is.Not.Null);
            var buttonStyleField = claimInkBtn.GetType().GetField("buttonStyle", InstanceFlags);
            Assert.That(Convert.ToInt32(buttonStyleField.GetValue(claimInkBtn)), Is.EqualTo(2), "成就领取按钮必须是朱砂小印样式(InkButtonStyle.Seal)。");

            Invoke(achMgr, "ResetAll");
            FindDescendant(achUi.transform, "BtnCloseAchievement").GetComponent<Button>().onClick.Invoke();
            yield return null;

            // 4. 排行榜：InkModal 淡墨晕染遮罩、固定“我的排名”行、字号 >= 16
            GameObject.Find("BtnRank").GetComponent<Button>().onClick.Invoke();
            yield return null;

            var rankUi = FindComponent("RankPanelUI");
            Assert.That(rankUi, Is.Not.Null);
            AssertCanvasScalerStandard(rankUi.GetComponentInChildren<CanvasScaler>(true), "RankPanelUI");
            AssertModalAttached(rankUi.gameObject, "RankPanelUI");
            Assert.That(FindDescendant(rankUi.transform, "MyRankFixedRow"), Is.Not.Null, "排行榜必须包含固定“我的排名”行。");
            AssertAllTextsReadable(rankUi.gameObject, "RankPanelUI");

            FindDescendant(rankUi.transform, "BtnCloseRank").GetComponent<Button>().onClick.Invoke();
            yield return null;

            // 5. 设置弹窗：InkModal、960x540、字号 >= 16
            GameObject.Find("BtnSettings").GetComponent<Button>().onClick.Invoke();
            yield return null;

            var settingsUi = FindComponent("SettingsUI");
            Assert.That(settingsUi, Is.Not.Null);
            AssertCanvasScalerStandard(settingsUi.GetComponentInChildren<CanvasScaler>(true), "SettingsUI");
            AssertModalAttached(settingsUi.gameObject, "SettingsUI");
            AssertAllTextsReadable(settingsUi.gameObject, "SettingsUI");

            FindDescendant(settingsUi.transform, "BtnClose").GetComponent<Button>().onClick.Invoke();
            yield return null;
        }

        [UnityTest]
        public IEnumerator BattleSceneUi_AllRuntimeTextsMeetMin16PxAndModalsUseInkBackdrop()
        {
            yield return SceneManager.LoadSceneAsync("BattleScene", LoadSceneMode.Single);
            yield return null;
            yield return null;

            // 1. BattleHUD
            var hud = FindComponent("BattleHUD");
            Assert.That(hud, Is.Not.Null);
            AssertCanvasScalerStandard(hud.GetComponentInChildren<CanvasScaler>(true), "BattleHUD");
            AssertAllTextsReadable(hud.gameObject, "BattleHUD");
            Assert.That(FindDescendant(hud.transform, "VirtualJoystick"), Is.Not.Null, "战斗 HUD 必须包含水墨虚拟摇杆 VirtualJoystick。");
            Assert.That(FindDescendant(hud.transform, "BtnSkillSlash"), Is.Not.Null, "战斗 HUD 必须包含技能按钮 BtnSkillSlash。");
            Assert.That(FindDescendant(hud.transform, "BtnSkillSwirl"), Is.Not.Null, "战斗 HUD 必须包含技能按钮 BtnSkillSwirl。");
            Assert.That(FindDescendant(hud.transform, "BtnSkillDash"), Is.Not.Null, "战斗 HUD 必须包含技能按钮 BtnSkillDash。");

            // 2. PauseMenuUI
            var pauseMenu = FindComponent("PauseMenuUI");
            Assert.That(pauseMenu, Is.Not.Null);
            AssertCanvasScalerStandard(pauseMenu.GetComponentInChildren<CanvasScaler>(true), "PauseMenuUI");
            AssertModalAttached(pauseMenu.gameObject, "PauseMenuUI");
            AssertAllTextsReadable(pauseMenu.gameObject, "PauseMenuUI");

            // 3. GameOverUI
            var gameOver = FindComponent("GameOverUI");
            Assert.That(gameOver, Is.Not.Null);
            Invoke(gameOver, "DisplayGameOver", true, new CombatResultData
            {
                killCount = 42,
                expGained = 210,
                maxCombo = 19,
                survivalTime = 125,
                playerLevel = 8
            });
            yield return null;
            AssertCanvasScalerStandard(gameOver.GetComponentInChildren<CanvasScaler>(true), "GameOverUI");
            AssertModalAttached(gameOver.gameObject, "GameOverUI");
            AssertAllTextsReadable(gameOver.gameObject, "GameOverUI");

            // 4. InkInputField / InventoryUI 独立可读性断言
            var inputProbe = new GameObject("[ReadabilityInputProbe]");
            var invProbe = new GameObject("[ReadabilityInventoryProbe]");
            try
            {
                inputProbe.AddComponent(FindType("InkInputField"));
                AssertAllTextsReadable(inputProbe, "InkInputField");

                invProbe.AddComponent(FindType("InventoryUI"));
                yield return null;
                AssertCanvasScalerStandard(invProbe.GetComponentInChildren<CanvasScaler>(true), "InventoryUI");
                AssertAllTextsReadable(invProbe, "InventoryUI");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(inputProbe);
                UnityEngine.Object.DestroyImmediate(invProbe);
            }
        }

        private static void AssertCanvasScalerStandard(CanvasScaler scaler, string scope)
        {
            Assert.That(scaler, Is.Not.Null, $"{scope} 必须挂载 CanvasScaler。");
            Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize),
                $"{scope} 必须使用 ScaleWithScreenSize。");
            Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(960f, 540f)),
                $"{scope} 参考分辨率必须统一为 960x540。");
            Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight),
                $"{scope} 缩放模式必须为 MatchWidthOrHeight。");
            Assert.That(scaler.matchWidthOrHeight, Is.EqualTo(0.5f).Within(0.01f),
                $"{scope} matchWidthOrHeight 必须为 0.5 以同时兼容微信横竖屏。");
        }

        private static void AssertModalAttached(GameObject root, string scope)
        {
            var modalType = FindType("InkModal");
            var modal = root.GetComponentInChildren(modalType, true);
            Assert.That(modal, Is.Not.Null, $"{scope} 弹窗必须使用 InkModal 淡墨晕染遮罩。");
            var duration = (float)modalType.GetField("fadeDuration", InstanceFlags).GetValue(modal);
            Assert.That(duration, Is.InRange(0.15f, 0.25f),
                $"{scope} InkModal 淡入时长必须在 150~250ms 规范区间。");
        }

        private static void AssertAllTextsReadable(GameObject root, string scope)
        {
            var texts = root.GetComponentsInChildren<Text>(true);
            Assert.That(texts, Is.Not.Empty, $"{scope} 应包含 Text 组件。");

            var scaler = root.GetComponentInChildren<CanvasScaler>(true);
            float scaleTo960 = 1f;
            if (scaler != null && scaler.referenceResolution.x > 1f)
            {
                scaleTo960 = 960f / scaler.referenceResolution.x;
            }

            foreach (var text in texts)
            {
                float effectivePx = text.fontSize * scaleTo960;
                Assert.That(
                    effectivePx,
                    Is.GreaterThanOrEqualTo(MinFontSizeAt960x540 - 0.01f),
                    $"{scope}/{text.gameObject.name} (\"{text.text}\") 在 960x540 参考分辨率下等效字号 {effectivePx:F1}px < 16px。");

                // 若属于按钮直接标签，则字号必须 >= 20px（跳过方印小图标）
                var parentButton = text.GetComponentInParent<Button>(true);
                if (parentButton != null && text.gameObject.name == "Label")
                {
                    Assert.That(
                        effectivePx,
                        Is.GreaterThanOrEqualTo(MinButtonFontSizeAt960x540 - 0.01f),
                        $"{scope}/{parentButton.gameObject.name} 按钮文字等效字号 {effectivePx:F1}px < 20px。");
                }
            }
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
