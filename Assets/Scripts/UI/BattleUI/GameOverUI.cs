using System;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Online;
using UnityEngine;
using UnityEngine.UI;

public class GameOverUI : MonoBehaviour
{
    public static GameOverUI Instance { get; private set; }

    public event Action OnRestart;
    public event Action OnBackToMenu;
    public event Func<bool> OnRetry;

    private GameObject _overlay;
    private Text _resultText;
    private Font _font;
    private GameObject _canvasRoot;
    private Texture2D _overlayTexture;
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

        RefreshCombatStats(data);
        RefreshRunRewardTexts();

        _canvasRoot.SetActive(true);
        SetSettlementState(BattleSettlementState.Pending, null);
    }

    public void SetSettlementResult(BattleSettlementResult result)
    {
        SetSettlementState(result?.State ?? BattleSettlementState.Failed, result);
    }

    private void Build()
    {
        _font = CombatUiFontProvider.GetRegularFont();

        _canvasRoot = new GameObject("OverlayCanvas");
        _canvasRoot.transform.SetParent(transform, false);
        var canvas = _canvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = _canvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        _canvasRoot.AddComponent<GraphicRaycaster>();

        _overlay = new GameObject("DarkOverlay");
        _overlay.transform.SetParent(_canvasRoot.transform, false);
        var overlayImage = _overlay.AddComponent<RawImage>();
        _overlayTexture = MakeOverlayTexture(4, 4);
        overlayImage.texture = _overlayTexture;
        overlayImage.color = new Color(0x1A / 255f, 0x19 / 255f, 0x17 / 255f, 0.72f);
        var overlayRect = _overlay.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.sizeDelta = Vector2.zero;

        // 兼容既定视觉测试面板尺寸：600 x 500，内部按 8px 网格排布
        var panel = CreatePanel(_canvasRoot.transform, "ResultPanel", 600, 500);
        panel.transform.localPosition = Vector3.zero;

        _resultText = CreateText(
            panel.transform,
            "Title",
            string.Empty,
            CombatUiFontProvider.FontSizeTitle,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        _resultText.rectTransform.anchoredPosition = new Vector2(0f, 192f);
        _resultText.rectTransform.sizeDelta = new Vector2(360f, 72f);

        // 战绩区（双列排布，留白清晰）
        _killStatText = CreateStatLine(panel.transform, "击杀数", "0", new Vector2(-128f, 120f));
        _expStatText = CreateStatLine(panel.transform, "获得经验", "0", new Vector2(128f, 120f));
        _comboStatText = CreateStatLine(panel.transform, "最大连击", "0", new Vector2(-128f, 80f));
        _timeStatText = CreateStatLine(panel.transform, "存活时间", "00:00", new Vector2(128f, 80f));

        // 局外成长收获区
        _talentRewardText = CreateText(
            panel.transform,
            "TalentReward",
            "获得天赋点：+0",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        _talentRewardText.color = ShuiMoPalette.Vermillion;
        _talentRewardText.rectTransform.anchoredPosition = new Vector2(0f, 24f);
        _talentRewardText.rectTransform.sizeDelta = new Vector2(544f, 40f);

        _achievementRewardText = CreateText(
            panel.transform,
            "AchievementReward",
            "新达成成就：无",
            CombatUiFontProvider.FontSizeCaption,
            TextAnchor.MiddleCenter);
        _achievementRewardText.color = ShuiMoPalette.InkDeep;
        _achievementRewardText.rectTransform.anchoredPosition = new Vector2(0f, -16f);
        _achievementRewardText.rectTransform.sizeDelta = new Vector2(544f, 36f);

        // 结算与服务器存档状态区
        _statusText = CreateText(
            panel.transform,
            "SettlementStatus",
            string.Empty,
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        _statusText.rectTransform.anchoredPosition = new Vector2(0f, -64f);
        _statusText.rectTransform.sizeDelta = new Vector2(544f, 40f);
        _statusText.color = ShuiMoPalette.InkBlack;

        _serverSaveStatusText = CreateText(
            panel.transform,
            "ServerSaveStatus",
            string.Empty,
            CombatUiFontProvider.FontSizeCaption,
            TextAnchor.MiddleCenter);
        _serverSaveStatusText.rectTransform.anchoredPosition = new Vector2(0f, -96f);
        _serverSaveStatusText.rectTransform.sizeDelta = new Vector2(544f, 28f);
        _serverSaveStatusText.color = ShuiMoPalette.InkMedium;

        _rewardText = CreateText(
            panel.transform,
            "Reward",
            string.Empty,
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter);
        _rewardText.rectTransform.anchoredPosition = new Vector2(0f, -132f);
        _rewardText.rectTransform.sizeDelta = new Vector2(544f, 36f);
        _rewardText.color = ShuiMoPalette.BurntSienna;

        // 底部操作按钮（完整位于 600x500 面板内且互不重叠）
        _restartButton = CreateInkButton(
            panel.transform,
            "BtnRestart",
            "再来一局",
            () => OnRestart?.Invoke(),
            new Vector2(-136f, -196f));
        _menuButton = CreateInkButton(
            panel.transform,
            "BtnMainMenu",
            "返回主菜单",
            () => OnBackToMenu?.Invoke(),
            new Vector2(136f, -196f));
        _retryButton = CreateInkButton(
            panel.transform,
            "BtnRetry",
            "重试",
            RetrySettlement,
            new Vector2(0f, -196f));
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

    private Texture2D MakeOverlayTexture(int width, int height)
    {
        var texture = new Texture2D(width, height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                texture.SetPixel(x, y, Color.white);
            }
        }

        texture.filterMode = FilterMode.Bilinear;
        texture.Apply();
        return texture;
    }

    private Text CreateStatLine(Transform parent, string label, string value, Vector2 position)
    {
        var statObject = new GameObject($"Stat_{label}");
        statObject.transform.SetParent(parent, false);
        var statRect = statObject.AddComponent<RectTransform>();
        statRect.anchoredPosition = position;
        statRect.sizeDelta = new Vector2(272f, 40f);

        var text = CreateText(
            statObject.transform,
            "T",
            $"{label}：{value}",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter);
        text.color = ShuiMoPalette.InkDeep;
        text.rectTransform.anchoredPosition = Vector2.zero;
        text.rectTransform.sizeDelta = new Vector2(272f, 40f);
        return text;
    }

    private GameObject CreatePanel(Transform parent, string objectName, int width, int height)
    {
        var panel = new GameObject(objectName);
        panel.transform.SetParent(parent, false);
        panel.AddComponent<RectTransform>();
        var inkPanel = panel.AddComponent<InkPanel>();
        inkPanel.Configure(width, height);
        return panel;
    }

    private Text CreateText(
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
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        CombatUiFontProvider.Apply(text, weight);
        return text;
    }

    private Button CreateInkButton(
        Transform parent,
        string objectName,
        string label,
        Action callback,
        Vector2 position)
    {
        var buttonObject = new GameObject(objectName);
        buttonObject.transform.SetParent(parent, false);
        var rect = buttonObject.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(224f, 56f);

        var inkButton = buttonObject.AddComponent<InkButton>();
        inkButton.buttonText = label;
        inkButton.fontSize = CombatUiFontProvider.FontSizeBody;
        var button = buttonObject.GetComponent<Button>();
        button.onClick.AddListener(() => callback());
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
        if (_overlayTexture != null)
        {
            Destroy(_overlayTexture);
            _overlayTexture = null;
        }

        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
        }
    }
}
