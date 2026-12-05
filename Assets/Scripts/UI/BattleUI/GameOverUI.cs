using System;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Online;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 战斗结算弹窗（方案甲 · 泼墨强对比，960x540 参考分辨率）：
/// - 背后使用 InkModal 暖宣半透明淡墨遮罩 + 200ms 墨晕淡入；
/// - 主卡片采用手撕旧宣纸（panel-torn，保持 600x500 尺寸），左侧点缀主角水墨拔剑姿（严格不含多余猫/人物）；
/// - 顶部墨笔云纹框 + 志莽行书“胜 利”/“落 败”大字 + 朱砂/焦墨方印；
/// - 胜利态展示朱砂主按钮“下一关”、次按钮“再来一局”与“返回主菜单”；落败态展示朱砂主按钮“再来一局”与“返回主菜单”。
/// </summary>
public class GameOverUI : MonoBehaviour
{
    public static GameOverUI Instance { get; private set; }

    public event Action OnNextStage;
    public event Action OnRestart;
    public event Action OnBackToMenu;
    public event Func<bool> OnRetry;

    private GameObject _overlay;
    private GameObject _canvasRoot;
    private Image _heroAccentImage;
    private Text _resultText;
    private InkModal _modal;
    private Texture2D _dividerTexture;
    private Texture2D _fallbackPanelTexture;
    private SealBadge _resultSealBadge;
    private Text _killStatText;
    private Text _expStatText;
    private Text _comboStatText;
    private Text _timeStatText;
    private Text _talentRewardText;
    private Text _achievementRewardText;
    private Text _statusText;
    private Text _serverSaveStatusText;
    private Text _rewardText;
    private Button _nextStageButton;
    private Button _restartButton;
    private Button _menuButton;
    private Button _retryButton;
    private StyleUnlockBoard _styleUnlocks;
    private InkButton _restartInkButton;

    private int _earnedTalentPoints;
    private readonly List<string> _unlockedAchievementNames = new List<string>();
    private bool _hasExplicitRunRewards;
    private bool _isOnlineSession;
    private bool _hasNext;

    public BattleSettlementState SettlementState { get; private set; }

    private void Awake()
    {
        if (Instance != null && !ReferenceEquals(Instance, this))
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public static void Show(bool victory, CombatResultData data = null)
    {
        if (Instance == null)
        {
            Debug.LogError("[GameOverUI] Scene-owned instance is not installed.");
            return;
        }

        Instance.DisplayGameOver(victory, data);
    }

    public void SetRunRewards(
        int earnedTalentPoints,
        IReadOnlyList<Achievement> newlyCompletedAchievements,
        bool isOnlineSession)
    {
        var names = new List<string>();
        if (newlyCompletedAchievements != null)
        {
            for (var i = 0; i < newlyCompletedAchievements.Count; i++)
            {
                var ach = newlyCompletedAchievements[i];
                if (ach != null && !string.IsNullOrWhiteSpace(ach.displayName))
                {
                    names.Add(ach.displayName);
                }
            }
        }

        SetRunRewardsByName(earnedTalentPoints, names, isOnlineSession);
    }

    public void SetRunRewardsByName(
        int earnedTalentPoints,
        IReadOnlyList<string> unlockedAchievementNames,
        bool isOnlineSession)
    {
        _earnedTalentPoints = Mathf.Max(0, earnedTalentPoints);
        _unlockedAchievementNames.Clear();
        if (unlockedAchievementNames != null)
        {
            for (var i = 0; i < unlockedAchievementNames.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(unlockedAchievementNames[i]))
                {
                    _unlockedAchievementNames.Add(unlockedAchievementNames[i].Trim());
                }
            }
        }

        _isOnlineSession = isOnlineSession;
        _hasExplicitRunRewards = true;
        RefreshRunRewardTexts();
    }

