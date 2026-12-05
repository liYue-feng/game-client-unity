using Game.Online;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 主菜单水墨界面（960x540 参考分辨率，支持微信横屏/竖屏自适应）：
/// - 宣纸留白底 + 统一后处理水墨主视觉插画（可通过替换 Sprites/UI/MainMenu_KeyArt.png 直接换图）；
/// - 题字“剑”去除模糊竖晕，留白配可读朱砂篆刻方印“墨剑”；
/// - 按钮统一采用 InkButton 主次样式（Primary 浓墨笔刷底+宣纸字 / Secondary 墨字+一笔淡墨）。
/// </summary>
public sealed class MainMenuUI : MonoBehaviour
{
    private const string MenuCanvasName = "MenuCanvas";
    public const string DefaultKeyArtResourcePath = "Sprites/UI/MainMenu_KeyArt";

    [Tooltip("可选：直接覆盖主视觉插画；留空则自动加载 Resources/Sprites/UI/MainMenu_KeyArt")]
    public Sprite keyArtOverride;

    private OnlineSessionHost _onlineSession;
    private RectTransform _canvasRect;
    private Image _keyArtImage;
    private RectTransform _keyArtRect;
    private RectTransform _titleRect;
    private RectTransform _sealRect;
    private RectTransform _subtitleRect;
    private Text _nicknameText;
    private Text _statusText;
    private Button _startButton;
    private Button _talentButton;
    private Button _achievementButton;
    private Button _rankButton;
    private Button _settingsButton;
    private Button _retryButton;
    private Button _quitButton;
    private InkButton _rankInkButton;
    private InkButton _settingsInkButton;
    private InkButton _quitInkButton;

    private Texture2D _paperTexture;
    private Sprite _sealSprite;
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
        if (_talentButton != null) _talentButton.onClick.RemoveListener(OpenTalent);
        if (_achievementButton != null) _achievementButton.onClick.RemoveListener(OpenAchievement);
        if (_settingsButton != null) _settingsButton.onClick.RemoveListener(OpenSettings);
        if (_rankButton != null) _rankButton.onClick.RemoveListener(OpenRank);
        if (_retryButton != null) _retryButton.onClick.RemoveListener(RetrySession);
        if (_quitButton != null) _quitButton.onClick.RemoveListener(QuitGame);

