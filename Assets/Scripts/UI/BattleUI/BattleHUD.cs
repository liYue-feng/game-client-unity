using System;
using System.Collections.Generic;
using Game.Gameplay;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 战斗 HUD 总控（方案甲 · 泼墨强对比，960x540 参考分辨率，支持横屏与 540x960 竖屏自适应）：
/// - 左上：Q 版主角墨圈头像（avatar-frame + player-avatar）+ 朱砂血条（bar-hp）+ 浓墨气条（bar-qi），透明分组不压画面；
/// - 中上：小横卷波次框（frame-wave）展示波次与余敌数；
/// - 右上：朱砂篆刻印章暂停按钮（BtnPause）+ 书法连击计数；
/// - 左下：可复用水墨虚拟摇杆（InkVirtualJoystick，joy-base + joy-knob）；
/// - 中下：朱砂等级方印（LevelSeal）+ “修为” + 赭石笔刷经验条（bar-exp）；
/// - 右下：3 枚水墨圆形技能/切流派预留按钮（斩 / 旋 / 闪，供玩法分支直接绑定 OnSkillButtonClicked）。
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

    /// <summary>右下角 3 枚技能按钮点击事件（0=刀光/斩，1=旋涡/旋，2=身法/闪），供玩法分支接入。</summary>
    public event Action<int> OnSkillButtonClicked;

    private Canvas _canvas;
    private RectTransform _canvasRect;
    private RectTransform _statusPanelRect;
    private RectTransform _expPanelRect;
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
    /// 为玩家初始化 HUD（960x540 参考分辨率，8px 网格对齐，全中文标签，无压条遮挡，全部字号 >= 16px）。
    /// </summary>
    public void InitializeForPlayer(CharacterStats playerStats)
    {
        if (_playerHudInitialized)
        {
            return;
        }

        // 1. 左上角：主角头像墨圈 + 血 / 气 毛笔条（干净通透宣纸微衬，不画厚重方框）
        var statusPanel = CreateSubtleBackdropPanel(_canvas.transform, "StatusPanel", new Vector2(276f, 76f), new Vector2(0f, 1f), new Vector2(12f, -12f));
        _statusPanelRect = statusPanel.GetComponent<RectTransform>();

        CreateAvatarCluster(statusPanel.transform);

        // 第一行：血（严格与 HPBar 分离不重叠）
        CreateAlignedLabel(
            statusPanel.transform,
            "HpLabel",
            "血",
            new Vector2(0f, 1f),
            new Vector2(74f, -10f),
            new Vector2(24f, 24f),
            ShuiMoPalette.Vermillion,
            TextAnchor.MiddleCenter,
            CombatUiFontProvider.FontSizeLabel,
            UiFontRole.Calligraphy);

        var hpBrush = BrushBar.Create(
            statusPanel.transform,
            "HPBar",
            BrushBarVariant.Hp,
            new Vector2(164f, 18f),
            new Vector2(0f, 1f),
            new Vector2(102f, -13f));
        var hpBar = hpBrush.gameObject.AddComponent<PlayerHPBar>();
        hpBar.hpSlider = hpBrush.Slider;
        hpBar.fillImage = hpBrush.FillImage;
        hpBar.usePrecoloredSprite = InkUiKitAssets.BarHp != null;
        hpBar.Initialize(playerStats);
        _playerHPBar = hpBar;

        // 第二行：气
        CreateAlignedLabel(
            statusPanel.transform,
            "StaminaLabel",
            "气",
            new Vector2(0f, 1f),
            new Vector2(74f, -42f),
            new Vector2(24f, 24f),
            ShuiMoPalette.InkDeep,
            TextAnchor.MiddleCenter,
            CombatUiFontProvider.FontSizeLabel,
            UiFontRole.Calligraphy);

        var qiBrush = BrushBar.Create(
            statusPanel.transform,
            "StaminaBar",
            BrushBarVariant.Qi,
            new Vector2(164f, 18f),
            new Vector2(0f, 1f),
            new Vector2(102f, -45f));
        var staminaBar = qiBrush.gameObject.AddComponent<StaminaBar>();
        staminaBar.staminaSlider = qiBrush.Slider;
        staminaBar.fillImage = qiBrush.FillImage;
        staminaBar.usePrecoloredSprite = InkUiKitAssets.BarQi != null;
        staminaBar.Initialize(playerStats);
        _staminaBar = staminaBar;

        // 2. 底部中间：朱砂等级方印 + 修为标签 + 赭石经验毛笔条
        CreateExpBar(playerStats);

        // 3. 右上角：朱砂印章暂停按钮 + 书法连击计数器
        CreatePauseButton();
        CreateComboCounter();

        // 4. 左下角：水墨虚拟摇杆
        _virtualJoystick = InkVirtualJoystick.Create(
            _canvas.transform,
            "VirtualJoystick",
            new Vector2(20f, 20f),
            104f);

        // 5. 右下角：3 枚水墨圆形技能/切流派按钮（预留点击接口）
        CreateSkillButtons();

        _playerHudInitialized = true;
        ApplyResponsiveLayout();
    }

    private void CreateAvatarCluster(Transform parent)
    {
        var avatarRoot = new GameObject("AvatarCluster");
        avatarRoot.transform.SetParent(parent, false);
        var rt = avatarRoot.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(6f, -6f);
        rt.sizeDelta = new Vector2(64f, 64f);
        var seal = avatarRoot.AddComponent<Image>();
        var sealSprite = InkUiArtFactory.CreateSealSprite(96, ShuiMoPalette.Vermillion);
        _ownedSprites.Add(sealSprite);
        seal.sprite = sealSprite;
        seal.raycastTarget = false;

        // 宣纸内底
        var portraitGo = new GameObject("PlayerAvatar");
        portraitGo.transform.SetParent(avatarRoot.transform, false);
        var prt = portraitGo.AddComponent<RectTransform>();
        prt.anchorMin = new Vector2(0.10f, 0.10f);
        prt.anchorMax = new Vector2(0.90f, 0.90f);
        prt.offsetMin = Vector2.zero;
        prt.offsetMax = Vector2.zero;
        var portraitImg = portraitGo.AddComponent<Image>();
        portraitImg.sprite = InkUiKitAssets.PlayerAvatar;
        portraitImg.preserveAspect = true;
        portraitImg.color = Color.white;
        portraitImg.raycastTarget = false;
        portraitImg.enabled = portraitImg.sprite != null;

        // 外圈墨笔圆框（avatar-frame）
        var frameGo = new GameObject("AvatarFrame");
        frameGo.transform.SetParent(avatarRoot.transform, false);
        var frt = frameGo.AddComponent<RectTransform>();
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = Vector2.zero;
        frt.offsetMax = Vector2.zero;
        var frameImg = frameGo.AddComponent<Image>();
        var kitFrame = InkUiKitAssets.AvatarFrame;
        if (kitFrame != null)
        {
            frameImg.sprite = kitFrame;
            frameImg.preserveAspect = true;
            frameImg.color = Color.white;
        }
        else
        {
            var fallback = InkUiArtFactory.CreateTalentNodeCircleSprite(
                96,
                new Color(ShuiMoPalette.RicePaper.r, ShuiMoPalette.RicePaper.g, ShuiMoPalette.RicePaper.b, 0.2f),
                ShuiMoPalette.InkDeep,
                filled: false,
                vermillionCue: false,
                selectedRing: false);
            _ownedSprites.Add(fallback);
            frameImg.sprite = fallback;
        }
        frameImg.raycastTarget = false;
    }

    /// <summary>
    /// 创建右上角触控暂停按钮（朱砂篆刻印章质感 + 毛笔双竖图标 + “暂停” 20px）。
    /// </summary>
    private void CreatePauseButton()
    {
        var btnGo = new GameObject("BtnPause");
        btnGo.transform.SetParent(_canvas.transform, false);
        _pauseButtonRect = btnGo.AddComponent<RectTransform>();
        _pauseButtonRect.anchorMin = new Vector2(1f, 1f);
        _pauseButtonRect.anchorMax = new Vector2(1f, 1f);
        _pauseButtonRect.pivot = new Vector2(1f, 1f);
        _pauseButtonRect.anchoredPosition = new Vector2(-14f, -14f);
        _pauseButtonRect.sizeDelta = new Vector2(92f, 44f);

        var bgImg = btnGo.AddComponent<Image>();
        var sealSprite = InkUiArtFactory.CreateSealSprite(96, ShuiMoPalette.Vermillion);
        _ownedSprites.Add(sealSprite);
        bgImg.sprite = sealSprite;
        bgImg.color = Color.white;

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

        var iconGo = new GameObject("PauseIcon");
        iconGo.transform.SetParent(btnGo.transform, false);
        var iconRect = iconGo.AddComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(12f, 0f);
        iconRect.sizeDelta = new Vector2(14f, 16f);

        // 两道清晰的宣纸白双竖，确保在朱砂印章底上高对比可读
        for (int b = 0; b < 2; b++)
        {
            var barGo = new GameObject(b == 0 ? "PauseBarL" : "PauseBarR");
            barGo.transform.SetParent(iconGo.transform, false);
            var brt = barGo.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(b == 0 ? 0.14f : 0.62f, 0.08f);
            brt.anchorMax = new Vector2(b == 0 ? 0.38f : 0.86f, 0.92f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            var barImg = barGo.AddComponent<Image>();
            barImg.color = ShuiMoPalette.RicePaper;
            barImg.raycastTarget = false;
        }

        var label = CreateAlignedLabel(
            btnGo.transform,
            "PauseLabel",
            "暂停",
            new Vector2(1f, 0.5f),
            new Vector2(-10f, 0f),
            new Vector2(52f, 28f),
            ShuiMoPalette.RicePaper,
            TextAnchor.MiddleCenter,
            CombatUiFontProvider.FontSizeLabel,
            UiFontRole.Calligraphy);
        label.raycastTarget = false;
    }

    private void CreateSkillButtons()
    {
        var group = new GameObject("SkillButtonsGroup");
        group.transform.SetParent(_canvas.transform, false);
        _skillGroupRect = group.AddComponent<RectTransform>();
        _skillGroupRect.anchorMin = new Vector2(1f, 0f);
        _skillGroupRect.anchorMax = new Vector2(1f, 0f);
        _skillGroupRect.pivot = new Vector2(1f, 0f);
        _skillGroupRect.anchoredPosition = new Vector2(-16f, 16f);
        _skillGroupRect.sizeDelta = new Vector2(152f, 128f);

        // 主斩击大圆（右下角最大热区）
        CreateSingleSkillCircle(
            group.transform,
            "BtnSkillSlash",
            "斩",
            InkUiKitAssets.SkillSlash,
            new Vector2(-4f, 4f),
            64f,
            20,
            0);

        // 旋涡技能圆（主圆左侧）
        CreateSingleSkillCircle(
            group.transform,
            "BtnSkillSwirl",
            "绝",
            InkUiKitAssets.SkillSwirl,
            new Vector2(-78f, 10f),
            54f,
            18,
            1);

        // 身法/切流派圆（主圆上方）
        CreateSingleSkillCircle(
            group.transform,
            "BtnSkillDash",
            "闪",
            InkUiKitAssets.SkillDash,
            new Vector2(-12f, 76f),
            54f,
            18,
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

        // 柔和宣纸圆形底衬，确保水墨技能图案在深色山石前依然醒目
        var backing = go.AddComponent<Image>();
        var circleBg = InkUiArtFactory.CreateTalentNodeCircleSprite(
            96,
            new Color(ShuiMoPalette.RicePaper.r, ShuiMoPalette.RicePaper.g, ShuiMoPalette.RicePaper.b, 0.84f),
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
            irt.anchorMin = new Vector2(0.08f, 0.08f);
            irt.anchorMax = new Vector2(0.92f, 0.92f);
            irt.offsetMin = Vector2.zero;
            irt.offsetMax = Vector2.zero;
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = iconSprite;
            iconImg.preserveAspect = true;
            iconImg.color = new Color(1f, 1f, 1f, 0.92f);
            iconImg.raycastTarget = false;
        }

        // 技能圆正下方清晰小字标识（与墨圈底边留出间距不压圈，>=16px）
        var label = CreateAlignedLabel(
            go.transform,
            "SkillLabel",
            caption,
            new Vector2(0.5f, 0f),
            new Vector2(0f, -14f),
            new Vector2(36f, 22f),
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
        _comboRect.anchorMin = new Vector2(1f, 1f);
        _comboRect.anchorMax = new Vector2(1f, 1f);
        _comboRect.pivot = new Vector2(1f, 1f);
        _comboRect.anchoredPosition = new Vector2(-16f, -66f);
        _comboRect.sizeDelta = new Vector2(160f, 48f);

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
    /// 创建底部修为与等级编组（左侧等级朱砂方印 16px + “修为” 20px + 赭石毛笔笔刷经验条）。
    /// </summary>
    private void CreateExpBar(CharacterStats stats)
    {
        var panel = CreateSubtleBackdropPanel(_canvas.transform, "ExpPanel", new Vector2(360f, 52f), new Vector2(0.5f, 0f), new Vector2(0f, 12f));
        _expPanelRect = panel.GetComponent<RectTransform>();

        var sealBadge = SealBadge.Create(
            panel.transform,
            "LevelSeal",
            $"{stats.level}级",
            SealShape.Square,
            new Vector2(40f, 40f),
            CombatUiFontProvider.FontSizeBody,
            solidFill: true,
            sealColor: ShuiMoPalette.Vermillion,
            fontRole: UiFontRole.BodyBold);
        var sealRect = sealBadge.GetComponent<RectTransform>();
        sealRect.anchorMin = new Vector2(0f, 0.5f);
        sealRect.anchorMax = new Vector2(0f, 0.5f);
        sealRect.pivot = new Vector2(0f, 0.5f);
        sealRect.anchoredPosition = new Vector2(8f, 0f);
        sealBadge.Label.gameObject.name = "LevelText";

        CreateAlignedLabel(
            panel.transform,
            "ExpLabel",
            "修为",
            new Vector2(0f, 0.5f),
            new Vector2(54f, 0f),
            new Vector2(46f, 28f),
            ShuiMoPalette.InkBlack,
            TextAnchor.MiddleLeft,
            CombatUiFontProvider.FontSizeLabel,
            UiFontRole.Calligraphy);

        var expBrush = BrushBar.Create(
            panel.transform,
            "ExpBar",
            BrushBarVariant.Exp,
            new Vector2(246f, 16f),
            new Vector2(0f, 0.5f),
            new Vector2(104f, 0f));

        var expBar = expBrush.gameObject.AddComponent<ExpBar>();
        expBar.expSlider = expBrush.Slider;
        expBar.fillImage = expBrush.FillImage;
        expBar.levelText = sealBadge.Label;
        expBar.Initialize(stats);
        _expBar = expBar;
    }

    private static GameObject CreateSubtleBackdropPanel(
        Transform parent,
        string name,
        Vector2 size,
        Vector2 anchorAndPivot,
        Vector2 anchoredPosition)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorAndPivot;
        rt.anchorMax = anchorAndPivot;
        rt.pivot = anchorAndPivot;
        rt.anchoredPosition = anchoredPosition;
        rt.sizeDelta = size;

        // 极轻暖宣半透明衬底（不遮挡水墨山水背景，同时确保血气条与文字清晰可读）
        var bg = go.AddComponent<Image>();
        bg.color = new Color(
            ShuiMoPalette.RicePaper.r,
            ShuiMoPalette.RicePaper.g,
            ShuiMoPalette.RicePaper.b,
            0.52f);
        bg.raycastTarget = false;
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
                new Vector2(248f, 68f));
            _waveObjectiveRect = waveScroll.GetComponent<RectTransform>();
            _waveObjectiveRect.anchorMin = new Vector2(0.5f, 1f);
            _waveObjectiveRect.anchorMax = new Vector2(0.5f, 1f);
            _waveObjectiveRect.pivot = new Vector2(0.5f, 1f);
            _waveObjectiveRect.anchoredPosition = new Vector2(0f, -8f);

            _waveObjectiveView = waveScroll.gameObject.AddComponent<WaveObjectiveView>();
            _waveObjectiveView.waveText = CreateBattleLabel(
                waveScroll.ContentRoot,
                "WaveText",
                new Vector2(0f, 10f),
                CombatUiFontProvider.FontSizeLabel,
                26f,
                UiFontRole.Calligraphy);
            _waveObjectiveView.aliveText = CreateBattleLabel(
                waveScroll.ContentRoot,
                "AliveText",
                new Vector2(0f, -14f),
                CombatUiFontProvider.FontSizeBody,
                22f,
                UiFontRole.Body);
        }

        if (_bossHpBar == null)
        {
            var bossPanel = ScrollPanel.Create(
                _canvas.transform,
                "BossHPBar",
                ScrollPanelStyle.WaveFrame,
                new Vector2(368f, 72f));
            _bossHpRect = bossPanel.GetComponent<RectTransform>();
            _bossHpRect.anchorMin = new Vector2(0.5f, 1f);
            _bossHpRect.anchorMax = new Vector2(0.5f, 1f);
            _bossHpRect.pivot = new Vector2(0.5f, 1f);
            _bossHpRect.anchoredPosition = new Vector2(0f, -96f);

            var bossBrush = BrushBar.Create(
                bossPanel.ContentRoot,
                "BossHealthSlider",
                BrushBarVariant.Boss,
                new Vector2(288f, 16f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -4f));
            var bossName = CreateBattleLabel(bossPanel.ContentRoot, "BossName", new Vector2(-72f, -16f), CombatUiFontProvider.FontSizeBody, 22f, UiFontRole.Calligraphy);
            bossName.rectTransform.sizeDelta = new Vector2(148f, 22f);
            bossName.alignment = TextAnchor.MiddleLeft;
            var phase = CreateBattleLabel(bossPanel.ContentRoot, "PhaseText", new Vector2(72f, -16f), CombatUiFontProvider.FontSizeBody, 22f, UiFontRole.BodyBold);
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

        _lastCanvasSize = _canvasRect.rect.size;
        bool portrait = InkUiLayout.IsPortrait(_canvasRect);

        if (portrait)
        {
            // 540x960 竖屏：顶部状态与暂停分列左右，波次横卷退至次行避免窄屏重叠；底部经验条抬升至摇杆/技能之上
            if (_statusPanelRect != null)
            {
                _statusPanelRect.anchoredPosition = new Vector2(10f, -12f);
                _statusPanelRect.sizeDelta = new Vector2(276f, 76f);
                PlaceChild(_statusPanelRect, "AvatarCluster", 6f, -6f, 64f, 64f);
                PlaceChild(_statusPanelRect, "HPBar", 102f, -13f, 164f, 18f);
                PlaceChild(_statusPanelRect, "StaminaBar", 102f, -45f, 164f, 18f);
                PlaceChild(_statusPanelRect, "HpLabel", 74f, -10f, 24f, 24f);
                PlaceChild(_statusPanelRect, "StaminaLabel", 74f, -42f, 24f, 24f);
            }

            if (_pauseButtonRect != null)
            {
                _pauseButtonRect.anchoredPosition = new Vector2(-10f, -14f);
            }

            if (_waveObjectiveRect != null)
            {
                _waveObjectiveRect.anchoredPosition = new Vector2(0f, -94f);
                _waveObjectiveRect.sizeDelta = new Vector2(264f, 68f);
            }

            if (_bossHpRect != null)
            {
                _bossHpRect.anchoredPosition = new Vector2(0f, -166f);
            }

            if (_comboRect != null)
            {
                _comboRect.anchoredPosition = new Vector2(-12f, -68f);
            }

            if (_expPanelRect != null)
            {
                _expPanelRect.anchoredPosition = new Vector2(0f, 152f);
                _expPanelRect.sizeDelta = new Vector2(360f, 52f);
                PlaceChild(_expPanelRect, "LevelSeal", 8f, 0f, 40f, 40f);
                PlaceChild(_expPanelRect, "ExpLabel", 54f, 0f, 46f, 28f);
                PlaceChild(_expPanelRect, "ExpBar", 104f, 0f, 246f, 16f);
            }

            if (_virtualJoystick != null)
            {
                var jrt = _virtualJoystick.GetComponent<RectTransform>();
                jrt.anchoredPosition = new Vector2(20f, 24f);
                ResizeJoystick(jrt, 104f);
            }

            if (_skillGroupRect != null)
            {
                _skillGroupRect.anchoredPosition = new Vector2(-16f, 34f);
            }
        }
        else
        {
            // 960x540 横屏标准排布（方案甲概念图）
            var w = _lastCanvasSize.x / 960f;
            var h = _lastCanvasSize.y / 540f;
            if (_statusPanelRect != null)
            {
                _statusPanelRect.anchoredPosition = new Vector2(20f * w, -20f * h);
                _statusPanelRect.sizeDelta = new Vector2(266f * w, 57f * h);
                PlaceChild(_statusPanelRect, "AvatarCluster", 0f, 0f, 48f * w, 56f * h);
                PlaceChild(_statusPanelRect, "HPBar", 54f * w, -4f * h, 210f * w, 23f * h);
                PlaceChild(_statusPanelRect, "StaminaBar", 54f * w, -32f * h, 198f * w, 22f * h);
                PlaceChild(_statusPanelRect, "HpLabel", 100f * w, 20f * h, 24f, 24f);
                PlaceChild(_statusPanelRect, "StaminaLabel", 100f * w, -25f * h, 24f, 10f * h);
            }

            if (_pauseButtonRect != null)
            {
                _pauseButtonRect.anchoredPosition = new Vector2(-14f, -14f);
            }

            if (_waveObjectiveRect != null)
            {
                _waveObjectiveRect.anchoredPosition = new Vector2(0f, -18f * h);
                _waveObjectiveRect.sizeDelta = new Vector2(255f * w, 52f * h);
            }

            if (_bossHpRect != null)
            {
                _bossHpRect.anchoredPosition = new Vector2(0f, -96f);
            }

            if (_comboRect != null)
            {
                _comboRect.anchoredPosition = new Vector2(-16f, -66f);
            }

            if (_expPanelRect != null)
            {
                _expPanelRect.anchoredPosition = new Vector2(5f * w, 19f * h);
                _expPanelRect.sizeDelta = new Vector2(438f * w, 44f * h);
                PlaceChild(_expPanelRect, "LevelSeal", w, 0f, 34f * w, 36f * h);
                PlaceChild(_expPanelRect, "ExpLabel", 43f * w, 20f * h, 46f, 20f);
                PlaceChild(_expPanelRect, "ExpBar", 37f * w, 0f, 401f * w, 19f * h);
            }

            if (_virtualJoystick != null)
            {
                var jrt = _virtualJoystick.GetComponent<RectTransform>();
                jrt.anchoredPosition = new Vector2(24f * w, 28f * h);
                ResizeJoystick(jrt, 144f * h);
            }

            if (_skillGroupRect != null)
            {
                _skillGroupRect.anchoredPosition = new Vector2(-16f, 28f);
            }
        }
    }

    private static void PlaceChild(RectTransform parent, string name, float x, float y, float width, float height)
    {
        if (parent.Find(name) is not RectTransform rect) return;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void ResizeJoystick(RectTransform joystick, float diameter)
    {
        joystick.sizeDelta = Vector2.one * diameter;
        if (joystick.Find("JoystickKnob") is RectTransform knob)
            knob.sizeDelta = Vector2.one * (diameter * InkVirtualJoystick.DefaultKnobRatio);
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
    }

    private void HandleBossRemoved(Boss boss)
    {
        if (_bossHpBar != null && ReferenceEquals(_bossHpBar.BoundBoss, boss))
        {
            _bossHpBar.UnbindBoss();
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