    public void DisplayGameOver(bool victory, CombatResultData data = null)
    {
        if (_canvasRoot == null)
        {
            Build();
        }

        var level = data != null && data.dungeonLevel > 0 ? data.dungeonLevel : LevelRunContext.SelectedLevel;
        _hasNext = victory && LevelAccess.HasFollowingLevel(level);
        if (victory) AudioManager.PlaySfxIfReady("victory");

        if (!_hasExplicitRunRewards)
        {
            _isOnlineSession = OnlineSessionHost.Instance != null && OnlineSessionHost.Instance.IsOnlineReady;
            if (data != null && data.playerLevel > 0)
            {
                _earnedTalentPoints = TalentManager.CalculateBattleTalentPoints(data.playerLevel);
            }
        }

        _resultText.text = victory ? "胜 利" : "落 败";
        _resultText.color = victory ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkBlack;
        CombatUiFontProvider.ApplyRole(_resultText, UiFontRole.HeroTitle);

        if (_resultSealBadge != null)
        {
            _resultSealBadge.Configure(
                victory ? "胜" : "败",
                SealShape.Square,
                new Vector2(44f, 44f),
                CombatUiFontProvider.FontSizeLabel,
                solidFill: true,
                sealColor: victory ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkDeep,
                fontRole: UiFontRole.Calligraphy);
        }

        if (_heroAccentImage != null)
        {
            var heroSprite = victory ? InkUiKitAssets.HeroVictory : InkUiKitAssets.HeroStanding;
            _heroAccentImage.sprite = heroSprite;
            _heroAccentImage.color = victory
                ? new Color(1f, 1f, 1f, 0.96f)
                : new Color(0.75f, 0.72f, 0.68f, 0.72f);
            _heroAccentImage.enabled = heroSprite != null;
        }

        RefreshCombatStats(data);
        RefreshRunRewardTexts();

        _canvasRoot.SetActive(true);
        _modal?.PlayFadeIn();
        SetSettlementState(BattleSettlementState.Pending, null);
    }

    public void SetSettlementResult(BattleSettlementResult result)
    {
        SetSettlementState(result?.State ?? BattleSettlementState.Failed, result);
    }