        if (_paperTexture != null) { Destroy(_paperTexture); _paperTexture = null; }
        if (_sealSprite != null)
        {
            if (_sealSprite.texture != null) Destroy(_sealSprite.texture);
            Destroy(_sealSprite);
            _sealSprite = null;
        }
    }

    /// <summary>供测试或外部调用强制刷新当前画布方向对应的响应式排布</summary>
    public void RefreshLayoutNow()
    {
        ApplyResponsiveLayout();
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
        Stretch(background.rectTransform);

        // 2. 水墨主视觉插画槽位（直接替换 Assets/Resources/Sprites/UI/MainMenu_KeyArt.png 即可换图）
        var keyArtObj = new GameObject("MainMenuKeyArt");
        keyArtObj.transform.SetParent(canvasObject.transform, false);
        _keyArtRect = keyArtObj.AddComponent<RectTransform>();
        _keyArtImage = keyArtObj.AddComponent<Image>();
        _keyArtImage.sprite = keyArtOverride != null
            ? keyArtOverride
            : Resources.Load<Sprite>(DefaultKeyArtResourcePath);
        _keyArtImage.preserveAspect = true;
        _keyArtImage.color = Color.white;
        _keyArtImage.raycastTarget = false;
        _keyArtImage.enabled = _keyArtImage.sprite != null;

        // 3. 大题字“剑”（纯粹宣纸留白，去掉模糊竖晕）
        var title = CreateText(
            canvasObject.transform,
            "Title",
            "剑",
            CombatUiFontProvider.FontSizeHero,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        title.color = ShuiMoPalette.InkBlack;
        _titleRect = title.rectTransform;

        // 真实可读朱砂篆刻方印“墨剑”
        _sealRect = CreateTitleSeal(canvasObject.transform);

        // 副题（16px 正文下限，清晰可读）
        var subtitle = CreateText(
            canvasObject.transform,
            "Subtitle",
            "水墨武侠 · 行于无尽",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter,
            UiFontWeight.Regular);
        subtitle.color = ShuiMoPalette.InkMedium;
        _subtitleRect = subtitle.rectTransform;

        // 侠客名与联网状态
        _nicknameText = CreateText(
            canvasObject.transform,
            "Nickname",
            "游侠",
            CombatUiFontProvider.FontSizeLabel,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        _nicknameText.color = ShuiMoPalette.InkDeep;

        _statusText = CreateText(
            canvasObject.transform,
            "Status",
            "离线游玩",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter,
            UiFontWeight.Regular);
        _statusText.color = ShuiMoPalette.FlowerBlue;

        // 4. 统一主次按钮体系（InkButton.Primary 浓墨笔刷底+宣纸字 / InkButton.Secondary 墨字+一笔淡墨）
        _startButton = InkButton.Create(
            canvasObject.transform,
            "BtnStart",
            "开始战斗",
            InkButtonStyle.Primary,
            new Vector2(240f, 56f),
            null,
            CombatUiFontProvider.FontSizeSubTitle,
            ShuiMoPalette.RicePaper);
        _startButton.onClick.AddListener(StartGame);

        _talentButton = InkButton.Create(
            canvasObject.transform,
            "BtnTalent",
            "天 赋",
            InkButtonStyle.Secondary,
            new Vector2(112f, 44f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        _talentButton.GetComponent<InkButton>().ConfigureStyle(
            InkButtonStyle.Secondary, "天 赋", CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack, TextAnchor.MiddleCenter, ShuiMoPalette.InkDeep);
        _talentButton.onClick.AddListener(OpenTalent);

        _achievementButton = InkButton.Create(
            canvasObject.transform,
            "BtnAchievement",
            "成 就",
            InkButtonStyle.Secondary,
            new Vector2(112f, 44f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        _achievementButton.GetComponent<InkButton>().ConfigureStyle(
            InkButtonStyle.Secondary, "成 就", CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack, TextAnchor.MiddleCenter, ShuiMoPalette.InkDeep);
        _achievementButton.onClick.AddListener(OpenAchievement);

        _rankButton = InkButton.Create(
            canvasObject.transform,
            "BtnRank",
            "排行榜",
            InkButtonStyle.Secondary,
            new Vector2(224f, 40f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkDeep,
            TextAnchor.MiddleLeft);
        _rankInkButton = _rankButton.GetComponent<InkButton>();
        _rankButton.onClick.AddListener(OpenRank);

        _settingsButton = InkButton.Create(
            canvasObject.transform,
            "BtnSettings",
            "设  置",
            InkButtonStyle.Secondary,
            new Vector2(224f, 40f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkDeep,
            TextAnchor.MiddleLeft);
        _settingsInkButton = _settingsButton.GetComponent<InkButton>();
        _settingsButton.onClick.AddListener(OpenSettings);

        _quitButton = InkButton.Create(
            canvasObject.transform,
            "BtnQuit",
            "退出游戏",
            InkButtonStyle.Secondary,
            new Vector2(224f, 40f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkMedium,
            TextAnchor.MiddleLeft);
        _quitInkButton = _quitButton.GetComponent<InkButton>();
        _quitButton.onClick.AddListener(QuitGame);

        _retryButton = InkButton.Create(
            canvasObject.transform,
            "BtnRetry",
            "重试连接",
            InkButtonStyle.Seal,
            new Vector2(208f, 44f),
            null,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.RicePaper);
        _retryButton.onClick.AddListener(RetrySession);
        _retryButton.gameObject.SetActive(false);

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
            // 竖屏布局（如 540x960，逻辑画布 540x960，全部 8px 网格）
            PlaceCenterOffset(_titleRect, new Vector2(-24f, 368f), new Vector2(112f, 88f));
            PlaceCenterOffset(_sealRect, new Vector2(48f, 368f), new Vector2(48f, 48f));
            PlaceCenterOffset(_subtitleRect, new Vector2(0f, 304f), new Vector2(360f, 28f));

            PlaceCenterOffset(_keyArtRect, new Vector2(0f, 112f), new Vector2(448f, 352f));

            PlaceCenterOffset(_nicknameText.rectTransform, new Vector2(0f, -88f), new Vector2(320f, 32f));
            PlaceCenterOffset(_statusText.rectTransform, new Vector2(0f, -120f), new Vector2(360f, 28f));

            PlaceCenterOffset(_startButton.GetComponent<RectTransform>(), new Vector2(0f, -184f), new Vector2(264f, 56f));
            PlaceCenterOffset(_talentButton.GetComponent<RectTransform>(), new Vector2(-72f, -256f), new Vector2(120f, 44f));
            PlaceCenterOffset(_achievementButton.GetComponent<RectTransform>(), new Vector2(72f, -256f), new Vector2(120f, 44f));

            PlaceCenterOffset(_rankButton.GetComponent<RectTransform>(), new Vector2(0f, -320f), new Vector2(224f, 40f));
            PlaceCenterOffset(_settingsButton.GetComponent<RectTransform>(), new Vector2(0f, -376f), new Vector2(224f, 40f));
            PlaceCenterOffset(_quitButton.GetComponent<RectTransform>(), new Vector2(0f, -432f), new Vector2(224f, 40f));
            PlaceCenterOffset(_retryButton.GetComponent<RectTransform>(), new Vector2(0f, -472f), new Vector2(208f, 40f));

            SetSubButtonAlignment(TextAnchor.MiddleCenter);
        }
        else
        {
            // 横屏布局（960x540，左图右钮非对称构图，全部 8px 网格）
            const float leftAxisX = -208f;
            const float rightAxisX = 248f;

            PlaceCenterOffset(_titleRect, new Vector2(leftAxisX - 24f, 184f), new Vector2(112f, 88f));
            PlaceCenterOffset(_sealRect, new Vector2(leftAxisX + 48f, 184f), new Vector2(48f, 48f));
            PlaceCenterOffset(_subtitleRect, new Vector2(leftAxisX, 128f), new Vector2(320f, 28f));

            // 左侧主视觉水墨插画，填实下半屏，羽化边缘融入宣纸
            PlaceCenterOffset(_keyArtRect, new Vector2(leftAxisX, -40f), new Vector2(440f, 344f));

            // 左下角侠客名与状态（贴合底部留白，不遮挡人物）
            PlaceCenterOffset(_nicknameText.rectTransform, new Vector2(leftAxisX - 64f, -232f), new Vector2(160f, 32f));
            PlaceCenterOffset(_statusText.rectTransform, new Vector2(leftAxisX + 80f, -232f), new Vector2(200f, 28f));

            // 右侧主次分明按钮区
            PlaceCenterOffset(_startButton.GetComponent<RectTransform>(), new Vector2(rightAxisX, 120f), new Vector2(240f, 56f));
            PlaceCenterOffset(_talentButton.GetComponent<RectTransform>(), new Vector2(rightAxisX - 64f, 40f), new Vector2(112f, 44f));
            PlaceCenterOffset(_achievementButton.GetComponent<RectTransform>(), new Vector2(rightAxisX + 64f, 40f), new Vector2(112f, 44f));

            PlaceCenterOffset(_rankButton.GetComponent<RectTransform>(), new Vector2(rightAxisX, -32f), new Vector2(224f, 40f));
            PlaceCenterOffset(_settingsButton.GetComponent<RectTransform>(), new Vector2(rightAxisX, -88f), new Vector2(224f, 40f));
            PlaceCenterOffset(_quitButton.GetComponent<RectTransform>(), new Vector2(rightAxisX, -144f), new Vector2(224f, 40f));
            PlaceCenterOffset(_retryButton.GetComponent<RectTransform>(), new Vector2(rightAxisX, -208f), new Vector2(208f, 44f));

            SetSubButtonAlignment(TextAnchor.MiddleLeft);
        }
    }

    private void SetSubButtonAlignment(TextAnchor align)
    {
        if (_rankInkButton != null)
        {
            _rankInkButton.ConfigureStyle(InkButtonStyle.Secondary, "排行榜", CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.InkDeep, align);
        }

        if (_settingsInkButton != null)
        {
            _settingsInkButton.ConfigureStyle(InkButtonStyle.Secondary, "设  置", CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.InkDeep, align);
        }

        if (_quitInkButton != null)
        {
            _quitInkButton.ConfigureStyle(InkButtonStyle.Secondary, "退出游戏", CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.InkMedium, align);
        }
    }

    private RectTransform CreateTitleSeal(Transform parent)
    {
        var sealObject = new GameObject("TitleSeal");
        sealObject.transform.SetParent(parent, false);
        var sealRect = sealObject.AddComponent<RectTransform>();
        PlaceCenterOffset(sealRect, Vector2.zero, new Vector2(48f, 48f));

        var sealImage = sealObject.AddComponent<Image>();
        _sealSprite = InkUiArtFactory.CreateSealSprite(96, ShuiMoPalette.Vermillion);
        sealImage.sprite = _sealSprite;

        var sealText = CreateText(
            sealObject.transform,
            "SealText",
            "墨\n剑",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        sealText.color = ShuiMoPalette.RicePaper;
        sealText.lineSpacing = 0.88f;
        sealText.verticalOverflow = VerticalWrapMode.Overflow;
        Stretch(sealText.rectTransform);
        return sealRect;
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
        UiFontWeight weight = UiFontWeight.Regular)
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
        CombatUiFontProvider.Apply(text, weight);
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
}
