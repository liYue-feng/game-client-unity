using Game.Online;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 主菜单水墨界面（方案甲 · 泼墨强对比，960x540 参考分辨率，支持微信横屏与 540x960 竖屏自适应）：
/// - 宣纸底 + 远山/淡朱砂日/中景竹瀑/前景礁石四层山水构图；
/// - 左侧水墨大侠立绘（支持通过 SetKeyArt 或替换 Resources/Sprites/UI/MainMenu_KeyArt.png 直接换图）；
/// - 右上墨笔题字框（frame-title）+ 志莽行书大题字“剑” + 朱砂方印“墨剑”；
/// - 右侧朱砂重笔主按钮“开始战斗” + 淡墨飞白次按钮列（选关/天赋/成就/排行榜/设置/退出）。
/// </summary>
public sealed class MainMenuUI : MonoBehaviour
{
    private const string MenuCanvasName = "MenuCanvas";
    public const string DefaultKeyArtResourcePath = "Sprites/UI/MainMenu_KeyArt";

    [Tooltip("可选：直接覆盖主视觉插画；留空则自动加载 Resources/Sprites/UI/MainMenu_KeyArt")]
    public Sprite keyArtOverride;

    private OnlineSessionHost _onlineSession;
    private RectTransform _canvasRect;
    private Image _bgFarImage;
    private Image _bgMidImage;
    private Image _bgNearImage;
    private Image _inkSunImage;
    private RectTransform _inkSunRect;
    private Image _keyArtImage;
    private RectTransform _keyArtRect;
    private RectTransform _titleFrameRect;
    private RectTransform _titleRect;
    private RectTransform _sealRect;
    private RectTransform _subtitleRect;
    private RectTransform _sessionStripRect;
    private Text _nicknameText;
    private Text _statusText;
    private Button _startButton;
    private Button _stageSelectButton;
    private Button _talentButton;
    private Button _achievementButton;
    private Button _rankButton;
    private Button _settingsButton;
    private Button _retryButton;
    private Button _quitButton;
    private InkButton _stageSelectInkButton;
    private InkButton _talentInkButton;
    private InkButton _achievementInkButton;
    private InkButton _rankInkButton;
    private InkButton _settingsInkButton;
    private InkButton _quitInkButton;