    private void Build()
    {
        _canvasRoot = new GameObject("OverlayCanvas");
        _canvasRoot.transform.SetParent(transform, false);
        var canvas = _canvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        InkUiLayout.EnsureCanvasScaler(_canvasRoot);
        _canvasRoot.AddComponent<GraphicRaycaster>();

        _dividerTexture = InkUiArtFactory.CreateInkDividerTexture(480, 10, ShuiMoPalette.InkLight, opacity: 0.72f);

        // 左侧主角水墨动态点缀（置于卡片外侧左侧，严格仅主角，无无关动物/人物）
        var heroGo = new GameObject("HeroAccent");
        heroGo.transform.SetParent(_canvasRoot.transform, false);
        var heroRt = heroGo.AddComponent<RectTransform>();
        heroRt.anchorMin = new Vector2(0.5f, 0.5f);
        heroRt.anchorMax = new Vector2(0.5f, 0.5f);
        heroRt.pivot = new Vector2(0.5f, 0.5f);
        heroRt.anchoredPosition = new Vector2(-364f, -40f);
        heroRt.sizeDelta = new Vector2(216f, 256f);
        _heroAccentImage = heroGo.AddComponent<Image>();
        _heroAccentImage.preserveAspect = true;
        _heroAccentImage.raycastTarget = false;
        _heroAccentImage.enabled = false;

        // 主卡片：手撕毛边旧宣纸 panel-torn，保持 600x500 尺寸与单 RawImage 结构
        var panel = CreateTornResultPanel(_canvasRoot.transform, "ResultPanel", 600, 500);
        panel.transform.localPosition = Vector3.zero;

        // 统一暖宣淡墨遮罩 + 200ms 墨晕淡入
        _modal = InkModal.Attach(_canvasRoot.transform, panel, InkModal.DefaultFadeDuration, false, null, "DarkOverlay");
        _overlay = _modal.BackdropObject;
        // 保证 HeroAccent 在遮罩之上、卡片之后
        if (_overlay != null)
        {
            heroGo.transform.SetSiblingIndex(_overlay.transform.GetSiblingIndex() + 1);
        }

        // 顶部墨笔题字框
        var titleFrameGo = new GameObject("TitleCartouche");
        titleFrameGo.transform.SetParent(panel.transform, false);
        var tfRt = titleFrameGo.AddComponent<RectTransform>();
        tfRt.anchoredPosition = new Vector2(0f, 196f);
        tfRt.sizeDelta = new Vector2(288f, 76f);
        var tfImg = titleFrameGo.AddComponent<Image>();
        tfImg.sprite = InkUiKitAssets.FrameTitle;
        tfImg.color = new Color(1f, 1f, 1f, 0.58f);
        tfImg.raycastTarget = false;
        tfImg.enabled = tfImg.sprite != null;

        // 志莽行书大标题 + 朱砂/焦墨方印
        _resultText = CreateText(
            panel.transform,
            "Title",
            string.Empty,
            42,
            TextAnchor.MiddleCenter,
            UiFontRole.HeroTitle);
        _resultText.rectTransform.anchoredPosition = new Vector2(-22f, 196f);
        _resultText.rectTransform.sizeDelta = new Vector2(180f, 56f);

        _resultSealBadge = SealBadge.Create(
            panel.transform,
            "ResultSeal",
            "胜",
            SealShape.Square,
            new Vector2(44f, 44f),
            CombatUiFontProvider.FontSizeLabel,
            solidFill: true,
            sealColor: ShuiMoPalette.Vermillion,
            fontRole: UiFontRole.Calligraphy);
        _resultSealBadge.GetComponent<RectTransform>().anchoredPosition = new Vector2(76f, 196f);

        CreateDivider(panel.transform, "TitleDivider", new Vector2(0f, 152f), new Vector2(488f, 8f));

        // 战绩区（双列排布，20px 清晰可读）
        _killStatText = CreateStatLine(panel.transform, "击杀数", "0", new Vector2(-128f, 116f));
        _expStatText = CreateStatLine(panel.transform, "获得经验", "0", new Vector2(128f, 116f));
        _comboStatText = CreateStatLine(panel.transform, "最大连击", "0", new Vector2(-128f, 76f));
        _timeStatText = CreateStatLine(panel.transform, "存活时间", "00:00", new Vector2(128f, 76f));

        CreateDivider(panel.transform, "StatsDivider", new Vector2(0f, 44f), new Vector2(488f, 8f));

        // 局外成长收获区
        _talentRewardText = CreateText(
            panel.transform,
            "TalentReward",
            "获得天赋点：+0",
            CombatUiFontProvider.FontSizeLabel,
            TextAnchor.MiddleCenter,
            UiFontRole.BodyBold);
        _talentRewardText.color = ShuiMoPalette.Vermillion;
        _talentRewardText.rectTransform.anchoredPosition = new Vector2(0f, 14f);
        _talentRewardText.rectTransform.sizeDelta = new Vector2(512f, 32f);

        _achievementRewardText = CreateText(
            panel.transform,
            "AchievementReward",
            "新达成成就：无",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter,
            UiFontRole.Body);
        _achievementRewardText.color = ShuiMoPalette.InkDeep;
        _achievementRewardText.rectTransform.anchoredPosition = new Vector2(0f, -20f);
        _achievementRewardText.rectTransform.sizeDelta = new Vector2(512f, 28f);

        // 结算与服务器存档状态区
        _statusText = CreateText(
            panel.transform,
            "SettlementStatus",
            string.Empty,
            CombatUiFontProvider.FontSizeLabel,
            TextAnchor.MiddleCenter,
            UiFontRole.Calligraphy);
        _statusText.rectTransform.anchoredPosition = new Vector2(0f, -62f);
        _statusText.rectTransform.sizeDelta = new Vector2(512f, 32f);
        _statusText.color = ShuiMoPalette.InkBlack;

        _serverSaveStatusText = CreateText(
            panel.transform,
            "ServerSaveStatus",
            string.Empty,
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter,
            UiFontRole.Body);
        _serverSaveStatusText.rectTransform.anchoredPosition = new Vector2(0f, -94f);
        _serverSaveStatusText.rectTransform.sizeDelta = new Vector2(512f, 26f);
        _serverSaveStatusText.color = ShuiMoPalette.InkMedium;

        _rewardText = CreateText(
            panel.transform,
            "Reward",
            string.Empty,
            CombatUiFontProvider.FontSizeLabel,
            TextAnchor.MiddleCenter,
            UiFontRole.BodyBold);
        _rewardText.rectTransform.anchoredPosition = new Vector2(0f, -128f);
        _rewardText.rectTransform.sizeDelta = new Vector2(512f, 32f);
        _rewardText.color = ShuiMoPalette.BurntSienna;

        // 底部统一主次按钮（完整位于 600x500 面板内且互不重叠）
        _nextStageButton = CreateActionButton(
            panel.transform,
            "BtnNextStage",
            "下一关",
            InkButtonStyle.PrimaryVermilion,
            HandleNextStage,
            new Vector2(-176f, -192f),
            new Vector2(156f, 48f));
        _nextStageButton.gameObject.SetActive(false);

        _restartButton = CreateActionButton(
            panel.transform,
            "BtnRestart",
            "重试本关",
            InkButtonStyle.PrimaryVermilion,
            () => OnRestart?.Invoke(),
            new Vector2(-120f, -192f),
            new Vector2(188f, 48f));
        _restartInkButton = _restartButton.GetComponent<InkButton>();

        _menuButton = CreateActionButton(
            panel.transform,
            "BtnMainMenu",
            "返回",
            InkButtonStyle.Secondary,
            () => OnBackToMenu?.Invoke(),
            new Vector2(120f, -192f),
            new Vector2(188f, 44f));

        _retryButton = CreateActionButton(
            panel.transform,
            "BtnRetry",
            "重试",
            InkButtonStyle.PrimaryVermilion,
            RetrySettlement,
            new Vector2(0f, -192f),
            new Vector2(200f, 48f));
    }

