using Game.Gameplay.Onboarding;
using Game.Online;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 主菜单水墨界面（1:1 还原概念稿 A-splash_1-menu，规格见 F:\ui-concepts\spec-1to1.md 第 1 节）：
/// - 全屏铺去 UI 概念底图 plate-menu-v2（内含小剑客、红日、中式牌坊与山峦，不再叠加角色立绘）；
/// - 按屏幕百分比坐标放置：标题云墨框（内写志莽行书“剑”与副标题）、竖向朱砂印“墨剑”、
///   朱砂主按钮“开始战斗”、4 个浓墨笔刷+左墨圈次按钮（选关、天赋、成就、排行榜）；
/// - 流派、设置与退出收拢至右下角小角标，不增加次按钮行；竖屏保留自适应排布。
/// </summary>
public sealed class MainMenuUI : MonoBehaviour
{
    private const string MenuCanvasName = "MenuCanvas";
    public const string DefaultKeyArtResourcePath = "UIKit/plates/plate-menu-v2";

    [Tooltip("可选：直接覆盖主菜单全屏底图；留空则自动加载 plate-menu-v2")]
    public Sprite keyArtOverride;

    private OnlineSessionHost _onlineSession;
    private RectTransform _canvasRect;
    private Image _keyArtImage;
    private RectTransform _keyArtRect;
    private RectTransform _titleFrameRect;
    private RectTransform _titleRect;
    private RectTransform _subtitleRect;
    private RectTransform _sealRect;
    private RectTransform _sessionStripRect;
    private Text _nicknameText;
    private Text _statusText;
    private Button _startButton;
    private Button _stageSelectButton;
    private Button _talentButton;
    private Button _achievementButton;
    private Button _rankButton;
    private Button _stylesButton;
    private Button _settingsButton;
    private Button _retryButton;
    private Button _quitButton;

    private Texture2D _paperTexture;
    private Texture2D _titleInnerPaperTexture;
    private Texture2D _titleInkCloudTexture;
    private Vector2 _lastCanvasSize;
    private Game.Core.GameApplicationState? _lastApplicationState;

    private void Awake()
    {
        var menuUis = GetComponents<MainMenuUI>();
        if (menuUis.Length > 0 && menuUis[0] != this)
        {
            Destroy(this);
        }
    }

    private void Start()
    {
        BuildUi();
        BindOnlineSession();
        var host = OnboardingHost.Instance;
        host.PushMenuScreen(OnboardingCatalog.MainMenuScreen, this);
        host.RefreshMetaProgressFromState();
    }