    private Texture2D _paperTexture;
    private Texture2D _paperVeilTexture;
    private Texture2D _sessionStripTexture;
    private Sprite _sunSprite;
    private Vector2 _lastCanvasSize;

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
    }

    private void LateUpdate()
    {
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
        if (_onlineSession != null)
        {
            _onlineSession.StateChanged -= HandleSessionStateChanged;
            _onlineSession = null;
        }

        if (_startButton != null) _startButton.onClick.RemoveListener(StartGame);
        if (_stageSelectButton != null) _stageSelectButton.onClick.RemoveListener(OpenStageSelect);
        if (_talentButton != null) _talentButton.onClick.RemoveListener(OpenTalent);
        if (_achievementButton != null) _achievementButton.onClick.RemoveListener(OpenAchievement);
        if (_settingsButton != null) _settingsButton.onClick.RemoveListener(OpenSettings);
        if (_rankButton != null) _rankButton.onClick.RemoveListener(OpenRank);
        if (_retryButton != null) _retryButton.onClick.RemoveListener(RetrySession);
        if (_quitButton != null) _quitButton.onClick.RemoveListener(QuitGame);

        if (_paperTexture != null) { Destroy(_paperTexture); _paperTexture = null; }
        if (_paperVeilTexture != null) { Destroy(_paperVeilTexture); _paperVeilTexture = null; }
        if (_sessionStripTexture != null) { Destroy(_sessionStripTexture); _sessionStripTexture = null; }
        if (_sunSprite != null)
        {
            if (_sunSprite.texture != null) Destroy(_sunSprite.texture);
            Destroy(_sunSprite);
            _sunSprite = null;
        }
    }

    /// <summary>供测试或外部调用强制刷新当前画布方向对应的响应式排布</summary>
    public void RefreshLayoutNow()
    {
        ApplyResponsiveLayout();
    }

    /// <summary>运行时替换主菜单左侧主视觉水墨立绘</summary>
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
        return Resources.Load<Sprite>(DefaultKeyArtResourcePath) ?? InkUiKitAssets.HeroStanding;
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

        // 1. 宣纸底色
        var background = CreateRawImage(canvasObject.transform, "PaperBackground");
        _paperTexture = InkUiArtFactory.CreateRicePaperTexture(256, 256);
        background.texture = _paperTexture;
        background.uvRect = new Rect(0f, 0f, 4f, 3f);
        background.raycastTarget = false;
        Stretch(background.rectTransform);

        // 2. 分层山水背景（远山 -> 朱砂淡日 -> 竹林瀑布中景 -> 近景石竹）
        BuildScenicBackgroundLayers(canvasObject.transform);

        // 3. 左侧水墨大侠立绘
        var keyArtObj = new GameObject("MainMenuKeyArt");
        keyArtObj.transform.SetParent(canvasObject.transform, false);
        _keyArtRect = keyArtObj.AddComponent<RectTransform>();
        _keyArtImage = keyArtObj.AddComponent<Image>();
        _keyArtImage.sprite = keyArtOverride != null ? keyArtOverride : LoadDefaultKeyArt();
        _keyArtImage.preserveAspect = true;
        _keyArtImage.color = Color.white;
        _keyArtImage.raycastTarget = false;
        _keyArtImage.enabled = _keyArtImage.sprite != null;

        // 4. 墨笔题字框（frame-title）+ 志莽行书“剑” + 朱砂方印“墨剑”
        var titleFrameObj = new GameObject("TitleCartouche");
        titleFrameObj.transform.SetParent(canvasObject.transform, false);
        _titleFrameRect = titleFrameObj.AddComponent<RectTransform>();
        var titleFrameImg = titleFrameObj.AddComponent<Image>();
        titleFrameImg.sprite = InkUiKitAssets.FrameTitle;
        titleFrameImg.color = new Color(1f, 1f, 1f, 0.72f);
        titleFrameImg.preserveAspect = false;
        titleFrameImg.raycastTarget = false;
        titleFrameImg.enabled = titleFrameImg.sprite != null;

        var title = CreateText(
            canvasObject.transform,
            "Title",
            "剑",
            72,
            TextAnchor.MiddleCenter,
            UiFontRole.HeroTitle);
        title.color = ShuiMoPalette.InkBlack;
        title.raycastTarget = false;
        _titleRect = title.rectTransform;

        var sealBadge = SealBadge.Create(
            canvasObject.transform,
            "TitleSeal",
            "墨\n剑",
            SealShape.Square,
            new Vector2(44f, 44f),
            CombatUiFontProvider.FontSizeBody,
            solidFill: true,
            sealColor: ShuiMoPalette.Vermillion,
            fontRole: UiFontRole.Calligraphy);
        _sealRect = sealBadge.GetComponent<RectTransform>();

        var subtitle = CreateText(
            canvasObject.transform,
            "Subtitle",
            "水墨武侠 · 行于无尽",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter,
            UiFontRole.Body);
        subtitle.color = ShuiMoPalette.InkDeep;
        subtitle.raycastTarget = false;
        _subtitleRect = subtitle.rectTransform;

        // 5. 侠客名与联网状态（柔边渐变宣纸底衬，无硬方框感）
        var sessionStrip = new GameObject("SessionStrip");
        sessionStrip.transform.SetParent(canvasObject.transform, false);
        _sessionStripRect = sessionStrip.AddComponent<RectTransform>();
        var stripImg = sessionStrip.AddComponent<RawImage>();
        _sessionStripTexture = CreateHorizontalFeatheredStripTexture(128, 16, ShuiMoPalette.RicePaper, 0.78f);
        stripImg.texture = _sessionStripTexture;
        stripImg.color = Color.white;
        stripImg.raycastTarget = false;

        _nicknameText = CreateText(
            sessionStrip.transform,
            "Nickname",
            "游侠",
            CombatUiFontProvider.FontSizeLabel,
            TextAnchor.MiddleCenter,
            UiFontRole.Calligraphy);
        _nicknameText.color = ShuiMoPalette.InkBlack;
        _nicknameText.raycastTarget = false;

        _statusText = CreateText(
            sessionStrip.transform,
            "Status",
            "离线游玩",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter,
            UiFontRole.Body);
        _statusText.color = ShuiMoPalette.InkDeep;
        _statusText.raycastTarget = false;

        // 6. 右侧主次按钮区（朱砂毛笔主按钮“开始战斗” + 淡墨飞白次按钮）
        _startButton = InkButton.Create(
            canvasObject.transform,
            "BtnStart",
            "开始战斗",
            InkButtonStyle.PrimaryVermilion,
            new Vector2(248f, 56f),
            null,
            CombatUiFontProvider.FontSizeSubTitle,
            ShuiMoPalette.RicePaper);
        _startButton.onClick.AddListener(StartGame);

        _stageSelectButton = InkButton.Create(
            canvasObject.transform,
            "BtnStageSelect",
            "选  关",
            InkButtonStyle.Secondary,
            new Vector2(116f, 40f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        _stageSelectInkButton = _stageSelectButton.GetComponent<InkButton>();
        _stageSelectInkButton.ConfigureStyle(
            InkButtonStyle.Secondary, "选  关", CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack, TextAnchor.MiddleCenter, ShuiMoPalette.InkDeep);
        _stageSelectButton.onClick.AddListener(OpenStageSelect);

        _talentButton = InkButton.Create(
            canvasObject.transform,
            "BtnTalent",
            "天  赋",
            InkButtonStyle.Secondary,
            new Vector2(116f, 40f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        _talentInkButton = _talentButton.GetComponent<InkButton>();
        _talentInkButton.ConfigureStyle(
            InkButtonStyle.Secondary, "天  赋", CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack, TextAnchor.MiddleCenter, ShuiMoPalette.InkDeep);
        _talentButton.onClick.AddListener(OpenTalent);

        _achievementButton = InkButton.Create(
            canvasObject.transform,
            "BtnAchievement",
            "成  就",
            InkButtonStyle.Secondary,
            new Vector2(116f, 40f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        _achievementInkButton = _achievementButton.GetComponent<InkButton>();
        _achievementInkButton.ConfigureStyle(
            InkButtonStyle.Secondary, "成  就", CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack, TextAnchor.MiddleCenter, ShuiMoPalette.InkDeep);
        _achievementButton.onClick.AddListener(OpenAchievement);

        _rankButton = InkButton.Create(
            canvasObject.transform,
            "BtnRank",
            "排行榜",
            InkButtonStyle.Secondary,
            new Vector2(116f, 40f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkDeep);
        _rankInkButton = _rankButton.GetComponent<InkButton>();
        _rankButton.onClick.AddListener(OpenRank);

        _settingsButton = InkButton.Create(
            canvasObject.transform,
            "BtnSettings",
            "设  置",
            InkButtonStyle.Secondary,
            new Vector2(116f, 40f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkDeep);
        _settingsInkButton = _settingsButton.GetComponent<InkButton>();
        _settingsButton.onClick.AddListener(OpenSettings);

        _quitButton = InkButton.Create(
            canvasObject.transform,
            "BtnQuit",
            "退出游戏",
            InkButtonStyle.Secondary,
            new Vector2(116f, 40f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkMedium);
        _quitInkButton = _quitButton.GetComponent<InkButton>();
        _quitButton.onClick.AddListener(QuitGame);

        _retryButton = InkButton.Create(
            canvasObject.transform,
            "BtnRetry",
            "重试连接",
            InkButtonStyle.Seal,
            new Vector2(184f, 40f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.RicePaper);
        _retryButton.onClick.AddListener(RetrySession);
        _retryButton.gameObject.SetActive(false);

        ApplyResponsiveLayout();
    }

    private void BuildScenicBackgroundLayers(Transform parent)
    {
        // 远景山水
        var farObj = new GameObject("BgFarMountain");
        farObj.transform.SetParent(parent, false);
        var farRt = farObj.AddComponent<RectTransform>();
        Stretch(farRt);
        _bgFarImage = farObj.AddComponent<Image>();
        _bgFarImage.sprite = InkUiKitAssets.GetBackgroundLayer(1, "far");
        _bgFarImage.color = new Color(1f, 1f, 1f, 0.72f);
        _bgFarImage.preserveAspect = false;
        _bgFarImage.raycastTarget = false;
        _bgFarImage.enabled = _bgFarImage.sprite != null;

        // 左上淡朱砂旭日（呼应方案甲主菜单概念图点睛朱砂红日）
        var sunObj = new GameObject("InkSun");
        sunObj.transform.SetParent(parent, false);
        _inkSunRect = sunObj.AddComponent<RectTransform>();
        _inkSunImage = sunObj.AddComponent<Image>();
        _sunSprite = InkUiArtFactory.CreateInkSunSprite(128);
        _inkSunImage.sprite = _sunSprite;
        _inkSunImage.color = new Color(1f, 1f, 1f, 0.82f);
        _inkSunImage.preserveAspect = true;
        _inkSunImage.raycastTarget = false;

        // 中景竹林瀑布
        var midObj = new GameObject("BgMidBamboo");
        midObj.transform.SetParent(parent, false);
        var midRt = midObj.AddComponent<RectTransform>();
        Stretch(midRt);
        _bgMidImage = midObj.AddComponent<Image>();
        _bgMidImage.sprite = InkUiKitAssets.GetBackgroundLayer(1, "mid");
        _bgMidImage.color = new Color(1f, 1f, 1f, 0.56f);
        _bgMidImage.preserveAspect = false;
        _bgMidImage.raycastTarget = false;
        _bgMidImage.enabled = _bgMidImage.sprite != null;

        // 近景山石竹枝（贴底压住大侠脚下地面感）
        var nearObj = new GameObject("BgNearForeground");
        nearObj.transform.SetParent(parent, false);
        var nearRt = nearObj.AddComponent<RectTransform>();
        nearRt.anchorMin = new Vector2(0f, 0f);
        nearRt.anchorMax = new Vector2(1f, 0.52f);
        nearRt.offsetMin = Vector2.zero;
        nearRt.offsetMax = Vector2.zero;
        _bgNearImage = nearObj.AddComponent<Image>();
        _bgNearImage.sprite = InkUiKitAssets.GetBackgroundLayer(1, "near");
        _bgNearImage.color = new Color(1f, 1f, 1f, 0.68f);
        _bgNearImage.preserveAspect = false;
        _bgNearImage.raycastTarget = false;
        _bgNearImage.enabled = _bgNearImage.sprite != null;

        // 右侧平滑宣纸留白渐变衬底（左缘 0% 渐变至右侧 54%，彻底消除垂直硬接缝）
        var rightVeilObj = new GameObject("MenuPaperVeil");
        rightVeilObj.transform.SetParent(parent, false);
        var veilRt = rightVeilObj.AddComponent<RectTransform>();
        veilRt.anchorMin = new Vector2(0.32f, 0f);
        veilRt.anchorMax = new Vector2(1f, 1f);
        veilRt.offsetMin = Vector2.zero;
        veilRt.offsetMax = Vector2.zero;
        var veilImg = rightVeilObj.AddComponent<RawImage>();
        _paperVeilTexture = CreateRightFadePaperTexture(128, 4, ShuiMoPalette.RicePaper, 0.54f);
        veilImg.texture = _paperVeilTexture;
        veilImg.color = Color.white;
        veilImg.raycastTarget = false;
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
            // 竖屏布局（540x960，逻辑画布 540x960，全部 8px 网格）
            PlaceCenterOffset(_inkSunRect, new Vector2(-152f, 360f), new Vector2(112f, 112f));
            PlaceCenterOffset(_titleFrameRect, new Vector2(0f, 352f), new Vector2(272f, 112f));
            PlaceCenterOffset(_titleRect, new Vector2(-24f, 356f), new Vector2(112f, 96f));
            PlaceCenterOffset(_sealRect, new Vector2(48f, 352f), new Vector2(44f, 44f));
            PlaceCenterOffset(_subtitleRect, new Vector2(0f, 280f), new Vector2(360f, 28f));

            PlaceCenterOffset(_keyArtRect, new Vector2(0f, 88f), new Vector2(328f, 328f));

            PlaceCenterOffset(_sessionStripRect, new Vector2(0f, -96f), new Vector2(320f, 40f));
            PlaceCenterOffset(_nicknameText.rectTransform, new Vector2(-72f, 0f), new Vector2(140f, 32f));
            PlaceCenterOffset(_statusText.rectTransform, new Vector2(72f, 0f), new Vector2(160f, 28f));

            PlaceCenterOffset(_startButton.GetComponent<RectTransform>(), new Vector2(0f, -160f), new Vector2(264f, 56f));
            PlaceCenterOffset(_stageSelectButton.GetComponent<RectTransform>(), new Vector2(-72f, -232f), new Vector2(128f, 44f));
            PlaceCenterOffset(_talentButton.GetComponent<RectTransform>(), new Vector2(72f, -232f), new Vector2(128f, 44f));
            PlaceCenterOffset(_achievementButton.GetComponent<RectTransform>(), new Vector2(-72f, -292f), new Vector2(128f, 44f));
            PlaceCenterOffset(_rankButton.GetComponent<RectTransform>(), new Vector2(72f, -292f), new Vector2(128f, 44f));
            PlaceCenterOffset(_settingsButton.GetComponent<RectTransform>(), new Vector2(-72f, -352f), new Vector2(128f, 44f));
            PlaceCenterOffset(_quitButton.GetComponent<RectTransform>(), new Vector2(72f, -352f), new Vector2(128f, 44f));
            PlaceCenterOffset(_retryButton.GetComponent<RectTransform>(), new Vector2(0f, -416f), new Vector2(200f, 40f));
        }
        else
        {
            // 横屏布局（960x540，方案甲左侠右题与右侧朱砂主按钮构图，全部 8px 网格）
            const float leftHeroX = -224f;
            const float rightAxisX = 216f;

            // 左上红日 + 左侧大侠立绘
            PlaceCenterOffset(_inkSunRect, new Vector2(-328f, 152f), new Vector2(120f, 120f));
            PlaceCenterOffset(_keyArtRect, new Vector2(leftHeroX, -24f), new Vector2(344f, 368f));

            // 左下角侠客名与联网状态条
            PlaceCenterOffset(_sessionStripRect, new Vector2(leftHeroX, -232f), new Vector2(304f, 36f));
            PlaceCenterOffset(_nicknameText.rectTransform, new Vector2(-72f, 0f), new Vector2(136f, 28f));
            PlaceCenterOffset(_statusText.rectTransform, new Vector2(68f, 0f), new Vector2(156f, 24f));

            // 右上大题字“剑” + 墨笔云纹框 + 朱砂方印
            PlaceCenterOffset(_titleFrameRect, new Vector2(rightAxisX, 168f), new Vector2(288f, 108f));
            PlaceCenterOffset(_titleRect, new Vector2(rightAxisX - 24f, 172f), new Vector2(112f, 96f));
            PlaceCenterOffset(_sealRect, new Vector2(rightAxisX + 48f, 168f), new Vector2(44f, 44f));
            PlaceCenterOffset(_subtitleRect, new Vector2(rightAxisX, 104f), new Vector2(304f, 24f));

            // 右侧朱砂重笔主按钮“开始战斗” + 3 行清爽次按钮
            PlaceCenterOffset(_startButton.GetComponent<RectTransform>(), new Vector2(rightAxisX, 44f), new Vector2(256f, 56f));
            PlaceCenterOffset(_stageSelectButton.GetComponent<RectTransform>(), new Vector2(rightAxisX - 68f, -24f), new Vector2(120f, 40f));
            PlaceCenterOffset(_talentButton.GetComponent<RectTransform>(), new Vector2(rightAxisX + 68f, -24f), new Vector2(120f, 40f));

            PlaceCenterOffset(_achievementButton.GetComponent<RectTransform>(), new Vector2(rightAxisX - 68f, -80f), new Vector2(120f, 40f));
            PlaceCenterOffset(_rankButton.GetComponent<RectTransform>(), new Vector2(rightAxisX + 68f, -80f), new Vector2(120f, 40f));

            PlaceCenterOffset(_settingsButton.GetComponent<RectTransform>(), new Vector2(rightAxisX - 68f, -136f), new Vector2(120f, 40f));
            PlaceCenterOffset(_quitButton.GetComponent<RectTransform>(), new Vector2(rightAxisX + 68f, -136f), new Vector2(120f, 40f));

            PlaceCenterOffset(_retryButton.GetComponent<RectTransform>(), new Vector2(rightAxisX, -196f), new Vector2(184f, 40f));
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
        SceneManager.LoadScene("BattleScene", LoadSceneMode.Single);
    }

    private void OpenStageSelect()
    {
        AudioManager.Instance?.PlaySFX("ui_click");
        StageSelectUI.Show();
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

    private static void PlaceCenterOffset(RectTransform rectTransform, Vector2 centerOffset, Vector2 size)
    {
        if (rectTransform == null) return;
        rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
        rectTransform.anchoredPosition = centerOffset;
        rectTransform.sizeDelta = size;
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

    private static Texture2D CreateRightFadePaperTexture(int width, int height, Color paperColor, float maxAlpha)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[width * height];
        for (int x = 0; x < width; x++)
        {
            float t = width <= 1 ? 1f : (float)x / (width - 1);
            float smooth = t * t * (3f - 2f * t);
            Color c = new Color(paperColor.r, paperColor.g, paperColor.b, smooth * maxAlpha);
            for (int y = 0; y < height; y++)
            {
                pixels[y * width + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, false);
        return tex;
    }

    private static Texture2D CreateHorizontalFeatheredStripTexture(int width, int height, Color color, float maxAlpha)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float vy = height <= 1 ? 0.5f : (float)y / (height - 1);
            float edgeY = Mathf.Clamp01(Mathf.Min(vy, 1f - vy) / 0.20f);
            float smoothY = edgeY * edgeY * (3f - 2f * edgeY);
            for (int x = 0; x < width; x++)
            {
                float vx = width <= 1 ? 0.5f : (float)x / (width - 1);
                float edgeX = Mathf.Clamp01(Mathf.Min(vx, 1f - vx) / 0.14f);
                float smoothX = edgeX * edgeX * (3f - 2f * edgeX);
                pixels[y * width + x] = new Color(color.r, color.g, color.b, smoothX * smoothY * maxAlpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, false);
        return tex;
    }
}