    private GameObject CreateTornResultPanel(Transform parent, string objectName, int width, int height)
    {
        var panel = new GameObject(objectName);
        panel.transform.SetParent(parent, false);
        var rt = panel.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(width, height);

        var rawImage = panel.AddComponent<RawImage>();
        var tornSprite = InkUiKitAssets.PanelTorn;
        if (tornSprite != null && tornSprite.texture != null)
        {
            rawImage.texture = tornSprite.texture;
            rawImage.color = Color.white;
        }
        else
        {
            _fallbackPanelTexture = InkUiArtFactory.CreateAgedPaperPanelTexture(width, height);
            rawImage.texture = _fallbackPanelTexture;
            rawImage.color = Color.white;
        }

        return panel;
    }

    private void HandleNextStage()
    {
        if (_hasNext && SettlementState == BattleSettlementState.Saved) OnNextStage?.Invoke();
    }

    private void CreateDivider(Transform parent, string name, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.AddComponent<RawImage>();
        img.texture = _dividerTexture;
        img.raycastTarget = false;
    }

    private void RefreshCombatStats(CombatResultData data)
    {
        if (data == null)
        {
            SetStatText(_killStatText, "击杀数", "0");
            SetStatText(_expStatText, "获得经验", "0");
            SetStatText(_comboStatText, "最大连击", "0");
            SetStatText(_timeStatText, "存活时间", "00:00");
            return;
        }

        SetStatText(_killStatText, "击杀数", data.killCount.ToString());
        SetStatText(_expStatText, "获得经验", data.expGained.ToString());
        SetStatText(_comboStatText, "最大连击", data.maxCombo.ToString());
        SetStatText(
            _timeStatText,
            "存活时间",
            $"{data.survivalTime / 60:D2}:{data.survivalTime % 60:D2}");
    }

    private static void SetStatText(Text target, string label, string value)
    {
        if (target != null)
        {
            target.text = $"{label}：{value}";
        }
    }

    private void RefreshRunRewardTexts()
    {
        if (_talentRewardText != null)
        {
            _talentRewardText.text = $"获得天赋点：+{_earnedTalentPoints}";
        }

        if (_achievementRewardText != null)
        {
            if (_unlockedAchievementNames.Count == 0)
            {
                _achievementRewardText.text = "新达成成就：无";
                _achievementRewardText.color = ShuiMoPalette.InkMedium;
            }
            else
            {
                string joined = _unlockedAchievementNames.Count <= 3
                    ? string.Join("、", _unlockedAchievementNames)
                    : $"{string.Join("、", _unlockedAchievementNames.GetRange(0, 3))} 等{_unlockedAchievementNames.Count}项";
                _achievementRewardText.text = $"新达成成就：{joined}";
                _achievementRewardText.color = ShuiMoPalette.Vermillion;
            }
        }
    }

    private Text CreateStatLine(Transform parent, string label, string value, Vector2 position)
    {
        var statObject = new GameObject($"Stat_{label}");
        statObject.transform.SetParent(parent, false);
        var statRect = statObject.AddComponent<RectTransform>();
        statRect.anchoredPosition = position;
        statRect.sizeDelta = new Vector2(240f, 32f);

        var text = CreateText(
            statObject.transform,
            "T",
            $"{label}：{value}",
            CombatUiFontProvider.FontSizeLabel,
            TextAnchor.MiddleCenter,
            UiFontRole.Body);
        text.color = ShuiMoPalette.InkDeep;
        text.rectTransform.anchoredPosition = Vector2.zero;
        text.rectTransform.sizeDelta = new Vector2(240f, 32f);
        return text;
    }

    private static Text CreateText(
        Transform parent,
        string objectName,
        string content,
        int fontSize,
        TextAnchor alignment,
        UiFontRole role = UiFontRole.Body)
    {
        var textObject = new GameObject(objectName);
        textObject.transform.SetParent(parent, false);
        textObject.AddComponent<RectTransform>();
        var text = textObject.AddComponent<Text>();
        text.text = content;
        text.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        text.alignment = alignment;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        CombatUiFontProvider.ApplyRole(text, role);
        return text;
    }

    private static Button CreateActionButton(
        Transform parent,
        string objectName,
        string label,
        InkButtonStyle style,
        Action callback,
        Vector2 position,
        Vector2 size)
    {
        var button = InkButton.Create(
            parent,
            objectName,
            label,
            style,
            size,
            callback,
            CombatUiFontProvider.FontSizeLabel);
        var rect = button.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        return button;
    }

