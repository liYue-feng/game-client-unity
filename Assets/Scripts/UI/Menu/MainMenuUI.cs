using Game.Online;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MainMenuUI : MonoBehaviour
{
    private const string MenuCanvasName = "MenuCanvas";

    private Font _font;
    private OnlineSessionHost _onlineSession;
    private Text _statusText;
    private Text _nicknameText;
    private Button _startButton;
    private Button _talentButton;
    private Button _achievementButton;
    private Button _rankButton;
    private Button _settingsButton;
    private Button _retryButton;
    private Button _quitButton;
    private Texture2D _paperTexture;
    private Texture2D _titleStrokeTexture;
    private Sprite _sealSprite;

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
        _font = CombatUiFontProvider.GetRegularFont();
        BuildUi();
        BindOnlineSession();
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
        if (_titleStrokeTexture != null) { Destroy(_titleStrokeTexture); _titleStrokeTexture = null; }
        if (_sealSprite != null)
        {
            if (_sealSprite.texture != null) Destroy(_sealSprite.texture);
            Destroy(_sealSprite);
            _sealSprite = null;
        }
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
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();

        // 1. 宣纸底色与大面积留白
        var background = CreateRawImage(canvasObject.transform, "PaperBackground");
        _paperTexture = InkUiArtFactory.CreateRicePaperTexture(256, 256);
        background.texture = _paperTexture;
        background.uvRect = new Rect(0f, 0f, 6f, 4f);
        Stretch(background.rectTransform);

        // 2. 左侧非对称题字区（留白 + 真实枯笔飞白墨迹 + 竖排主标题 + 朱砂篆印）
        var strokeObj = CreateRawImage(canvasObject.transform, "TitleBrushStroke");
        _titleStrokeTexture = InkUiArtFactory.CreateCalligraphyAccentStroke(
            96, 460, vertical: true, ShuiMoPalette.InkPale, maxAlpha: 0.55f);
        strokeObj.texture = _titleStrokeTexture;
        PlaceCenterOffset(strokeObj.rectTransform, new Vector2(-464f, 64f), new Vector2(112f, 520f));

        // 竖排大题字“剑”
        var title = CreateText(
            canvasObject.transform,
            "Title",
            "剑",
            CombatUiFontProvider.FontSizeHero,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        title.color = ShuiMoPalette.InkBlack;
        PlaceCenterOffset(title.rectTransform, new Vector2(-464f, 152f), new Vector2(160f, 128f));

        // 真实可读朱砂篆刻方印（“墨剑”，占画面极小面积，清晰可读）
        CreateTitleSeal(canvasObject.transform, new Vector2(-368f, 96f));

        // 题字下竖向副题（古朴简洁，8px 网格对齐）
        var subtitle = CreateText(
            canvasObject.transform,
            "Subtitle",
            "水墨武侠 · 行于无尽",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter,
            UiFontWeight.Regular);
        subtitle.color = ShuiMoPalette.InkMedium;
        PlaceCenterOffset(subtitle.rectTransform, new Vector2(-464f, 8f), new Vector2(360f, 40f));

        // 侠客名与联网状态（沿题字中轴落下，克制简洁）
        _nicknameText = CreateText(
            canvasObject.transform,
            "Nickname",
            "游侠",
            CombatUiFontProvider.FontSizeSubTitle,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        _nicknameText.color = ShuiMoPalette.InkDeep;
        PlaceCenterOffset(_nicknameText.rectTransform, new Vector2(-464f, -152f), new Vector2(360f, 48f));

        _statusText = CreateText(
            canvasObject.transform,
            "Status",
            "离线游玩",
            CombatUiFontProvider.FontSizeCaption,
            TextAnchor.MiddleCenter,
            UiFontWeight.Regular);
        _statusText.color = ShuiMoPalette.FlowerBlue;
        _statusText.resizeTextForBestFit = true;
        _statusText.resizeTextMinSize = CombatUiFontProvider.FontSizeCaption;
        _statusText.resizeTextMaxSize = CombatUiFontProvider.FontSizeBody;
        PlaceCenterOffset(_statusText.rectTransform, new Vector2(-464f, -200f), new Vector2(440f, 36f));

        // 3. 右侧错落主次分明按钮区（偏右留白，非居中对称，全部 8px 网格）
        const float rightAxisX = 368f;

        // 一级主操作：开始战斗（不规则毛笔墨框 + 朱砂点睛圆点，最突出）
        _startButton = CreateStyledButton(
            canvasObject.transform,
            "BtnStart",
            "开始战斗",
            new Vector2(rightAxisX, 200f),
            new Vector2(384f, 88f),
            InkButtonStyle.PrimaryFrame,
            CombatUiFontProvider.FontSizeSubTitle,
            ShuiMoPalette.InkBlack);
        _startButton.onClick.AddListener(StartGame);

        // 二级核心局外成长入口：天赋、成就（并排双墨笔下划线，触控热区充裕）
        _talentButton = CreateStyledButton(
            canvasObject.transform,
            "BtnTalent",
            "天 赋",
            new Vector2(rightAxisX - 104f, 80f),
            new Vector2(176f, 64f),
            InkButtonStyle.BrushUnderline,
            CombatUiFontProvider.FontSizeBody,
            ShuiMoPalette.InkBlack);
        _talentButton.onClick.AddListener(OpenTalent);

        _achievementButton = CreateStyledButton(
            canvasObject.transform,
            "BtnAchievement",
            "成 就",
            new Vector2(rightAxisX + 104f, 80f),
            new Vector2(176f, 64f),
            InkButtonStyle.BrushUnderline,
            CombatUiFontProvider.FontSizeBody,
            ShuiMoPalette.InkBlack);
        _achievementButton.onClick.AddListener(OpenAchievement);

        // 三级辅助入口：纯墨字 + 下方一笔淡墨飞白（无模板矩形框）
        _rankButton = CreateStyledButton(
            canvasObject.transform,
            "BtnRank",
            "排行榜",
            new Vector2(rightAxisX - 48f, -24f),
            new Vector2(288f, 56f),
            InkButtonStyle.BrushUnderlineSubtle,
            CombatUiFontProvider.FontSizeBody,
            ShuiMoPalette.InkDeep,
            TextAnchor.MiddleLeft);
        _rankButton.onClick.AddListener(OpenRank);

        _settingsButton = CreateStyledButton(
            canvasObject.transform,
            "BtnSettings",
            "设  置",
            new Vector2(rightAxisX - 48f, -96f),
            new Vector2(288f, 56f),
            InkButtonStyle.BrushUnderlineSubtle,
            CombatUiFontProvider.FontSizeBody,
            ShuiMoPalette.InkDeep,
            TextAnchor.MiddleLeft);
        _settingsButton.onClick.AddListener(OpenSettings);

        _quitButton = CreateStyledButton(
            canvasObject.transform,
            "BtnQuit",
            "退出游戏",
            new Vector2(rightAxisX - 48f, -176f),
            new Vector2(288f, 56f),
            InkButtonStyle.BrushUnderlineSubtle,
            CombatUiFontProvider.FontSizeBody,
            ShuiMoPalette.InkMedium,
            TextAnchor.MiddleLeft);
        _quitButton.onClick.AddListener(QuitGame);

        _retryButton = CreateStyledButton(
            canvasObject.transform,
            "BtnRetry",
            "重试连接",
            new Vector2(rightAxisX - 48f, -248f),
            new Vector2(288f, 56f),
            InkButtonStyle.VermillionAccent,
            CombatUiFontProvider.FontSizeBody,
            ShuiMoPalette.Vermillion);
        _retryButton.onClick.AddListener(RetrySession);
        _retryButton.gameObject.SetActive(false);
    }

    private void CreateTitleSeal(Transform parent, Vector2 offset)
    {
        var sealObject = new GameObject("TitleSeal");
        sealObject.transform.SetParent(parent, false);
        var sealRect = sealObject.AddComponent<RectTransform>();
        PlaceCenterOffset(sealRect, offset, new Vector2(64f, 64f));

        var sealImage = sealObject.AddComponent<Image>();
        _sealSprite = InkUiArtFactory.CreateSealSprite(96, ShuiMoPalette.Vermillion);
        sealImage.sprite = _sealSprite;

        var sealText = CreateText(
            sealObject.transform,
            "SealText",
            "墨\n剑",
            CombatUiFontProvider.FontSizeCaption,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        sealText.color = ShuiMoPalette.RicePaper;
        sealText.lineSpacing = 0.95f;
        sealText.verticalOverflow = VerticalWrapMode.Overflow;
        Stretch(sealText.rectTransform);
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

    private static Button CreateStyledButton(
        Transform parent,
        string name,
        string label,
        Vector2 centerOffset,
        Vector2 size,
        InkButtonStyle style,
        int fontSize,
        Color textColor,
        TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        var buttonObject = new GameObject(name);
        buttonObject.transform.SetParent(parent, false);
        var rectTransform = buttonObject.AddComponent<RectTransform>();
        PlaceCenterOffset(rectTransform, centerOffset, size);
        var inkButton = buttonObject.AddComponent<InkButton>();
        inkButton.ConfigureStyle(style, label, fontSize, textColor, alignment);
        return buttonObject.GetComponent<Button>();
    }

    private Text CreateText(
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
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = ShuiMoPalette.InkBlack;
        text.text = content;
        text.verticalOverflow = VerticalWrapMode.Overflow;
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
