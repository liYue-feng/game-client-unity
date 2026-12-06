using System;
using System.Collections.Generic;
using Game.Gameplay;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 战斗 HUD 总控（1:1 还原概念稿 A-splash_2-hud，规格见 F:\ui-concepts\spec-1to1.md 第 2 节）：
/// - 左上：朱砂方印头像（2.1..7.1, 3.7..14.1）+ 朱砂笔刷血条（7.7..29.6, 4.4..8.6）+ 浓墨笔刷气条（7.7..28.3, 9.6..13.6）；
/// - 中上：横向波次小卷轴（36.7..63.3, 3.3..13.0）；
/// - 右上：朱砂双竖暂停印章（92.7..98.2, 3.7..13.3）+ 连击计数；
/// - 左下：水墨墨圈摇杆（2.5..18.8, 68.1..94.8）；
/// - 中下：朱砂等级小印（27.8..31.3, 88.9..95.6）+ 赭石浓墨笔刷经验条（31.5..73.3, 90.7..94.1）；
/// - 右下：3 枚水墨技能墨圈（严格控制在 82..98, 70..95 范围内，不遮挡概念稿主体）。
/// </summary>
public class BattleHUD : MonoBehaviour
{
    private static BattleHUD _instance;
    public static BattleHUD Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("[BattleHUD]");
                _instance = go.AddComponent<BattleHUD>();
            }
            return _instance;
        }
    }

    /// <summary>右下角 3 枚技能按钮点击事件（0=刀光/斩，1=旋涡/绝，2=身法/闪），供玩法分支接入。</summary>
    public event Action<int> OnSkillButtonClicked;

    private Canvas _canvas;
    private RectTransform _canvasRect;
    private RectTransform _statusPanelRect;
    private RectTransform _avatarRect;
    private RectTransform _hpLabelRect;
    private RectTransform _hpBarRect;
    private RectTransform _staminaLabelRect;
    private RectTransform _staminaBarRect;
    private RectTransform _expPanelRect;
    private RectTransform _levelSealRect;
    private RectTransform _expLabelRect;
    private RectTransform _expBarRect;
    private RectTransform _waveObjectiveRect;
    private RectTransform _bossHpRect;
    private RectTransform _pauseButtonRect;
    private RectTransform _comboRect;
    private RectTransform _skillGroupRect;

    private PlayerHPBar _playerHPBar;
    private StaminaBar _staminaBar;
    private ComboCounter _comboCounter;
    private ExpBar _expBar;
    private Button _pauseButton;
    private InkVirtualJoystick _virtualJoystick;
    private WaveSpawner _waveSpawner;
    private WaveObjectiveView _waveObjectiveView;
    private BossHPBar _bossHpBar;

    private bool _playerHudInitialized;
    private bool _spawnerEventsSubscribed;
    private int _currentWaveIndex;
    private int _totalWaves;
    private int _aliveEnemies;
    private Vector2 _lastCanvasSize;
    private readonly List<Sprite> _ownedSprites = new List<Sprite>();

    public InkVirtualJoystick VirtualJoystick => _virtualJoystick;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;

        _canvas = GetComponent<Canvas>();
        if (_canvas == null)
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        InkUiLayout.EnsureCanvasScaler(gameObject);
        _canvasRect = GetComponent<RectTransform>();

        if (GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }
    }

    private void LateUpdate()
    {
        if (!_playerHudInitialized || _canvasRect == null)
        {
            return;
        }

        var size = _canvasRect.rect.size;
        if (size.x > 1f && size.y > 1f && (Mathf.Abs(size.x - _lastCanvasSize.x) > 1f || Mathf.Abs(size.y - _lastCanvasSize.y) > 1f))
        {
            ApplyResponsiveLayout();
        }
    }

    /// <summary>供测试或外部在切换分辨率后立即刷新 HUD 响应式排布。</summary>
    public void RefreshLayoutNow()
    {
        ApplyResponsiveLayout();
    }

    /// <summary>
    /// 为玩家初始化 HUD（1:1 对齐概念稿 A-splash_2-hud，支持横屏 16:9 与 540x960 竖屏自适应）。
    /// </summary>
    public void InitializeForPlayer(CharacterStats playerStats)
    {
        if (_playerHudInitialized)
        {
            return;
        }

        // 1. 左上角透明编组容器（无矩形灰底块，保证不污染背景色调，同时保持 StatusPanel 节点兼容测试）
        var statusPanel = CreateTransparentGroup(_canvas.transform, "StatusPanel");
        _statusPanelRect = statusPanel.GetComponent<RectTransform>();

        CreateAvatarCluster(statusPanel.transform);

        var hpBrush = BrushBar.Create(
            statusPanel.transform,
            "HPBar",
            BrushBarVariant.Hp,
            new Vector2(210f, 22f),
            new Vector2(0f, 1f),
            Vector2.zero);
        _hpBarRect = hpBrush.GetComponent<RectTransform>();
        var hpBar = hpBrush.gameObject.AddComponent<PlayerHPBar>();
        hpBar.hpSlider = hpBrush.Slider;
        hpBar.fillImage = hpBrush.FillImage;
        hpBar.usePrecoloredSprite = InkUiKitAssets.BarHp != null;
        hpBar.Initialize(playerStats);
        _playerHPBar = hpBar;

        var hpLabel = CreateAlignedLabel(
            statusPanel.transform,
            "HpLabel",
            "血",
            new Vector2(0f, 1f),
            Vector2.zero,
            new Vector2(22f, 22f),
            ShuiMoPalette.Vermillion,
            TextAnchor.MiddleCenter,
            CombatUiFontProvider.FontSizeBody,
            UiFontRole.Calligraphy);
        hpLabel.raycastTarget = false;
        _hpLabelRect = hpLabel.rectTransform;

        var qiBrush = BrushBar.Create(
            statusPanel.transform,
            "StaminaBar",
            BrushBarVariant.Qi,
            new Vector2(198f, 22f),
            new Vector2(0f, 1f),
            Vector2.zero);
        _staminaBarRect = qiBrush.GetComponent<RectTransform>();
        var staminaBar = qiBrush.gameObject.AddComponent<StaminaBar>();
        staminaBar.staminaSlider = qiBrush.Slider;
        staminaBar.fillImage = qiBrush.FillImage;
        staminaBar.usePrecoloredSprite = InkUiKitAssets.BarQi != null;
        staminaBar.Initialize(playerStats);
        _staminaBar = staminaBar;

        var qiLabel = CreateAlignedLabel(
            statusPanel.transform,
            "StaminaLabel",
            "气",
            new Vector2(0f, 1f),
            Vector2.zero,
            new Vector2(22f, 22f),
            ShuiMoPalette.InkBlack,
            TextAnchor.MiddleCenter,
            CombatUiFontProvider.FontSizeBody,
            UiFontRole.Calligraphy);
        qiLabel.raycastTarget = false;
        _staminaLabelRect = qiLabel.rectTransform;

        // 2. 底部中间：朱砂等级方印 + 赭石经验毛笔条 + “修为”轻标签
        CreateExpBar(playerStats);

        // 3. 右上角：朱砂双竖印章暂停按钮 + 书法连击计数器
        CreatePauseButton();
        CreateComboCounter();

        // 4. 左下角：水墨虚拟摇杆（2.5..18.8, 68.1..94.8）
        _virtualJoystick = InkVirtualJoystick.Create(
            _canvas.transform,
            "VirtualJoystick",
            new Vector2(24f, 28f),
            144f);

        // 5. 右下角：3 枚水墨圆形技能按钮（82..98, 70..95）
        CreateSkillButtons();

        _playerHudInitialized = true;
        ApplyResponsiveLayout();
    }

    private void CreateAvatarCluster(Transform parent)
    {
        var avatarRoot = new GameObject("AvatarCluster");
        avatarRoot.transform.SetParent(parent, false);
        _avatarRect = avatarRoot.AddComponent<RectTransform>();

        // 朱砂方印底衬（严格对齐概念稿左上角朱砂方印头像 2.1..7.1, 3.7..14.1）
        var sealBg = avatarRoot.AddComponent<Image>();
        var sealSprite = InkUiArtFactory.CreateSealSprite(96, ShuiMoPalette.Vermillion);
        _ownedSprites.Add(sealSprite);
        sealBg.sprite = sealSprite;
        sealBg.color = Color.white;
        sealBg.preserveAspect = false;
        sealBg.raycastTarget = false;

        // 内嵌主角 Q 版水墨头像（宣纸小底衬 + 头像）
        var innerPaperGo = new GameObject("AvatarInnerPaper");
        innerPaperGo.transform.SetParent(avatarRoot.transform, false);
        var ipRt = innerPaperGo.AddComponent<RectTransform>();
        ipRt.anchorMin = new Vector2(0.14f, 0.14f);
        ipRt.anchorMax = new Vector2(0.86f, 0.86f);
        ipRt.offsetMin = Vector2.zero;
        ipRt.offsetMax = Vector2.zero;
        var ipImg = innerPaperGo.AddComponent<Image>();
        ipImg.color = new Color(ShuiMoPalette.RicePaper.r, ShuiMoPalette.RicePaper.g, ShuiMoPalette.RicePaper.b, 0.90f);
        ipImg.raycastTarget = false;

        var portraitGo = new GameObject("PlayerAvatar");
        portraitGo.transform.SetParent(avatarRoot.transform, false);
        var prt = portraitGo.AddComponent<RectTransform>();
        prt.anchorMin = new Vector2(0.14f, 0.14f);
        prt.anchorMax = new Vector2(0.86f, 0.86f);
        prt.offsetMin = Vector2.zero;
        prt.offsetMax = Vector2.zero;
        var portraitImg = portraitGo.AddComponent<Image>();
        portraitImg.sprite = InkUiKitAssets.PlayerAvatar;
        portraitImg.preserveAspect = true;
        portraitImg.color = Color.white;
        portraitImg.raycastTarget = false;
        portraitImg.enabled = portraitImg.sprite != null;
    }

    /// <summary>
    /// 创建右上角暂停印章按钮（1:1 还原概念稿朱砂方印内两道竖笔，坐标 92.7..98.2, 3.7..13.3）。
    /// </summary>
    private void CreatePauseButton()
    {
        var btnGo = new GameObject("BtnPause");
        btnGo.transform.SetParent(_canvas.transform, false);
        _pauseButtonRect = btnGo.AddComponent<RectTransform>();

        var bgImg = btnGo.AddComponent<Image>();
        var sealSprite = InkUiArtFactory.CreateSealSprite(96, ShuiMoPalette.Vermillion);
        _ownedSprites.Add(sealSprite);
        bgImg.sprite = sealSprite;
        bgImg.color = Color.white;
        bgImg.preserveAspect = false;

        var button = btnGo.AddComponent<Button>();
        button.targetGraphic = bgImg;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color32(0xF6, 0xEC, 0xE6, 0xFF);
        colors.pressedColor = new Color32(0xC2, 0xA8, 0xA0, 0xFF);
        colors.disabledColor = new Color32(0x8A, 0x85, 0x7E, 0xB8);
        colors.fadeDuration = 0.18f;
        button.colors = colors;
        button.onClick.AddListener(HandlePauseButtonClick);
        _pauseButton = button;

        // 印章内居中两道宣纸白竖笔（无西式圆框、无冗余文字撑宽）
        var iconGo = new GameObject("PauseIcon");
        iconGo.transform.SetParent(btnGo.transform, false);
        var iconRect = iconGo.AddComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0.24f, 0.22f);
        iconRect.anchorMax = new Vector2(0.76f, 0.78f);
        iconRect.offsetMin = Vector2.zero;
        iconRect.offsetMax = Vector2.zero;

        for (int b = 0; b < 2; b++)
        {
            var barGo = new GameObject(b == 0 ? "PauseBarL" : "PauseBarR");
            barGo.transform.SetParent(iconGo.transform, false);
            var brt = barGo.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(b == 0 ? 0.14f : 0.62f, 0.04f);
            brt.anchorMax = new Vector2(b == 0 ? 0.38f : 0.86f, 0.96f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            var barImg = barGo.AddComponent<Image>();
            barImg.color = ShuiMoPalette.RicePaper;
            barImg.raycastTarget = false;
        }
    }

    private void CreateSkillButtons()
    {
        var group = new GameObject("SkillButtonsGroup");
        group.transform.SetParent(_canvas.transform, false);
        _skillGroupRect = group.AddComponent<RectTransform>();

        // 3 枚技能墨圈严格位于 82..98, 70..95 范围内（153x135 逻辑盒）
        CreateSingleSkillCircle(
            group.transform,
            "BtnSkillSlash",
            "斩",
            InkUiKitAssets.SkillSlash,
            new Vector2(-6f, 18f),
            56f,
            18,
            0);

        CreateSingleSkillCircle(
            group.transform,
            "BtnSkillSwirl",
            "绝",
            InkUiKitAssets.SkillSwirl,
            new Vector2(-74f, 20f),
            48f,
            16,
            1);

        CreateSingleSkillCircle(
            group.transform,
            "BtnSkillDash",
            "闪",
            InkUiKitAssets.SkillDash,
            new Vector2(-12f, 82f),
            48f,
            16,
            2);
    }

    private void CreateSingleSkillCircle(
        Transform parent,
        string name,
        string caption,
        Sprite iconSprite,
        Vector2 posFromBottomRight,
        float diameter,
        int fontSize,
        int skillIndex)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = posFromBottomRight;
        rt.sizeDelta = new Vector2(diameter, diameter);

        var backing = go.AddComponent<Image>();
        var circleBg = InkUiArtFactory.CreateTalentNodeCircleSprite(
            96,
            new Color(ShuiMoPalette.RicePaper.r, ShuiMoPalette.RicePaper.g, ShuiMoPalette.RicePaper.b, 0.80f),
            ShuiMoPalette.InkDeep,
            filled: false,
            vermillionCue: false,
            selectedRing: false);
        _ownedSprites.Add(circleBg);
        backing.sprite = circleBg;
        backing.color = Color.white;

        if (iconSprite != null)
        {
            var iconGo = new GameObject("SkillIcon");
            iconGo.transform.SetParent(go.transform, false);
            var irt = iconGo.AddComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.10f, 0.10f);
            irt.anchorMax = new Vector2(0.90f, 0.90f);
            irt.offsetMin = Vector2.zero;
            irt.offsetMax = Vector2.zero;
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = iconSprite;
            iconImg.preserveAspect = true;
            iconImg.color = new Color(1f, 1f, 1f, 0.92f);
            iconImg.raycastTarget = false;
        }

        var label = CreateAlignedLabel(
            go.transform,
            "SkillLabel",
            caption,
            new Vector2(0.5f, 0f),
            new Vector2(0f, -14f),
            new Vector2(32f, 20f),
            ShuiMoPalette.InkBlack,
            TextAnchor.MiddleCenter,
            fontSize,
            UiFontRole.Calligraphy);
        label.raycastTarget = false;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = backing;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color32(0xF6, 0xF2, 0xEA, 0xFF);
        colors.pressedColor = new Color32(0xC6, 0xBE, 0xB0, 0xFF);
        colors.fadeDuration = 0.16f;
        btn.colors = colors;
        btn.onClick.AddListener(() =>
        {
            AudioManager.Instance?.PlaySFX("ui_click");
            OnSkillButtonClicked?.Invoke(skillIndex);
        });
    }

    private void HandlePauseButtonClick()
    {
        var runController = FindObjectOfType<BattleRunController>();
        if (runController != null && runController.State != BattleRunState.Running)
        {
            return;
        }

        var pauseMenu = PauseMenuUI.ActiveInstance ?? FindObjectOfType<PauseMenuUI>(true);
        if (pauseMenu == null)
        {
            return;
        }

        AudioManager.Instance?.PlaySFX("ui_click");
        pauseMenu.TogglePause();
    }

    private void CreateComboCounter()
    {
        var go = new GameObject("ComboCounter");
        go.transform.SetParent(_canvas.transform, false);
        _comboRect = go.AddComponent<RectTransform>();

        var txt = go.AddComponent<Text>();
        txt.text = "";
        CombatUiFontProvider.ApplyRole(txt, UiFontRole.Calligraphy, FontStyle.Bold);
        txt.fontSize = CombatUiFontProvider.FontSizeSubTitle;
        txt.color = ShuiMoPalette.InkBlack;
        txt.alignment = TextAnchor.UpperRight;
        txt.raycastTarget = false;

        var counter = go.AddComponent<ComboCounter>();
        counter.comboText = txt;
        _comboCounter = counter;
    }

    /// <summary>
    /// 创建底部修为与等级编组（等级朱砂小印 27.8..31.3, 88.9..95.6 + 赭石经验笔刷条 31.5..73.3, 90.7..94.1）。
    /// </summary>
    private void CreateExpBar(CharacterStats stats)
    {
        var panel = CreateTransparentGroup(_canvas.transform, "ExpPanel");
        _expPanelRect = panel.GetComponent<RectTransform>();

        var sealBadge = SealBadge.Create(
            panel.transform,
            "LevelSeal",
            $"{stats.level}级",
            SealShape.Square,
            new Vector2(34f, 36f),
            CombatUiFontProvider.FontSizeBody,
            solidFill: true,
            sealColor: ShuiMoPalette.Vermillion,
            fontRole: UiFontRole.BodyBold);
        _levelSealRect = sealBadge.GetComponent<RectTransform>();
        sealBadge.SealImage.preserveAspect = false;
        sealBadge.Label.gameObject.name = "LevelText";

        var expBrush = BrushBar.Create(
            panel.transform,
            "ExpBar",
            BrushBarVariant.Exp,
            new Vector2(400f, 18f),
            new Vector2(0f, 0f),
            Vector2.zero);
        if (expBrush.TrackImage != null)
        {
            expBrush.TrackImage.color = new Color(0.28f, 0.25f, 0.22f, 0.78f);
        }
        _expBarRect = expBrush.GetComponent<RectTransform>();

        var expLabel = CreateAlignedLabel(
            panel.transform,
            "ExpLabel",
            "修为",
            new Vector2(0f, 0f),
            Vector2.zero,
            new Vector2(42f, 22f),
            ShuiMoPalette.InkBlack,
            TextAnchor.MiddleLeft,
            CombatUiFontProvider.FontSizeBody,
            UiFontRole.Calligraphy);
        expLabel.raycastTarget = false;
        _expLabelRect = expLabel.rectTransform;

        var expBar = expBrush.gameObject.AddComponent<ExpBar>();
        expBar.expSlider = expBrush.Slider;
        expBar.fillImage = expBrush.FillImage;
        expBar.levelText = sealBadge.Label;
        expBar.Initialize(stats);
        _expBar = expBar;
    }

    private static GameObject CreateTransparentGroup(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return go;
    }

    private static Text CreateAlignedLabel(
        Transform parent,
        string name,
        string content,
        Vector2 anchorAndPivot,
        Vector2 position,
        Vector2 size,
        Color color,
        TextAnchor alignment,
        int fontSize,
        UiFontRole fontRole = UiFontRole.BodyBold)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = anchorAndPivot;
        rect.anchorMax = anchorAndPivot;
        rect.pivot = anchorAndPivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        var txt = go.AddComponent<Text>();
        txt.text = content;
        CombatUiFontProvider.ApplyRole(txt, fontRole, FontStyle.Bold);
        txt.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        txt.color = color;
        txt.alignment = alignment;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        return txt;
    }

    public void InitializeForBattle(CharacterStats playerStats, WaveSpawner waveSpawner)
    {
        if (playerStats == null)
        {
            throw new ArgumentNullException(nameof(playerStats));
        }

        if (waveSpawner == null)
        {
            throw new ArgumentNullException(nameof(waveSpawner));
        }

        InitializeForPlayer(playerStats);
        EnsureBattleViews();
        UnsubscribeSpawnerEvents();
        _waveSpawner = waveSpawner;
        _currentWaveIndex = waveSpawner.CurrentWaveIndex;
        _totalWaves = waveSpawner.TotalWaves;
        _aliveEnemies = waveSpawner.AliveEnemyCount;
        SubscribeSpawnerEvents();
        RenderWaveObjective();
        ApplyResponsiveLayout();
    }

    private void EnsureBattleViews()
    {
        if (_waveObjectiveView == null)
        {
            var waveScroll = ScrollPanel.Create(
                _canvas.transform,
                "WaveObjectiveView",
                ScrollPanelStyle.WaveFrame,
                new Vector2(256f, 52f));
            _waveObjectiveRect = waveScroll.GetComponent<RectTransform>();

            _waveObjectiveView = waveScroll.gameObject.AddComponent<WaveObjectiveView>();
            _waveObjectiveView.waveText = CreateBattleLabel(
                waveScroll.ContentRoot,
                "WaveText",
                new Vector2(0f, 9f),
                CombatUiFontProvider.FontSizeLabel,
                26f,
                UiFontRole.Calligraphy);
            _waveObjectiveView.aliveText = CreateBattleLabel(
                waveScroll.ContentRoot,
                "AliveText",
                new Vector2(0f, -12f),
                CombatUiFontProvider.FontSizeBody,
                24f,
                UiFontRole.Body);
        }

        if (_bossHpBar == null)
        {
            var bossPanel = ScrollPanel.Create(
                _canvas.transform,
                "BossHPBar",
                ScrollPanelStyle.WaveFrame,
                new Vector2(360f, 64f));
            _bossHpRect = bossPanel.GetComponent<RectTransform>();

            var bossBrush = BrushBar.Create(
                bossPanel.ContentRoot,
                "BossHealthSlider",
                BrushBarVariant.Boss,
                new Vector2(280f, 16f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -2f));
            var bossName = CreateBattleLabel(bossPanel.ContentRoot, "BossName", new Vector2(-72f, -14f), CombatUiFontProvider.FontSizeBody, 22f, UiFontRole.Calligraphy);
            bossName.rectTransform.sizeDelta = new Vector2(148f, 22f);
            bossName.alignment = TextAnchor.MiddleLeft;
            var phase = CreateBattleLabel(bossPanel.ContentRoot, "PhaseText", new Vector2(72f, -14f), CombatUiFontProvider.FontSizeBody, 22f, UiFontRole.BodyBold);
            phase.rectTransform.sizeDelta = new Vector2(132f, 22f);
            phase.alignment = TextAnchor.MiddleRight;

            _bossHpBar = bossPanel.gameObject.AddComponent<BossHPBar>();
            _bossHpBar.bossSlider = bossBrush.Slider;
            _bossHpBar.bossNameText = bossName;
            _bossHpBar.phaseText = phase;
            bossPanel.gameObject.SetActive(false);
        }
    }

    private void ApplyResponsiveLayout()
    {
        if (_canvasRect == null)
        {
            return;
        }

        var canvasSize = _canvasRect.rect.size;
        float cw = canvasSize.x > 1f ? canvasSize.x : InkUiLayout.ReferenceWidth;
        float ch = canvasSize.y > 1f ? canvasSize.y : InkUiLayout.ReferenceHeight;
        _lastCanvasSize = canvasSize;
        bool portrait = InkUiLayout.IsPortrait(_canvasRect);

        if (portrait)
        {
            // 540x960 竖屏自适应：保持 StatusPanel 左上角点锚 (0,1) 与 ExpPanel 底部居中锚 (0.5,0)
            SetTopLeftBox(_statusPanelRect, cw, ch, 2.0f, 1.8f, 59.0f, 8.6f);
            PlaceInSubBox(_avatarRect, 2.0f, 1.8f, 59.0f, 8.6f, 2.5f, 2.0f, 13.5f, 8.2f);
            PlaceInSubBox(_hpBarRect, 2.0f, 1.8f, 59.0f, 8.6f, 15.0f, 2.4f, 52.0f, 5.0f);
            PlaceInSubBox(_hpLabelRect, 2.0f, 1.8f, 59.0f, 8.6f, 53.0f, 2.2f, 58.0f, 5.2f);
            PlaceInSubBox(_staminaBarRect, 2.0f, 1.8f, 59.0f, 8.6f, 15.0f, 5.6f, 50.0f, 8.0f);
            PlaceInSubBox(_staminaLabelRect, 2.0f, 1.8f, 59.0f, 8.6f, 51.0f, 5.4f, 56.0f, 8.2f);

            InkUiLayout.ApplyScreenPercentRect(_pauseButtonRect, 86.0f, 2.0f, 97.0f, 8.2f);
            InkUiLayout.ApplyScreenPercentRect(_waveObjectiveRect, 24.0f, 9.6f, 76.0f, 16.0f);
            InkUiLayout.ApplyScreenPercentRect(_bossHpRect, 14.0f, 17.0f, 86.0f, 23.8f);
            InkUiLayout.ApplyScreenPercentRect(_comboRect, 68.0f, 9.5f, 97.0f, 15.0f);

            SetBottomCenterBox(_expPanelRect, cw, ch, 9.0f, 75.5f, 91.0f, 81.2f);
            PlaceInSubBox(_levelSealRect, 9.0f, 75.5f, 91.0f, 81.2f, 10.0f, 76.0f, 19.0f, 80.5f);
            PlaceInSubBox(_expBarRect, 9.0f, 75.5f, 91.0f, 81.2f, 20.5f, 77.2f, 78.0f, 79.6f);
            PlaceInSubBox(_expLabelRect, 9.0f, 75.5f, 91.0f, 81.2f, 79.5f, 76.5f, 90.0f, 80.5f);

            if (_virtualJoystick != null)
            {
                InkUiLayout.ApplyScreenPercentRect(_virtualJoystick.GetComponent<RectTransform>(), 4.0f, 82.5f, 30.0f, 97.5f);
            }

            if (_skillGroupRect != null)
            {
                InkUiLayout.ApplyScreenPercentRect(_skillGroupRect, 64.0f, 81.0f, 97.0f, 97.5f);
            }
        }
        else
        {
            // 16:9 横屏：严格 1:1 对齐 F:\ui-concepts\spec-1to1.md 第 2 节全部元素坐标
            // StatusPanel 紧贴左上状态区（2.0..32.5%, 3.5..14.5%），与波次卷轴（36.7..63.3%）零重叠
            SetTopLeftBox(_statusPanelRect, cw, ch, 2.0f, 3.5f, 32.5f, 14.5f);
            PlaceInSubBox(_avatarRect, 2.0f, 3.5f, 32.5f, 14.5f, 2.1f, 3.7f, 7.1f, 14.1f);
            PlaceInSubBox(_hpBarRect, 2.0f, 3.5f, 32.5f, 14.5f, 7.7f, 4.4f, 29.6f, 8.6f);
            PlaceInSubBox(_hpLabelRect, 2.0f, 3.5f, 32.5f, 14.5f, 29.8f, 4.0f, 32.2f, 8.8f);
            PlaceInSubBox(_staminaBarRect, 2.0f, 3.5f, 32.5f, 14.5f, 7.7f, 9.6f, 28.3f, 13.6f);
            PlaceInSubBox(_staminaLabelRect, 2.0f, 3.5f, 32.5f, 14.5f, 28.5f, 9.2f, 31.0f, 13.8f);

            InkUiLayout.ApplyScreenPercentRect(_waveObjectiveRect, 36.7f, 3.3f, 63.3f, 13.0f);
            // 额外首领卷轴在波次下方，不移动规范要求的 HUD 元素或盖住战场主体。
            InkUiLayout.ApplyScreenPercentRect(_bossHpRect, 31.5f, 14.5f, 68.5f, 25.0f);
            InkUiLayout.ApplyScreenPercentRect(_pauseButtonRect, 92.7f, 3.7f, 98.2f, 13.3f);
            InkUiLayout.ApplyScreenPercentRect(_comboRect, 82.0f, 14.6f, 98.2f, 23.0f);

            // ExpPanel 紧贴底部中央修为区（27.5..79.0%, 88.5..96.0%）
            SetBottomCenterBox(_expPanelRect, cw, ch, 27.5f, 88.5f, 79.0f, 96.0f);
            PlaceInSubBox(_levelSealRect, 27.5f, 88.5f, 79.0f, 96.0f, 27.8f, 88.9f, 31.3f, 95.6f);
            PlaceInSubBox(_expBarRect, 27.5f, 88.5f, 79.0f, 96.0f, 31.5f, 90.7f, 73.3f, 94.1f);
            PlaceInSubBox(_expLabelRect, 27.5f, 88.5f, 79.0f, 96.0f, 73.8f, 89.4f, 78.6f, 95.2f);

            if (_virtualJoystick != null)
            {
                InkUiLayout.ApplyScreenPercentRect(_virtualJoystick.GetComponent<RectTransform>(), 2.5f, 68.1f, 18.8f, 94.8f);
            }

            if (_skillGroupRect != null)
            {
                InkUiLayout.ApplyScreenPercentRect(_skillGroupRect, 82.0f, 70.0f, 98.0f, 95.0f);
            }
        }
    }

    private static void SetTopLeftBox(RectTransform rt, float cw, float ch, float x0Pct, float y0Pct, float x1Pct, float y1Pct)
    {
        if (rt == null) return;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(cw * x0Pct * 0.01f, -ch * y0Pct * 0.01f);
        rt.sizeDelta = new Vector2(cw * (x1Pct - x0Pct) * 0.01f, ch * (y1Pct - y0Pct) * 0.01f);
    }

    private static void SetBottomCenterBox(RectTransform rt, float cw, float ch, float x0Pct, float y0Pct, float x1Pct, float y1Pct)
    {
        if (rt == null) return;
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        float centerXPct = (x0Pct + x1Pct) * 0.5f;
        rt.anchoredPosition = new Vector2(cw * (centerXPct - 50f) * 0.01f, ch * (100f - y1Pct) * 0.01f);
        rt.sizeDelta = new Vector2(cw * (x1Pct - x0Pct) * 0.01f, ch * (y1Pct - y0Pct) * 0.01f);
    }

    private static void PlaceInSubBox(
        RectTransform rt,
        float px0, float py0, float px1, float py1,
        float x0, float y0, float x1, float y1)
    {
        if (rt == null) return;
        float pw = px1 - px0;
        float ph = py1 - py0;
        rt.anchorMin = new Vector2((x0 - px0) / pw, (py1 - y1) / ph);
        rt.anchorMax = new Vector2((x1 - px0) / pw, (py1 - y0) / ph);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static Text CreateBattleLabel(
        Transform parent,
        string name,
        Vector2 position,
        int fontSize,
        float height = 26f,
        UiFontRole role = UiFontRole.BodyBold)
    {
        var labelObject = new GameObject(name);
        labelObject.transform.SetParent(parent, false);
        var rect = labelObject.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(196f, height);

        var text = labelObject.AddComponent<Text>();
        CombatUiFontProvider.ApplyRole(text, role, FontStyle.Bold);
        text.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        text.color = ShuiMoPalette.InkBlack;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    private void SubscribeSpawnerEvents()
    {
        if (_spawnerEventsSubscribed || _waveSpawner == null)
        {
            return;
        }

        _waveSpawner.OnWaveStarted += HandleWaveStarted;
        _waveSpawner.OnAliveEnemyCountChanged += HandleAliveEnemyCountChanged;
        _waveSpawner.OnBossSpawned += HandleBossSpawned;
        _waveSpawner.OnBossRemoved += HandleBossRemoved;
        _waveSpawner.OnBellSoulSpawned += HandleBellSoulSpawned;
        _waveSpawner.OnBellSoulRemoved += HandleBellSoulRemoved;
        _spawnerEventsSubscribed = true;
    }

    private void UnsubscribeSpawnerEvents()
    {
        if (!_spawnerEventsSubscribed || _waveSpawner == null)
        {
            _spawnerEventsSubscribed = false;
            return;
        }

        _waveSpawner.OnWaveStarted -= HandleWaveStarted;
        _waveSpawner.OnAliveEnemyCountChanged -= HandleAliveEnemyCountChanged;
        _waveSpawner.OnBossSpawned -= HandleBossSpawned;
        _waveSpawner.OnBossRemoved -= HandleBossRemoved;
        _waveSpawner.OnBellSoulSpawned -= HandleBellSoulSpawned;
        _waveSpawner.OnBellSoulRemoved -= HandleBellSoulRemoved;
        _spawnerEventsSubscribed = false;
    }

    private void HandleWaveStarted(int zeroBasedWave, int totalWaves)
    {
        _currentWaveIndex = zeroBasedWave;
        _totalWaves = totalWaves;
        RenderWaveObjective();
    }

    private void HandleAliveEnemyCountChanged(int aliveEnemies)
    {
        _aliveEnemies = aliveEnemies;
        RenderWaveObjective();
    }

    private void HandleBossSpawned(Boss boss)
    {
        _bossHpBar?.BindBoss(boss);
        OnboardingHost.ExistingInstance?.Director.NotifyBossSpawned();
    }

    private void HandleBossRemoved(Boss boss)
    {
        if (_bossHpBar != null && ReferenceEquals(_bossHpBar.BoundBoss, boss))
        {
            _bossHpBar.UnbindBoss();
            OnboardingHost.ExistingInstance?.Director.NotifyBossRemoved();
        }
    }

    private void HandleBellSoulSpawned(BellSoul bell) => _bossHpBar?.BindBellSoul(bell);

    private void HandleBellSoulRemoved(BellSoul bell)
    {
        if (_bossHpBar != null && ReferenceEquals(_bossHpBar.BoundBellSoul, bell)) _bossHpBar.UnbindBoss();
    }

    private void RenderWaveObjective()
    {
        _waveObjectiveView?.Render(new WaveObjectiveState(
            _currentWaveIndex,
            _totalWaves,
            _aliveEnemies));
    }

    private void OnEnable()
    {
        SubscribeSpawnerEvents();
    }

    private void OnDisable()
    {
        UnsubscribeSpawnerEvents();
        _bossHpBar?.UnbindBoss();
    }

    private void OnDestroy()
    {
        UnsubscribeSpawnerEvents();
        _bossHpBar?.UnbindBoss();
        _waveSpawner = null;
        OnSkillButtonClicked = null;
        if (_pauseButton != null)
        {
            _pauseButton.onClick.RemoveListener(HandlePauseButtonClick);
            _pauseButton = null;
        }

        for (int i = 0; i < _ownedSprites.Count; i++)
        {
            var sprite = _ownedSprites[i];
            if (sprite != null)
            {
                if (sprite.texture != null) Destroy(sprite.texture);
                Destroy(sprite);
            }
        }
        _ownedSprites.Clear();

        if (_instance == this)
        {
            _instance = null;
        }
    }

    public void Show() => gameObject.SetActive(true);
    public void Hide() => gameObject.SetActive(false);
}
