using System;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Online;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 战斗结算弹窗（960x540 参考分辨率）：
/// - 背后使用 InkModal 半透明淡墨晕染遮罩 + 200ms 墨晕淡入；
/// - ResultPanel 保持 600x500 旧纸墨边面板，所有文字 >= 16px（标题 32、战绩/奖励/按钮 20、说明 16）；
/// - 主按钮“再来一局”/“重试”采用浓墨笔刷底+宣纸字，次按钮“返回主菜单”采用墨字+下方一笔淡墨。
/// </summary>
public class GameOverUI : MonoBehaviour
{
    public static GameOverUI Instance { get; private set; }

    public event Action OnRestart;
    public event Action OnBackToMenu;
    public event Func<bool> OnRetry;

    private GameObject _overlay;
    private Text _resultText;
    private GameObject _canvasRoot;
    private InkModal _modal;
    private Texture2D _dividerTexture;
    private Sprite _victorySealSprite;
    private Sprite _defeatSealSprite;
    private Image _resultSealImage;
    private Text _resultSealGlyph;
    private Text _killStatText;
    private Text _expStatText;
    private Text _comboStatText;
    private Text _timeStatText;
    private Text _talentRewardText;
    private Text _achievementRewardText;
    private Text _statusText;
    private Text _serverSaveStatusText;
    private Text _rewardText;
    private Button _restartButton;
    private Button _menuButton;
    private Button _retryButton;

    private int _earnedTalentPoints;
    private readonly List<string> _unlockedAchievementNames = new List<string>();
    private bool _hasExplicitRunRewards;
    private bool _isOnlineSession;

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

    /// <summary>
    /// 设置本局局外成长结算信息（获得的天赋点、新完成的成就与是否在线存档）。
    /// </summary>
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

