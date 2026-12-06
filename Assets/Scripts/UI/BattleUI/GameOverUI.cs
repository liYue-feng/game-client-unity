using System;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Online;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 战斗结算界面（1:1 还原概念稿 A-splash_4-victory，规格见 F:\ui-concepts\spec-1to1.md 第 4 节）：
/// - 胜利全屏铺 plate-victory，落败全屏铺 plate-defeat（底图已含小剑客与小猫，不再叠加立绘，面板背后不压灰暗遮罩）；
/// - 按规格百分比坐标精确摆放：撕边宣纸面板（40.8..98.3, 31.9..94.8）、标题笔刷框与志莽行书“胜利/落败”、
///   标题印章、四行统计、竖向分隔墨线、4 个水墨奖励槽及主次按钮；
/// - 移除结算页右上角旧流派解锁小面板（改由正式水墨流派卷轴页 StyleScrollUI 承接）。
/// </summary>
public class GameOverUI : MonoBehaviour
{
    public static GameOverUI Instance { get; private set; }

    // 撕边宣纸面板在全屏的百分比坐标（原点左上）
    private const float PanelX0 = 40.8f;
    private const float PanelY0 = 31.9f;
    private const float PanelX1 = 98.3f;
    private const float PanelY1 = 94.8f;

    public event Action OnNextStage;
    public event Action OnRestart;
    public event Action OnBackToMenu;
    public event Func<bool> OnRetry;

    private GameObject _overlay;
    private GameObject _canvasRoot;
    private Image _plateImage;
    private Text _resultText;
    private InkModal _modal;
    private Texture2D _verticalDividerTexture;
    private Texture2D _fallbackPanelTexture;
    private Texture2D _titleInnerPaperTexture;
    private SealBadge _resultSealBadge;
    private Text _killStatText;
    private Text _expStatText;
    private Text _timeStatText;
    private Text _comboStatText;
    private Text _talentRewardText;
    private Text _achievementRewardText;
    private Text _statusText;
    private Text _serverSaveStatusText;
    private Text _rewardText;
    private Text[] _rewardSlotQtyTexts = new Text[4];
    private readonly List<Sprite> _ownedSprites = new List<Sprite>();
    private Button _nextStageButton;
    private Button _restartButton;
    private Button _menuButton;
    private Button _retryButton;
    private InkButton _restartInkButton;

    private int _earnedTalentPoints;
    private readonly List<string> _unlockedAchievementNames = new List<string>();
    private readonly HashSet<string> _shownServerAwards = new HashSet<string>(StringComparer.Ordinal);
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
        _shownServerAwards.Clear();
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

        if (_plateImage != null)
        {
            Sprite plate = victory ? InkUiKitAssets.PlateVictory : (InkUiKitAssets.PlateDefeat ?? InkUiKitAssets.PlateVictory);
            _plateImage.sprite = plate;
            _plateImage.color = (!victory && InkUiKitAssets.PlateDefeat == null)
                ? new Color(0.68f, 0.66f, 0.64f, 1f)
                : Color.white;
            _plateImage.enabled = plate != null;
        }

        _resultText.text = victory ? "胜 利" : "落 败";
        _resultText.color = victory ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkBlack;
        CombatUiFontProvider.ApplyRole(_resultText, UiFontRole.HeroTitle);

        if (_resultSealBadge != null)
        {
            _resultSealBadge.Configure(
                victory ? "胜" : "败",
                SealShape.Square,
                new Vector2(36f, 44f),
                CombatUiFontProvider.FontSizeBody,
                solidFill: true,
                sealColor: victory ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkDeep,
                fontRole: UiFontRole.Calligraphy);
            _resultSealBadge.SealImage.preserveAspect = false;
            PlaceInPanelFromScreenPct(_resultSealBadge.GetComponent<RectTransform>(), 81.3f, 21.5f, 84.6f, 29.6f);
        }

        RefreshCombatStats(data);
        RefreshRunRewardTexts();