    private void Update()
    {
        if (_startButton != null && _startButton.interactable
            && (OnboardingHost.ExistingInstance == null
                || OnboardingHost.ExistingInstance.CurrentMenuScreen == OnboardingCatalog.MainMenuScreen)
            && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
        {
            StartGame();
        }
    }

    private void LateUpdate()
    {
        if (_onlineSession == null)
        {
            if (OnlineSessionHost.Instance != null)
            {
                BindOnlineSession();
            }
            else
            {
                var currentState = Game.GameApplication.Instance?.State;
                if (currentState != _lastApplicationState)
                {
                    RefreshSessionDisplay(OnlineSessionState.Idle);
                }
            }
        }

        if (_canvasRect != null)
        {
            var size = _canvasRect.rect.size;
            if (size.x > 1f && size.y > 1f && (Mathf.Abs(size.x - _lastCanvasSize.x) > 1f || Mathf.Abs(size.y - _lastCanvasSize.y) > 1f))
            {
                ApplyResponsiveLayout();
            }
        }
    }

    private void OnDestroy()
    {
        OnboardingHost.ExistingInstance?.PopMenuScreen(this);

        if (_onlineSession != null)
        {
            _onlineSession.StateChanged -= HandleSessionStateChanged;
            _onlineSession = null;
        }

        if (_startButton != null) _startButton.onClick.RemoveListener(StartGame);
        if (_stageSelectButton != null) _stageSelectButton.onClick.RemoveListener(OpenStageSelect);
        if (_talentButton != null) _talentButton.onClick.RemoveListener(OpenTalent);
        if (_achievementButton != null) _achievementButton.onClick.RemoveListener(OpenAchievement);
        if (_rankButton != null) _rankButton.onClick.RemoveListener(OpenRank);
        if (_stylesButton != null) _stylesButton.onClick.RemoveListener(OpenStyles);
        if (_settingsButton != null) _settingsButton.onClick.RemoveListener(OpenSettings);
        if (_retryButton != null) _retryButton.onClick.RemoveListener(RetrySession);
        if (_quitButton != null) _quitButton.onClick.RemoveListener(QuitGame);

        if (_paperTexture != null) { Destroy(_paperTexture); _paperTexture = null; }
        if (_titleInnerPaperTexture != null) { Destroy(_titleInnerPaperTexture); _titleInnerPaperTexture = null; }
        if (_titleInkCloudTexture != null) { Destroy(_titleInkCloudTexture); _titleInkCloudTexture = null; }
    }

    /// <summary>供测试或外部调用强制刷新当前画布方向对应的响应式排布</summary>
    public void RefreshLayoutNow()
    {
        ApplyResponsiveLayout();
    }

    /// <summary>运行时替换主菜单主视觉底图</summary>
    public void SetKeyArt(Sprite sprite)
    {
        keyArtOverride = sprite;
        if (_keyArtImage != null)
        {
            _keyArtImage.sprite = sprite != null ? sprite : LoadDefaultKeyArt();
            _keyArtImage.enabled = _keyArtImage.sprite != null;
        }
    }

    private static Sprite LoadDefaultKeyArt()
    {
        return InkUiKitAssets.PlateMenu
            ?? Resources.Load<Sprite>(DefaultKeyArtResourcePath)
            ?? Resources.Load<Sprite>("Sprites/UI/MainMenu_KeyArt")
            ?? InkUiKitAssets.HeroStanding;
    }

    private void BuildUi()
    {
        if (transform.Find(MenuCanvasName) != null)
        {
            return;
        }

        EnsureEventSystem();

        var canvasObject = new GameObject(MenuCanvasName);
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        InkUiLayout.EnsureCanvasScaler(canvasObject);
        canvasObject.AddComponent<GraphicRaycaster>();
        _canvasRect = canvasObject.GetComponent<RectTransform>();

        // 1. 宣纸底色（仅作非 16:9 极端比例或底图缺失兜底）
        var background = CreateRawImage(canvasObject.transform, "PaperBackground");
        _paperTexture = InkUiArtFactory.CreateRicePaperTexture(256, 256);
        background.texture = _paperTexture;
        background.uvRect = new Rect(0f, 0f, 4f, 3f);
        background.raycastTarget = false;
        Stretch(background.rectTransform);

        // 2. 全屏铺 plate-menu-v2 概念底图（内含小剑客、红日、中式牌坊、山峦，不叠加额外立绘）
        var keyArtObj = new GameObject("MainMenuKeyArt");
        keyArtObj.transform.SetParent(canvasObject.transform, false);
        _keyArtRect = keyArtObj.AddComponent<RectTransform>();
        Stretch(_keyArtRect);
        _keyArtImage = keyArtObj.AddComponent<Image>();
        _keyArtImage.sprite = keyArtOverride != null ? keyArtOverride : LoadDefaultKeyArt();
        _keyArtImage.preserveAspect = false;
        _keyArtImage.color = Color.white;
        _keyArtImage.raycastTarget = false;
        _keyArtImage.enabled = _keyArtImage.sprite != null;

        // 3. 标题云墨框（41.7, 0, 95.8, 40.0）+ 泼墨云底 + 宣纸云心 + 志莽行书“剑” + 副标题
        var titleFrameObj = new GameObject("TitleCartouche");
        titleFrameObj.transform.SetParent(canvasObject.transform, false);
        _titleFrameRect = titleFrameObj.AddComponent<RectTransform>();

        // 泼墨浓墨云晕衬底（1:1 还原 A-splash_1-menu 上方泼墨强对比，保持 37.7% 墨色基准）
        var inkCloudObj = new GameObject("TitleInkSplashBackdrop");
        inkCloudObj.transform.SetParent(titleFrameObj.transform, false);
        Stretch(inkCloudObj.AddComponent<RectTransform>());
        var inkCloudImg = inkCloudObj.AddComponent<RawImage>();
        _titleInkCloudTexture = CreateInkCloudSplashTexture(220, 110, ShuiMoPalette.InkBlack, 0.94f);
        inkCloudImg.texture = _titleInkCloudTexture;
        inkCloudImg.color = Color.white;
        inkCloudImg.raycastTarget = false;

        var innerPaperObj = new GameObject("TitleInnerPaper");
        innerPaperObj.transform.SetParent(titleFrameObj.transform, false);
        var innerPaperRt = innerPaperObj.AddComponent<RectTransform>();
        innerPaperRt.anchorMin = new Vector2(0.08f, 0.18f);
        innerPaperRt.anchorMax = new Vector2(0.92f, 0.84f);
        innerPaperRt.offsetMin = Vector2.zero;
        innerPaperRt.offsetMax = Vector2.zero;
        var innerPaperImg = innerPaperObj.AddComponent<RawImage>();
        _titleInnerPaperTexture = CreateSoftCloudPaperTexture(180, 90, new Color32(0xF6, 0xF0, 0xE2, 0xFF), 1.0f);
        innerPaperImg.texture = _titleInnerPaperTexture;
        innerPaperImg.color = Color.white;
        innerPaperImg.raycastTarget = false;

        var frameBorderObj = new GameObject("TitleFrameBorder");
        frameBorderObj.transform.SetParent(titleFrameObj.transform, false);
        Stretch(frameBorderObj.AddComponent<RectTransform>());
        var titleFrameImg = frameBorderObj.AddComponent<Image>();
        titleFrameImg.sprite = InkUiKitAssets.FrameTitle;
        titleFrameImg.color = Color.white;
        titleFrameImg.preserveAspect = false;
        titleFrameImg.raycastTarget = false;
        titleFrameImg.enabled = titleFrameImg.sprite != null;

        var title = CreateText(
            titleFrameObj.transform,
            "Title",
            "剑",
            102,
            TextAnchor.MiddleCenter,
            UiFontRole.HeroTitle);
        title.color = ShuiMoPalette.InkBlack;
        title.raycastTarget = false;
        _titleRect = title.rectTransform;
        _titleRect.anchorMin = new Vector2(0.15f, 0.36f);
        _titleRect.anchorMax = new Vector2(0.85f, 0.82f);
        _titleRect.offsetMin = Vector2.zero;
        _titleRect.offsetMax = Vector2.zero;

        var subtitle = CreateText(
            titleFrameObj.transform,
            "Subtitle",
            "水墨武侠 · 行于无尽",
            18,
            TextAnchor.MiddleCenter,
            UiFontRole.Body);
        subtitle.color = ShuiMoPalette.InkDeep;
        subtitle.raycastTarget = false;
        _subtitleRect = subtitle.rectTransform;
        _subtitleRect.anchorMin = new Vector2(0.16f, 0.22f);
        _subtitleRect.anchorMax = new Vector2(0.84f, 0.36f);
        _subtitleRect.offsetMin = Vector2.zero;
        _subtitleRect.offsetMax = Vector2.zero;

        // 4. 竖向朱砂印（93.8, 5.9, 97.5, 19.3）
        var sealBadge = SealBadge.Create(
            canvasObject.transform,
            "TitleSeal",
            "墨\n剑",
            SealShape.Vertical,
            new Vector2(36f, 72f),
            18,
            solidFill: false,
            sealColor: ShuiMoPalette.Vermillion,
            fontRole: UiFontRole.Calligraphy);
        _sealRect = sealBadge.GetComponent<RectTransform>();

        // 5. 朱砂主按钮“开始战斗”（57.5, 42.2, 89.2, 55.6）
        _startButton = InkButton.Create(
            canvasObject.transform,
            "BtnStart",
            "开始战斗",
            InkButtonStyle.PrimaryVermilion,
            new Vector2(304f, 72f),
            null,
            28,
            ShuiMoPalette.RicePaper);
        _startButton.onClick.AddListener(StartGame);

        // 6. 4 个浓墨笔刷 + 左小墨圈次按钮（规格 64.8..81.3）
        _stageSelectButton = InkButton.Create(
            canvasObject.transform,
            "BtnStageSelect",
            "选  关",
            InkButtonStyle.MenuSubInk,
            new Vector2(158f, 28f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.RicePaper);
        _stageSelectButton.onClick.AddListener(OpenStageSelect);

        _talentButton = InkButton.Create(
            canvasObject.transform,
            "BtnTalent",
            "天  赋",
            InkButtonStyle.MenuSubInk,
            new Vector2(158f, 28f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.RicePaper);
        _talentButton.onClick.AddListener(OpenTalent);

        _achievementButton = InkButton.Create(
            canvasObject.transform,
            "BtnAchievement",
            "成  就",
            InkButtonStyle.MenuSubInk,
            new Vector2(158f, 28f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.RicePaper);
        _achievementButton.onClick.AddListener(OpenAchievement);

        _rankButton = InkButton.Create(
            canvasObject.transform,
            "BtnRank",
            "排行榜",
            InkButtonStyle.MenuSubInk,
            new Vector2(158f, 28f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.RicePaper);
        _rankButton.onClick.AddListener(OpenRank);

        // 7. 右下角小角标：流派、设置、退出（不增加次按钮行，不侵入主视觉构图）
        _stylesButton = InkButton.Create(
            canvasObject.transform,
            "BtnStyles",
            "流派",
            InkButtonStyle.Secondary,
            new Vector2(72f, 30f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        _stylesButton.onClick.AddListener(OpenStyles);

        _settingsButton = InkButton.Create(
            canvasObject.transform,
            "BtnSettings",
            "设置",
            InkButtonStyle.Secondary,
            new Vector2(72f, 30f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        _settingsButton.onClick.AddListener(OpenSettings);

        _quitButton = InkButton.Create(
            canvasObject.transform,
            "BtnQuit",
            "退出",
            InkButtonStyle.Secondary,
            new Vector2(72f, 30f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkDeep);
        _quitButton.onClick.AddListener(QuitGame);

        // 8. 失败重连按钮（离线/正常就绪时隐藏）
        _retryButton = InkButton.Create(
            canvasObject.transform,
            "BtnRetry",
            "重试连接",
            InkButtonStyle.Seal,
            new Vector2(136f, 36f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.RicePaper);
        _retryButton.onClick.AddListener(RetrySession);
        _retryButton.gameObject.SetActive(false);

        // 9. 左下角极简侠客名与状态（无亮色底条，顺应左下深墨岩石）
        var sessionStrip = new GameObject("SessionStrip");
        sessionStrip.transform.SetParent(canvasObject.transform, false);
        _sessionStripRect = sessionStrip.AddComponent<RectTransform>();

        _nicknameText = CreateText(
            sessionStrip.transform,
            "Nickname",
            "游侠",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleLeft,
            UiFontRole.Calligraphy);
        _nicknameText.color = ShuiMoPalette.RicePaper;
        _nicknameText.raycastTarget = false;
        var nickShadow = _nicknameText.gameObject.AddComponent<Shadow>();
        nickShadow.effectColor = new Color(0.08f, 0.07f, 0.06f, 0.85f);
        nickShadow.effectDistance = new Vector2(1f, -1f);

        _statusText = CreateText(
            sessionStrip.transform,
            "Status",
            "离线游玩",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleLeft,
            UiFontRole.Body);
        _statusText.color = ShuiMoPalette.AgedPaper;
        _statusText.raycastTarget = false;
        var statusShadow = _statusText.gameObject.AddComponent<Shadow>();
        statusShadow.effectColor = new Color(0.08f, 0.07f, 0.06f, 0.85f);
        statusShadow.effectDistance = new Vector2(1f, -1f);

        ApplyResponsiveLayout();
    }

    private void ApplyResponsiveLayout()
    {
        if (_canvasRect == null)
        {
            return;
        }

        _lastCanvasSize = _canvasRect.rect.size;
        bool portrait = InkUiLayout.IsPortrait(_canvasRect);

        if (portrait)
        {
            // 竖屏自适应（540x960）
            Stretch(_keyArtRect);
            InkUiLayout.ApplyScreenPercentRect(_titleFrameRect, 8f, 4f, 84f, 22f);
            InkUiLayout.ApplyScreenPercentRect(_sealRect, 86f, 6f, 95f, 18f);

            InkUiLayout.ApplyScreenPercentRect(_startButton.GetComponent<RectTransform>(), 16f, 52f, 84f, 61f);
            InkUiLayout.ApplyScreenPercentRect(_stageSelectButton.GetComponent<RectTransform>(), 24f, 63f, 76f, 69f);
            InkUiLayout.ApplyScreenPercentRect(_talentButton.GetComponent<RectTransform>(), 24f, 70.5f, 76f, 76.5f);
            InkUiLayout.ApplyScreenPercentRect(_achievementButton.GetComponent<RectTransform>(), 24f, 78f, 76f, 84f);
            InkUiLayout.ApplyScreenPercentRect(_rankButton.GetComponent<RectTransform>(), 24f, 85.5f, 76f, 91.5f);

            InkUiLayout.ApplyScreenPercentRect(_stylesButton.GetComponent<RectTransform>(), 14f, 93f, 36f, 98f);
            InkUiLayout.ApplyScreenPercentRect(_settingsButton.GetComponent<RectTransform>(), 39f, 93f, 61f, 98f);
            InkUiLayout.ApplyScreenPercentRect(_quitButton.GetComponent<RectTransform>(), 64f, 93f, 86f, 98f);
            InkUiLayout.ApplyScreenPercentRect(_retryButton.GetComponent<RectTransform>(), 30f, 45f, 70f, 50f);

            InkUiLayout.ApplyScreenPercentRect(_sessionStripRect, 4f, 23f, 56f, 28f);
            PlaceSubRect(_nicknameText.rectTransform, 0f, 0f, 0.42f, 1f);
            PlaceSubRect(_statusText.rectTransform, 0.44f, 0f, 1f, 1f);
        }
        else
        {
            // 横屏 16:9：严格 1:1 对齐 F:\ui-concepts\spec-1to1.md 第 1 节坐标
            Stretch(_keyArtRect);

            InkUiLayout.ApplyScreenPercentRect(_titleFrameRect, 41.7f, 0.0f, 95.8f, 40.0f);
            InkUiLayout.ApplyScreenPercentRect(_sealRect, 93.8f, 5.9f, 97.5f, 19.3f);

            InkUiLayout.ApplyScreenPercentRect(_startButton.GetComponent<RectTransform>(), 57.5f, 42.2f, 89.2f, 55.6f);
            InkUiLayout.ApplyScreenPercentRect(_stageSelectButton.GetComponent<RectTransform>(), 64.8f, 58.5f, 81.3f, 63.7f);
            InkUiLayout.ApplyScreenPercentRect(_talentButton.GetComponent<RectTransform>(), 64.8f, 65.9f, 81.3f, 71.1f);
            InkUiLayout.ApplyScreenPercentRect(_achievementButton.GetComponent<RectTransform>(), 64.8f, 73.6f, 81.3f, 78.8f);
            InkUiLayout.ApplyScreenPercentRect(_rankButton.GetComponent<RectTransform>(), 64.8f, 81.0f, 81.3f, 86.2f);

            // 右下留白处小角标（流派 / 设置 / 退出），不增加次按钮行且在浅宣纸底上高对比可读
            InkUiLayout.ApplyScreenPercentRect(_stylesButton.GetComponent<RectTransform>(), 58.5f, 90.5f, 64.5f, 96.5f);
            InkUiLayout.ApplyScreenPercentRect(_settingsButton.GetComponent<RectTransform>(), 65.5f, 90.5f, 71.5f, 96.5f);
            InkUiLayout.ApplyScreenPercentRect(_quitButton.GetComponent<RectTransform>(), 72.5f, 90.5f, 78.5f, 96.5f);

            InkUiLayout.ApplyScreenPercentRect(_retryButton.GetComponent<RectTransform>(), 64.8f, 88.0f, 81.3f, 94.0f);

            InkUiLayout.ApplyScreenPercentRect(_sessionStripRect, 1.8f, 93.0f, 24.0f, 98.2f);
            PlaceSubRect(_nicknameText.rectTransform, 0f, 0f, 0.38f, 1f);
            PlaceSubRect(_statusText.rectTransform, 0.40f, 0f, 1f, 1f);
        }
    }

    private void BindOnlineSession()
    {
        _onlineSession = OnlineSessionHost.Instance;
        if (_onlineSession == null)
        {
            RefreshSessionDisplay(OnlineSessionState.Idle);
            return;
        }

        _onlineSession.StateChanged += HandleSessionStateChanged;
        RefreshSessionDisplay(_onlineSession.State);
    }

    private void HandleSessionStateChanged(OnlineSessionState state)
    {
        RefreshSessionDisplay(state);
    }

    private void RefreshSessionDisplay(OnlineSessionState state)
    {
        if (_nicknameText != null)
        {
            var nickname = _onlineSession?.Nickname;
            _nicknameText.text = string.IsNullOrWhiteSpace(nickname) ? "游侠" : nickname;
            CombatUiFontProvider.ApplyRole(_nicknameText, UiFontRole.Calligraphy, FontStyle.Bold);
        }

        if (_statusText != null)
        {
            _statusText.text = _onlineSession == null ? GetApplicationStatusLabel() : GetStatusLabel(state);
        }

        _lastApplicationState = Game.GameApplication.Instance?.State;

        if (_retryButton != null)
        {
            _retryButton.gameObject.SetActive(_onlineSession != null && state == OnlineSessionState.Failed);
        }

        if (_startButton != null)
        {
            _startButton.interactable = _onlineSession == null
                ? CanStartWithoutOnlineSession()
                : state == OnlineSessionState.Ready;
        }
    }

    private void StartGame()
    {
        OnboardingHost.ExistingInstance?.Director.NotifyStartBattleSelected();
        OpenStageSelect();
    }

    private void OpenStageSelect()
    {
        AudioManager.Instance?.PlaySFX("ui_click");
        StageSelectUI.Show(LevelAccess.HighestCleared() >= 5 ? 2 : 1);
    }

    private void OpenTalent()
    {
        AudioManager.Instance?.PlaySFX("ui_click");
        TalentTreeUI.Show();
    }

    private void OpenAchievement()
    {
        AudioManager.Instance?.PlaySFX("ui_click");
        AchievementUI.Show();
    }

    private void OpenStyles()
    {
        AudioManager.Instance?.PlaySFX("ui_click");
        StyleScrollUI.Show();
    }

    private void OpenSettings()
    {
        AudioManager.Instance?.PlaySFX("ui_click");
        SettingsUI.Show();
    }

    private void OpenRank()
    {
        AudioManager.Instance?.PlaySFX("ui_click");
        RankPanelUI.Show();
    }

    private void RetrySession()
    {
        _onlineSession?.Retry();
    }

    private static void QuitGame()
    {
#if UNITY_EDITOR
        Debug.Log("[MainMenuUI] Quit requested in Editor.");
#else
        Application.Quit();
#endif
    }

    private static Text CreateText(
        Transform parent,
        string name,
        string content,
        int fontSize,
        TextAnchor alignment,
        UiFontRole role)
    {
        var textObject = new GameObject(name);
        textObject.transform.SetParent(parent, false);
        var text = textObject.AddComponent<Text>();
        text.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        text.alignment = alignment;
        text.color = ShuiMoPalette.InkBlack;
        text.text = content;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        CombatUiFontProvider.ApplyRole(text, role);
        return text;
    }

    private static RawImage CreateRawImage(Transform parent, string name)
    {
        var imageObject = new GameObject(name);
        imageObject.transform.SetParent(parent, false);
        return imageObject.AddComponent<RawImage>();
    }

    private static void PlaceSubRect(RectTransform rt, float minX, float minY, float maxX, float maxY)
    {
        if (rt == null) return;
        rt.anchorMin = new Vector2(minX, minY);
        rt.anchorMax = new Vector2(maxX, maxY);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void Stretch(RectTransform rectTransform)
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
    }

    private string GetStatusLabel(OnlineSessionState state)
    {
        switch (state)
        {
            case OnlineSessionState.Connecting:
                return "连接中";
            case OnlineSessionState.Authenticating:
                return "验证身份";
            case OnlineSessionState.LoadingArchive:
                return "读取存档";
            case OnlineSessionState.Ready:
                return "已就绪";
            case OnlineSessionState.Reconnecting:
                return "重连中";
            case OnlineSessionState.Failed:
                return string.IsNullOrWhiteSpace(_onlineSession?.FailureReason)
                    ? "连接失败"
                    : $"连接失败：{_onlineSession.FailureReason}";
            case OnlineSessionState.Stopped:
                return "已停止";
            default:
                return "等待连接";
        }
    }

    private static bool CanStartWithoutOnlineSession()
    {
        var application = Game.GameApplication.Instance;
        return application == null || application.State == Game.Core.GameApplicationState.Ready;
    }

    private static string GetApplicationStatusLabel()
    {
        var application = Game.GameApplication.Instance;
        if (application == null || application.State == Game.Core.GameApplicationState.Ready)
        {
            return "离线游玩";
        }

        if (application.State == Game.Core.GameApplicationState.Failed)
        {
            return string.IsNullOrWhiteSpace(application.FailureReason)
                ? "启动失败"
                : $"启动失败：{application.FailureReason}";
        }

        return "启动中";
    }

    private static void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null)
        {
            return;
        }

        var eventSystemObject = new GameObject("EventSystem");
        eventSystemObject.AddComponent<EventSystem>();
        eventSystemObject.AddComponent<StandaloneInputModule>();
    }

    private static Texture2D CreateSoftCloudPaperTexture(int width, int height, Color paperColor, float maxAlpha)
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
                float edge = Mathf.Sqrt(cx * cx * 0.82f + cy * cy * 1.05f);
                float wobble = (Mathf.PerlinNoise(cx * 2.5f + 3.1f, cy * 2.5f + 5.7f) - 0.5f) * 0.14f;
                float d = 1.02f + wobble - edge;
                float alpha = Mathf.Clamp01(d / 0.14f) * maxAlpha;
                pixels[y * width + x] = new Color(paperColor.r, paperColor.g, paperColor.b, alpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, false);
        return tex;
    }

    private static Texture2D CreateInkCloudSplashTexture(int width, int height, Color inkColor, float maxAlpha)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float ny = (float)y / (height - 1);
            float cy = (ny - 0.52f) * 2f;
            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);
                float cx = (nx - 0.50f) * 2f;
                // 上沿浓墨泼墨向右上飞扫，贴合 A-splash_1-menu 标题云墨造型
                float radial = Mathf.Sqrt(cx * cx * 0.94f + cy * cy * 1.18f);
                float n1 = Mathf.PerlinNoise(nx * 4.2f + 1.8f, ny * 4.6f + 3.2f);
                float n2 = Mathf.PerlinNoise(nx * 11.0f + 7.4f, ny * 11.0f + 2.1f);
                float topSweep = ny > 0.62f ? (ny - 0.62f) * 0.72f * (1f - Mathf.Abs(cx) * 0.72f) : 0f;
                float edge = 0.90f + (n1 - 0.5f) * 0.26f + (n2 - 0.5f) * 0.10f + topSweep;
                float d = edge - radial;
                float alpha = Mathf.Clamp01(d / 0.18f) * (0.82f + n2 * 0.18f) * maxAlpha;
                pixels[y * width + x] = new Color(inkColor.r, inkColor.g, inkColor.b, Mathf.Clamp01(alpha));
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, false);
        return tex;
    }
}