    /// <summary>
    /// 设置本局局外成长结算信息（按成就名称列表）。
    /// </summary>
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
        if (_resultSealImage != null && _resultSealGlyph != null)
        {
            _resultSealImage.sprite = victory ? _victorySealSprite : _defeatSealSprite;
            _resultSealGlyph.text = victory ? "胜" : "败";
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
        _victorySealSprite = InkUiArtFactory.CreateSealSprite(64, ShuiMoPalette.Vermillion);
        _defeatSealSprite = InkUiArtFactory.CreateSealSprite(64, ShuiMoPalette.InkDeep);

        // 保持 600 x 500 面板尺寸（960x540 参考分辨率下清晰饱满，且兼容既有测试断言）
        var panel = CreatePanel(_canvasRoot.transform, "ResultPanel", 600, 500);
        panel.transform.localPosition = Vector3.zero;

        // 统一淡墨晕染遮罩 + 200ms 墨晕淡入
        _modal = InkModal.Attach(_canvasRoot.transform, panel, InkModal.DefaultFadeDuration, false, null, "DarkOverlay");
        _overlay = _modal.BackdropObject;

        // 标题 + 水墨方印
        _resultText = CreateText(
            panel.transform,
            "Title",
            string.Empty,
            CombatUiFontProvider.FontSizeTitle,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        _resultText.rectTransform.anchoredPosition = new Vector2(-20f, 196f);
        _resultText.rectTransform.sizeDelta = new Vector2(160f, 48f);

        var sealGo = new GameObject("ResultSeal");
        sealGo.transform.SetParent(panel.transform, false);
        var sealRt = sealGo.AddComponent<RectTransform>();
        sealRt.anchoredPosition = new Vector2(68f, 196f);
        sealRt.sizeDelta = new Vector2(40f, 40f);
        _resultSealImage = sealGo.AddComponent<Image>();
        _resultSealImage.sprite = _victorySealSprite;
        _resultSealGlyph = CreateText(sealGo.transform, "SealGlyph", "胜", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontWeight.Bold);
        _resultSealGlyph.color = ShuiMoPalette.RicePaper;
        _resultSealGlyph.rectTransform.anchorMin = Vector2.zero;
        _resultSealGlyph.rectTransform.anchorMax = Vector2.one;
        _resultSealGlyph.rectTransform.offsetMin = Vector2.zero;
        _resultSealGlyph.rectTransform.offsetMax = Vector2.zero;

        CreateDivider(panel.transform, "TitleDivider", new Vector2(0f, 156f), new Vector2(496f, 8f));

        // 战绩区（双列排布，20px 清晰可读）
        _killStatText = CreateStatLine(panel.transform, "击杀数", "0", new Vector2(-128f, 120f));
        _expStatText = CreateStatLine(panel.transform, "获得经验", "0", new Vector2(128f, 120f));
        _comboStatText = CreateStatLine(panel.transform, "最大连击", "0", new Vector2(-128f, 80f));
        _timeStatText = CreateStatLine(panel.transform, "存活时间", "00:00", new Vector2(128f, 80f));

        CreateDivider(panel.transform, "StatsDivider", new Vector2(0f, 48f), new Vector2(496f, 8f));

        // 局外成长收获区（20px + 16px）
        _talentRewardText = CreateText(
            panel.transform,
            "TalentReward",
            "获得天赋点：+0",
            CombatUiFontProvider.FontSizeLabel,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        _talentRewardText.color = ShuiMoPalette.Vermillion;
        _talentRewardText.rectTransform.anchoredPosition = new Vector2(0f, 16f);
        _talentRewardText.rectTransform.sizeDelta = new Vector2(520f, 32f);

        _achievementRewardText = CreateText(
            panel.transform,
            "AchievementReward",
            "新达成成就：无",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter);
        _achievementRewardText.color = ShuiMoPalette.InkDeep;
        _achievementRewardText.rectTransform.anchoredPosition = new Vector2(0f, -20f);
        _achievementRewardText.rectTransform.sizeDelta = new Vector2(520f, 28f);

        // 结算与服务器存档状态区（20px / 16px / 20px）
        _statusText = CreateText(
            panel.transform,
            "SettlementStatus",
            string.Empty,
            CombatUiFontProvider.FontSizeLabel,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        _statusText.rectTransform.anchoredPosition = new Vector2(0f, -64f);
        _statusText.rectTransform.sizeDelta = new Vector2(520f, 32f);
        _statusText.color = ShuiMoPalette.InkBlack;

        _serverSaveStatusText = CreateText(
            panel.transform,
            "ServerSaveStatus",
            string.Empty,
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter);
        _serverSaveStatusText.rectTransform.anchoredPosition = new Vector2(0f, -96f);
        _serverSaveStatusText.rectTransform.sizeDelta = new Vector2(520f, 26f);
        _serverSaveStatusText.color = ShuiMoPalette.InkMedium;

        _rewardText = CreateText(
            panel.transform,
            "Reward",
            string.Empty,
            CombatUiFontProvider.FontSizeLabel,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        _rewardText.rectTransform.anchoredPosition = new Vector2(0f, -132f);
        _rewardText.rectTransform.sizeDelta = new Vector2(520f, 32f);
        _rewardText.color = ShuiMoPalette.BurntSienna;

        // 底部统一主次按钮（完整位于 600x500 面板内且互不重叠）
        _restartButton = CreateActionButton(
            panel.transform,
            "BtnRestart",
            "再来一局",
            InkButtonStyle.Primary,
            () => OnRestart?.Invoke(),
            new Vector2(-128f, -196f));
        _menuButton = CreateActionButton(
            panel.transform,
            "BtnMainMenu",
            "返回主菜单",
            InkButtonStyle.Secondary,
            () => OnBackToMenu?.Invoke(),
            new Vector2(128f, -196f));
        _retryButton = CreateActionButton(
            panel.transform,
            "BtnRetry",
            "重试",
            InkButtonStyle.Primary,
            RetrySettlement,
            new Vector2(0f, -196f));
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
        statRect.sizeDelta = new Vector2(248f, 32f);

        var text = CreateText(
            statObject.transform,
            "T",
            $"{label}：{value}",
            CombatUiFontProvider.FontSizeLabel,
            TextAnchor.MiddleCenter);
        text.color = ShuiMoPalette.InkDeep;
        text.rectTransform.anchoredPosition = Vector2.zero;
        text.rectTransform.sizeDelta = new Vector2(248f, 32f);
        return text;
    }

    private static GameObject CreatePanel(Transform parent, string objectName, int width, int height)
    {
        var panel = new GameObject(objectName);
        panel.transform.SetParent(parent, false);
        panel.AddComponent<RectTransform>();
        var inkPanel = panel.AddComponent<InkPanel>();
        inkPanel.Configure(width, height);
        return panel;
    }

    private static Text CreateText(
        Transform parent,
        string objectName,
        string content,
        int fontSize,
        TextAnchor alignment,
        UiFontWeight weight = UiFontWeight.Regular)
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
        CombatUiFontProvider.Apply(text, weight);
        return text;
    }

    private static Button CreateActionButton(
        Transform parent,
        string objectName,
        string label,
        InkButtonStyle style,
        Action callback,
        Vector2 position)
    {
        var button = InkButton.Create(
            parent,
            objectName,
            label,
            style,
            new Vector2(208f, 48f),
            callback,
            CombatUiFontProvider.FontSizeLabel);
        var rect = button.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        return button;
    }

    private void SetSettlementState(BattleSettlementState state, BattleSettlementResult result)
    {
        SettlementState = state;
        var saved = state == BattleSettlementState.Saved;
        var failed = state == BattleSettlementState.Failed;
        _restartButton.interactable = saved;
        _menuButton.interactable = saved;
        _restartButton.gameObject.SetActive(!failed);
        _menuButton.gameObject.SetActive(!failed);
        _retryButton.gameObject.SetActive(failed);
        _retryButton.interactable = failed;
        _statusText.text = saved ? "结算完成" : failed ? "结算失败" : "结算中";
        _rewardText.text = saved ? $"金币 {result.RewardGold}  经验 {result.RewardExp}" : string.Empty;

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
        OnRestart = null;
        OnBackToMenu = null;
        OnRetry = null;

        if (_dividerTexture != null) { Destroy(_dividerTexture); _dividerTexture = null; }
        DestroySprite(ref _victorySealSprite);
        DestroySprite(ref _defeatSealSprite);

        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
        }
    }

    private static void DestroySprite(ref Sprite sprite)
    {
        if (sprite != null)
        {
            if (sprite.texture != null) Destroy(sprite.texture);
            Destroy(sprite);
            sprite = null;
        }
    }
}