        _canvasRoot.SetActive(true);
        _modal?.PlayFadeIn();
        SetSettlementState(BattleSettlementState.Pending, null);
    }

    public void SetSettlementResult(BattleSettlementResult result)
    {
        if (_isOnlineSession && result?.State == BattleSettlementState.Saved && result.Archive != null)
        {
            var achievements = AchievementManager.ExistingInstance;
            foreach (var id in result.UnlockedAchievements)
            {
                var award = achievements?.AllAchievements.Find(item => item.IsServerAwarded && item.id == id);
                if (award == null || !_shownServerAwards.Add(id)) continue;
                _unlockedAchievementNames.Add(award.displayName);
                _earnedTalentPoints += award.rewardTalentPoints;
            }
        }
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

        _verticalDividerTexture = InkUiArtFactory.CreateVerticalInkDividerTexture(12, 220, ShuiMoPalette.InkDeep, opacity: 0.85f);

        // 1. 全屏概念底图（plate-victory / plate-defeat，面板背后不再压灰暗遮罩）
        var plateGo = new GameObject("ResultBackdropPlate");
        plateGo.transform.SetParent(_canvasRoot.transform, false);
        var plateRt = plateGo.AddComponent<RectTransform>();
        plateRt.anchorMin = Vector2.zero;
        plateRt.anchorMax = Vector2.one;
        plateRt.offsetMin = Vector2.zero;
        plateRt.offsetMax = Vector2.zero;
        _plateImage = plateGo.AddComponent<Image>();
        _plateImage.preserveAspect = false;
        _plateImage.color = Color.white;
        _plateImage.raycastTarget = true;

        // 2. 撕边宣纸主面板（规格 40.8, 31.9, 98.3, 94.8）
        var panel = CreateTornResultPanel(_canvasRoot.transform, "ResultPanel");
        InkUiLayout.ApplyScreenPercentRect(panel.GetComponent<RectTransform>(), PanelX0, PanelY0, PanelX1, PanelY1);

        // 3. 挂接 InkModal（保留 200ms 墨晕淡入与 _overlay 对象兼容，但背景全透明不压暗底图）
        _modal = InkModal.Attach(_canvasRoot.transform, panel, InkModal.DefaultFadeDuration, false, null, "DarkOverlay");
        _modal.SetBackdropTransparent(true);
        _overlay = _modal.BackdropObject;
        if (_overlay != null)
        {
            plateGo.transform.SetAsFirstSibling();
        }

        // 4. 标题笔刷框（规格 53.3, 22.2, 85.8, 41.5）+ 志莽行书“胜利/落败”
        var titleFrameGo = new GameObject("TitleCartouche");
        titleFrameGo.transform.SetParent(panel.transform, false);
        PlaceInPanelFromScreenPct(titleFrameGo.AddComponent<RectTransform>(), 53.3f, 22.2f, 85.8f, 41.5f);

        var titleInnerGo = new GameObject("TitleInnerPaper");
        titleInnerGo.transform.SetParent(titleFrameGo.transform, false);
        var innerRt = titleInnerGo.AddComponent<RectTransform>();
        innerRt.anchorMin = new Vector2(0.10f, 0.16f);
        innerRt.anchorMax = new Vector2(0.90f, 0.84f);
        innerRt.offsetMin = Vector2.zero;
        innerRt.offsetMax = Vector2.zero;
        var innerImg = titleInnerGo.AddComponent<RawImage>();
        _titleInnerPaperTexture = CreateSoftPaperBackTexture(128, 64, ShuiMoPalette.RicePaper, 0.90f);
        innerImg.texture = _titleInnerPaperTexture;
        innerImg.raycastTarget = false;

        var tfBorderGo = new GameObject("TitleBrushBorder");
        tfBorderGo.transform.SetParent(titleFrameGo.transform, false);
        Stretch(tfBorderGo.AddComponent<RectTransform>());
        var tfImg = tfBorderGo.AddComponent<Image>();
        tfImg.sprite = InkUiKitAssets.FrameTitle;
        tfImg.color = new Color(1f, 1f, 1f, 0.96f);
        tfImg.preserveAspect = false;
        tfImg.raycastTarget = false;
        tfImg.enabled = tfImg.sprite != null;

        _resultText = CreateText(
            titleFrameGo.transform,
            "Title",
            string.Empty,
            46,
            TextAnchor.MiddleCenter,
            UiFontRole.HeroTitle);
        Stretch(_resultText.rectTransform);

        // 5. 标题朱砂印章（规格 81.3, 21.5, 84.6, 29.6）
        _resultSealBadge = SealBadge.Create(
            panel.transform,
            "ResultSeal",
            "胜",
            SealShape.Square,
            new Vector2(36f, 44f),
            CombatUiFontProvider.FontSizeBody,
            solidFill: true,
            sealColor: ShuiMoPalette.Vermillion,
            fontRole: UiFontRole.Calligraphy);
        _resultSealBadge.SealImage.preserveAspect = false;
        PlaceInPanelFromScreenPct(_resultSealBadge.GetComponent<RectTransform>(), 81.3f, 21.5f, 84.6f, 29.6f);

        // 6. 左侧四行统计（图标列 x 44.2..47.5，数值笔刷 x 47.9..58.8）
        _killStatText = CreateConceptStatRow(panel.transform, "Stat_击杀", "斩", "击杀 0", 44.4f, 49.6f);
        _expStatText = CreateConceptStatRow(panel.transform, "Stat_经验", "修", "经验 0", 51.9f, 56.6f);
        _timeStatText = CreateConceptStatRow(panel.transform, "Stat_用时", "时", "用时 00:00", 59.0f, 63.7f);
        _comboStatText = CreateConceptStatRow(panel.transform, "Stat_连击", "连", "连击 0", 66.4f, 71.1f);

        // 7. 分隔竖线（规格 x 62.7，y 44.4..68.1）
        var vDivGo = new GameObject("VerticalDivider");
        vDivGo.transform.SetParent(panel.transform, false);
        PlaceInPanelFromScreenPct(vDivGo.AddComponent<RectTransform>(), 62.3f, 44.4f, 63.1f, 68.1f);
        var vDivImg = vDivGo.AddComponent<RawImage>();
        vDivImg.texture = _verticalDividerTexture;
        vDivImg.raycastTarget = false;

        // 8. 结算状态与存档说明（上下分行，彻底杜绝重叠，全部深墨可读 >= 16px）
        _statusText = CreateText(
            panel.transform,
            "SettlementStatus",
            string.Empty,
            CombatUiFontProvider.FontSizeLabel,
            TextAnchor.MiddleLeft,
            UiFontRole.Calligraphy);
        _statusText.color = ShuiMoPalette.InkBlack;
        PlaceInPanelFromScreenPct(_statusText.rectTransform, 65.5f, 41.2f, 95.8f, 45.2f);

        _serverSaveStatusText = CreateText(
            panel.transform,
            "ServerSaveStatus",
            string.Empty,
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleLeft,
            UiFontRole.Body);
        _serverSaveStatusText.color = ShuiMoPalette.InkDeep;
        PlaceInPanelFromScreenPct(_serverSaveStatusText.rectTransform, 65.5f, 45.4f, 95.8f, 49.0f);

        // 9. 右侧 4 个奖励物品槽（规格 x: 65.8..71.7, 74.2..79.6, 82.1..87.7, 90.3..95.4；y: 50.4..61.5；数量标签 y: 63.0..65.5）
        float[,] rewardCols =
        {
            { 65.8f, 71.7f },
            { 74.2f, 79.6f },
            { 82.1f, 87.7f },
            { 90.3f, 95.4f }
        };
        string[] defaultQty = { "+0", "+0", "+0", "无" };
        for (int i = 0; i < 4; i++)
        {
            var iconGo = new GameObject($"RewardIcon_{i + 1}");
            iconGo.transform.SetParent(panel.transform, false);
            PlaceInPanelFromScreenPct(iconGo.AddComponent<RectTransform>(), rewardCols[i, 0], 50.4f, rewardCols[i, 1], 61.5f);
            var iconImg = iconGo.AddComponent<Image>();
            var sprite = InkUiArtFactory.CreateResultRewardIconSprite(i, 72);
            _ownedSprites.Add(sprite);
            iconImg.sprite = sprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            var qtyBarGo = new GameObject($"RewardQtyBg_{i + 1}");
            qtyBarGo.transform.SetParent(panel.transform, false);
            PlaceInPanelFromScreenPct(qtyBarGo.AddComponent<RectTransform>(), rewardCols[i, 0] - 0.3f, 62.6f, rewardCols[i, 1] + 0.3f, 66.2f);
            var qtyBg = qtyBarGo.AddComponent<Image>();
            if (InkUiKitAssets.BarTrack != null)
            {
                qtyBg.sprite = InkUiKitAssets.BarTrack;
                qtyBg.color = new Color(0.55f, 0.52f, 0.48f, 0.42f);
            }
            else
            {
                qtyBg.color = new Color(ShuiMoPalette.InkPale.r, ShuiMoPalette.InkPale.g, ShuiMoPalette.InkPale.b, 0.45f);
            }
            qtyBg.raycastTarget = false;

            var qtyTxt = CreateText(
                qtyBarGo.transform,
                $"RewardQty_{i + 1}",
                defaultQty[i],
                CombatUiFontProvider.FontSizeBody,
                TextAnchor.MiddleCenter,
                UiFontRole.BodyBold);
            qtyTxt.color = ShuiMoPalette.InkBlack;
            Stretch(qtyTxt.rectTransform);
            _rewardSlotQtyTexts[i] = qtyTxt;
        }

        // 10. 局外奖励摘要行（位于奖励槽下方、按钮上方，保持原有节点名兼容全部回归测试）
        _talentRewardText = CreateText(
            panel.transform,
            "TalentReward",
            "获得天赋点：+0",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleLeft,
            UiFontRole.BodyBold);
        _talentRewardText.color = ShuiMoPalette.Vermillion;
        PlaceInPanelFromScreenPct(_talentRewardText.rectTransform, 65.5f, 67.2f, 80.5f, 70.6f);

        _rewardText = CreateText(
            panel.transform,
            "Reward",
            string.Empty,
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleRight,
            UiFontRole.BodyBold);
        _rewardText.color = ShuiMoPalette.InkDeep;
        PlaceInPanelFromScreenPct(_rewardText.rectTransform, 80.0f, 67.2f, 95.8f, 70.6f);

        _achievementRewardText = CreateText(
            panel.transform,
            "AchievementReward",
            "新达成成就：无",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleLeft,
            UiFontRole.Body);
        _achievementRewardText.color = ShuiMoPalette.InkDeep;
        PlaceInPanelFromScreenPct(_achievementRewardText.rectTransform, 65.5f, 70.8f, 95.8f, 74.2f);

        // 11. 底部主次按钮（精确对齐规格第 4 节坐标）
        _nextStageButton = CreateActionButton(
            panel.transform,
            "BtnNextStage",
            "下一关",
            InkButtonStyle.PrimaryVermilion,
            HandleNextStage,
            60.2f, 75.9f, 81.0f, 85.9f,
            24);
        _nextStageButton.gameObject.SetActive(false);

        _restartButton = CreateActionButton(
            panel.transform,
            "BtnRestart",
            "重试本关",
            InkButtonStyle.Primary,
            () => OnRestart?.Invoke(),
            45.8f, 81.8f, 58.3f, 88.1f,
            CombatUiFontProvider.FontSizeLabel);
        _restartInkButton = _restartButton.GetComponent<InkButton>();

        _menuButton = CreateActionButton(
            panel.transform,
            "BtnMainMenu",
            "返回",
            InkButtonStyle.Primary,
            () => OnBackToMenu?.Invoke(),
            83.1f, 81.8f, 95.6f, 88.1f,
            CombatUiFontProvider.FontSizeLabel);

        _retryButton = CreateActionButton(
            panel.transform,
            "BtnRetry",
            "重试",
            InkButtonStyle.PrimaryVermilion,
            RetrySettlement,
            60.2f, 75.9f, 81.0f, 85.9f,
            24);
    }

    private GameObject CreateTornResultPanel(Transform parent, string objectName)
    {
        var panel = new GameObject(objectName);
        panel.transform.SetParent(parent, false);
        panel.AddComponent<RectTransform>();

        // 主卡片：手撕旧宣纸（panel-torn），并在纸心柔和叠亮宣纸底色，严格匹配概念稿 29.9% 宣纸色调基准
        var rawImage = panel.AddComponent<RawImage>();
        var tornSprite = InkUiKitAssets.PanelTorn;
        if (tornSprite != null && tornSprite.texture != null)
        {
            rawImage.texture = tornSprite.texture;
            rawImage.color = Color.white;
        }
        else
        {
            _fallbackPanelTexture = InkUiArtFactory.CreateAgedPaperPanelTexture(552, 340);
            rawImage.texture = _fallbackPanelTexture;
            rawImage.color = Color.white;
        }

        // 纸心亮宣纸提亮层（避开撕纸毛边，保留四角墨渍与撕边轮廓，使纸面亮度还原至 #F2ECE0 宣纸基调）
        var brightPaperGo = new GameObject("RicePaperBrightCore");
        brightPaperGo.transform.SetParent(panel.transform, false);
        var bpRt = brightPaperGo.AddComponent<RectTransform>();
        bpRt.anchorMin = new Vector2(0.035f, 0.045f);
        bpRt.anchorMax = new Vector2(0.965f, 0.955f);
        bpRt.offsetMin = Vector2.zero;
        bpRt.offsetMax = Vector2.zero;
        var bpImg = brightPaperGo.AddComponent<RawImage>();
        _fallbackPanelTexture = CreateTornCoreBrightPaperTexture(240, 160);
        bpImg.texture = _fallbackPanelTexture;
        bpImg.color = Color.white;
        bpImg.raycastTarget = false;

        return panel;
    }

    private static Texture2D CreateTornCoreBrightPaperTexture(int width, int height)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[width * height];
        Color paper = new Color32(0xF5, 0xEE, 0xDF, 0xFF);
        for (int y = 0; y < height; y++)
        {
            float ny = (float)y / (height - 1);
            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);
                float jitter = (Mathf.PerlinNoise(nx * 14f + 2.1f, ny * 14f + 5.3f) - 0.5f) * 0.045f;
                float edgeX = Mathf.Min(nx, 1f - nx) + jitter;
                float edgeY = Mathf.Min(ny, 1f - ny) + jitter;
                float d = Mathf.Min(edgeX, edgeY);
                float alpha = Mathf.Clamp01(d / 0.055f) * 0.84f;
                float grain = (Mathf.PerlinNoise(nx * 18f, ny * 18f) - 0.5f) * 0.025f;
                pixels[y * width + x] = new Color(
                    Mathf.Clamp01(paper.r + grain),
                    Mathf.Clamp01(paper.g + grain * 0.95f),
                    Mathf.Clamp01(paper.b + grain * 0.88f),
                    alpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, false);
        return tex;
    }

    private Text CreateConceptStatRow(Transform panelParent, string name, string iconGlyph, string initialText, float y0Pct, float y1Pct)
    {
        // 图标列：x 44.2..47.5（水墨单字小印）
        var iconGo = new GameObject(name + "_Icon");
        iconGo.transform.SetParent(panelParent, false);
        PlaceInPanelFromScreenPct(iconGo.AddComponent<RectTransform>(), 44.2f, y0Pct, 47.5f, y1Pct);
        var iconTxt = iconGo.AddComponent<Text>();
        iconTxt.text = iconGlyph;
        iconTxt.fontSize = CombatUiFontProvider.FontSizeLabel;
        iconTxt.alignment = TextAnchor.MiddleCenter;
        iconTxt.color = ShuiMoPalette.InkBlack;
        iconTxt.verticalOverflow = VerticalWrapMode.Overflow;
        iconTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
        iconTxt.raycastTarget = false;
        CombatUiFontProvider.ApplyRole(iconTxt, UiFontRole.Calligraphy, FontStyle.Bold);

        // 数值笔刷列：x 47.9..58.8（淡墨笔刷底 + 焦墨数值）
        var barGo = new GameObject(name);
        barGo.transform.SetParent(panelParent, false);
        PlaceInPanelFromScreenPct(barGo.AddComponent<RectTransform>(), 47.9f, y0Pct, 58.8f, y1Pct);
        var barImg = barGo.AddComponent<Image>();
        if (InkUiKitAssets.BarTrack != null)
        {
            barImg.sprite = InkUiKitAssets.BarTrack;
            barImg.color = new Color(0.50f, 0.47f, 0.43f, 0.42f);
        }
        else
        {
            barImg.color = new Color(ShuiMoPalette.InkPale.r, ShuiMoPalette.InkPale.g, ShuiMoPalette.InkPale.b, 0.45f);
        }
        barImg.raycastTarget = false;

        var text = CreateText(
            barGo.transform,
            "T",
            initialText,
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter,
            UiFontRole.BodyBold);
        text.color = ShuiMoPalette.InkBlack;
        Stretch(text.rectTransform);
        return text;
    }

    private void HandleNextStage()
    {
        if (_hasNext && SettlementState == BattleSettlementState.Saved) OnNextStage?.Invoke();
    }

    private void RefreshCombatStats(CombatResultData data)
    {
        if (data == null)
        {
            SetStatText(_killStatText, "击杀", "0");
            SetStatText(_expStatText, "经验", "0");
            SetStatText(_timeStatText, "用时", "00:00");
            SetStatText(_comboStatText, "连击", "0");
            return;
        }

        SetStatText(_killStatText, "击杀", data.killCount.ToString());
        SetStatText(_expStatText, "经验", data.expGained.ToString());
        SetStatText(_timeStatText, "用时", $"{data.survivalTime / 60:D2}:{data.survivalTime % 60:D2}");
        SetStatText(_comboStatText, "连击", data.maxCombo.ToString());
    }

    private static void SetStatText(Text target, string label, string value)
    {
        if (target != null)
        {
            target.text = $"{label} {value}";
        }
    }

    private void RefreshRunRewardTexts()
    {
        bool talentConfirmed = !_isOnlineSession || SettlementState == BattleSettlementState.Saved;
        if (_talentRewardText != null)
        {
            _talentRewardText.text = talentConfirmed ? $"获得天赋点：+{_earnedTalentPoints}" : "天赋点待结算";
        }

        if (_rewardSlotQtyTexts != null && _rewardSlotQtyTexts.Length >= 4)
        {
            if (_rewardSlotQtyTexts[2] != null)
            {
                _rewardSlotQtyTexts[2].text = talentConfirmed ? $"+{_earnedTalentPoints}" : "待结算";
            }

            if (_rewardSlotQtyTexts[3] != null)
            {
                _rewardSlotQtyTexts[3].text = _unlockedAchievementNames.Count > 0
                    ? $"{_unlockedAchievementNames.Count}项"
                    : "已记";
            }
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
                string joined = _unlockedAchievementNames.Count <= 2
                    ? string.Join("、", _unlockedAchievementNames)
                    : $"{string.Join("、", _unlockedAchievementNames.GetRange(0, 2))} 等{_unlockedAchievementNames.Count}项";
                _achievementRewardText.text = $"新达成成就：{joined}";
                _achievementRewardText.color = ShuiMoPalette.Vermillion;
            }
        }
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
        text.raycastTarget = false;
        CombatUiFontProvider.ApplyRole(text, role);
        return text;
    }

    private static Button CreateActionButton(
        Transform parent,
        string objectName,
        string label,
        InkButtonStyle style,
        Action callback,
        float x0Pct,
        float y0Pct,
        float x1Pct,
        float y1Pct,
        int fontSize)
    {
        var button = InkButton.Create(
            parent,
            objectName,
            label,
            style,
            new Vector2(140f, 44f),
            callback,
            fontSize);
        PlaceInPanelFromScreenPct(button.GetComponent<RectTransform>(), x0Pct, y0Pct, x1Pct, y1Pct);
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
            PlaceInPanelFromScreenPct(_retryButton.GetComponent<RectTransform>(), 60.2f, 75.9f, 81.0f, 85.9f);
            return;
        }

        _retryButton.gameObject.SetActive(false);
        if (_hasNext)
        {
            _nextStageButton.gameObject.SetActive(true);
            _restartButton.gameObject.SetActive(true);
            _menuButton.gameObject.SetActive(true);

            PlaceInPanelFromScreenPct(_nextStageButton.GetComponent<RectTransform>(), 60.2f, 75.9f, 81.0f, 85.9f);
            PlaceInPanelFromScreenPct(_restartButton.GetComponent<RectTransform>(), 45.8f, 81.8f, 58.3f, 88.1f);
            _restartInkButton?.ConfigureStyle(InkButtonStyle.Primary, "重试本关", CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.RicePaper);
            PlaceInPanelFromScreenPct(_menuButton.GetComponent<RectTransform>(), 83.1f, 81.8f, 95.6f, 88.1f);
        }
        else
        {
            _nextStageButton.gameObject.SetActive(false);
            _restartButton.gameObject.SetActive(true);
            _menuButton.gameObject.SetActive(true);

            PlaceInPanelFromScreenPct(_restartButton.GetComponent<RectTransform>(), 60.2f, 75.9f, 81.0f, 85.9f);
            _restartInkButton?.ConfigureStyle(InkButtonStyle.PrimaryVermilion, "重试本关", 24, ShuiMoPalette.RicePaper);
            PlaceInPanelFromScreenPct(_menuButton.GetComponent<RectTransform>(), 83.1f, 81.8f, 95.6f, 88.1f);
        }
    }

    private void SetSettlementState(BattleSettlementState state, BattleSettlementResult result)
    {
        if (state == BattleSettlementState.Saved && SettlementState != state && result?.RewardGold > 0)
            AudioManager.PlaySfxIfReady("ui_coin");
        SettlementState = state;
        RefreshRunRewardTexts();
        var saved = state == BattleSettlementState.Saved;
        var failed = state == BattleSettlementState.Failed;

        LayoutBottomButtons(failed);
        _nextStageButton.interactable = saved;
        _restartButton.interactable = saved;
        _menuButton.interactable = saved;
        _retryButton.interactable = failed;

        _statusText.text = saved ? "结算完成" : failed ? "结算失败" : "结算中";
        _rewardText.text = saved && result != null ? $"金币 {result.RewardGold}  经验 {result.RewardExp}" : string.Empty;

        if (_rewardSlotQtyTexts != null && _rewardSlotQtyTexts.Length >= 2)
        {
            if (_rewardSlotQtyTexts[0] != null)
            {
                _rewardSlotQtyTexts[0].text = saved && result != null ? $"+{result.RewardGold}" : "—";
            }

            if (_rewardSlotQtyTexts[1] != null)
            {
                _rewardSlotQtyTexts[1].text = saved && result != null ? $"+{result.RewardExp}" : "—";
            }
        }

        if (_serverSaveStatusText != null)
        {
            if (_isOnlineSession)
            {
                _serverSaveStatusText.text = saved
                    ? "服务器存档：已保存"
                    : failed
                        ? "服务器存档：保存失败，请点击重试"
                        : "服务器存档：同步中...";
                _serverSaveStatusText.color = failed ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkDeep;
            }
            else
            {
                _serverSaveStatusText.text = saved
                    ? "本地存档：已保存（离线游玩）"
                    : failed
                        ? "存档保存失败，请点击重试"
                        : "本地存档：保存中...";
                _serverSaveStatusText.color = failed ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkDeep;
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

    /// <summary>
    /// 将全屏百分比矩形（原点左上）精确换算为 ResultPanel 局部归一化锚点，使子元素随面板淡入且零误差落位。
    /// </summary>
    private static void PlaceInPanelFromScreenPct(RectTransform rt, float x0Pct, float y0Pct, float x1Pct, float y1Pct)
    {
        float pw = PanelX1 - PanelX0;
        float ph = PanelY1 - PanelY0;
        float minX = (x0Pct - PanelX0) / pw;
        float maxX = (x1Pct - PanelX0) / pw;
        // 原点左上转 Unity 原点左下
        float minY = (PanelY1 - y1Pct) / ph;
        float maxY = (PanelY1 - y0Pct) / ph;
        rt.anchorMin = new Vector2(minX, minY);
        rt.anchorMax = new Vector2(maxX, maxY);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static Texture2D CreateSoftPaperBackTexture(int width, int height, Color paperColor, float maxAlpha)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float cy = ((float)y / (height - 1) - 0.5f) * 2f;
            for (int x = 0; x < width; x++)
            {
                float cx = ((float)x / (width - 1) - 0.5f) * 2f;
                float edge = Mathf.Sqrt(cx * cx * 0.85f + cy * cy * 1.1f);
                float alpha = Mathf.Clamp01((0.96f - edge) / 0.25f) * maxAlpha;
                pixels[y * width + x] = new Color(paperColor.r, paperColor.g, paperColor.b, alpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, false);
        return tex;
    }

    private void OnDestroy()
    {
        OnNextStage = null;
        OnRestart = null;
        OnBackToMenu = null;
        OnRetry = null;

        if (_verticalDividerTexture != null) { Destroy(_verticalDividerTexture); _verticalDividerTexture = null; }
        if (_fallbackPanelTexture != null) { Destroy(_fallbackPanelTexture); _fallbackPanelTexture = null; }
        if (_titleInnerPaperTexture != null) { Destroy(_titleInnerPaperTexture); _titleInnerPaperTexture = null; }
        for (int i = 0; i < _ownedSprites.Count; i++)
        {
            if (_ownedSprites[i] != null)
            {
                if (_ownedSprites[i].texture != null) Destroy(_ownedSprites[i].texture);
                Destroy(_ownedSprites[i]);
            }
        }
        _ownedSprites.Clear();

        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
        }
    }
}