    private void LayoutBottomButtons(bool failed)
    {
        if (failed)
        {
            _nextStageButton.gameObject.SetActive(false);
            _restartButton.gameObject.SetActive(false);
            _menuButton.gameObject.SetActive(false);
            _retryButton.gameObject.SetActive(true);
            return;
        }

        _retryButton.gameObject.SetActive(false);
        if (_hasNext)
        {
            _nextStageButton.gameObject.SetActive(true);
            _restartButton.gameObject.SetActive(true);
            _menuButton.gameObject.SetActive(true);

            var nextRt = _nextStageButton.GetComponent<RectTransform>();
            nextRt.anchoredPosition = new Vector2(-176f, -192f);
            nextRt.sizeDelta = new Vector2(156f, 48f);

            var restartRt = _restartButton.GetComponent<RectTransform>();
            restartRt.anchoredPosition = new Vector2(0f, -192f);
            restartRt.sizeDelta = new Vector2(156f, 48f);
            _restartInkButton?.ConfigureStyle(InkButtonStyle.Secondary, "重试本关", CombatUiFontProvider.FontSizeLabel);

            var menuRt = _menuButton.GetComponent<RectTransform>();
            menuRt.anchoredPosition = new Vector2(176f, -192f);
            menuRt.sizeDelta = new Vector2(156f, 44f);
        }
        else
        {
            _nextStageButton.gameObject.SetActive(false);
            _restartButton.gameObject.SetActive(true);
            _menuButton.gameObject.SetActive(true);

            var restartRt = _restartButton.GetComponent<RectTransform>();
            restartRt.anchoredPosition = new Vector2(-120f, -192f);
            restartRt.sizeDelta = new Vector2(192f, 48f);
            _restartInkButton?.ConfigureStyle(InkButtonStyle.PrimaryVermilion, "重试本关", CombatUiFontProvider.FontSizeLabel);

            var menuRt = _menuButton.GetComponent<RectTransform>();
            menuRt.anchoredPosition = new Vector2(120f, -192f);
            menuRt.sizeDelta = new Vector2(192f, 44f);
        }
    }

    private void SetSettlementState(BattleSettlementState state, BattleSettlementResult result)
    {
        if (state == BattleSettlementState.Saved && SettlementState != state && result?.RewardGold > 0)
            AudioManager.PlaySfxIfReady("ui_coin");
        SettlementState = state;
        var saved = state == BattleSettlementState.Saved;
        var failed = state == BattleSettlementState.Failed;

        LayoutBottomButtons(failed);
        if (saved && !_isOnlineSession && StyleUnlockStore.OfflineGold >= StyleUnlockStore.UnlockGoldCost && _styleUnlocks == null)
        {
            _styleUnlocks = StyleUnlockBoard.Open(_canvasRoot.transform);
            var rect = _styleUnlocks.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-8f, -8f);
            rect.localScale = Vector3.one * 0.54f;
        }
        _nextStageButton.interactable = saved;
        _restartButton.interactable = saved;
        _menuButton.interactable = saved;
        _retryButton.interactable = failed;

        _statusText.text = saved ? "结算完成" : failed ? "结算失败" : "结算中";
        _rewardText.text = saved && result != null ? $"金币 {result.RewardGold}  经验 {result.RewardExp}" : string.Empty;

        if (_serverSaveStatusText != null)
        {
            if (_isOnlineSession)
            {
                _serverSaveStatusText.text = saved
                    ? "服务器存档：已保存"
                    : failed
                        ? "服务器存档：保存失败，请点击重试"
                        : "服务器存档：同步中...";
                _serverSaveStatusText.color = failed ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkMedium;
            }
            else
            {
                _serverSaveStatusText.text = saved
                    ? "本地存档：已保存（离线游玩）"
                    : failed
                        ? "存档保存失败，请点击重试"
                        : "本地存档：保存中...";
                _serverSaveStatusText.color = failed ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkMedium;
            }
        }
    }

    private void RetrySettlement()
    {
        if (SettlementState == BattleSettlementState.Failed && OnRetry?.Invoke() == true)
        {
            SetSettlementState(BattleSettlementState.Pending, null);
        }
    }

    private void OnDestroy()
    {
        OnNextStage = null;
        OnRestart = null;
        OnBackToMenu = null;
        OnRetry = null;

        if (_dividerTexture != null) { Destroy(_dividerTexture); _dividerTexture = null; }
        if (_fallbackPanelTexture != null) { Destroy(_fallbackPanelTexture); _fallbackPanelTexture = null; }

        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
        }
    }
}
