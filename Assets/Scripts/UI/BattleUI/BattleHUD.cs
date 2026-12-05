using System.Collections.Generic;
using Game.Gameplay;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 战斗 HUD 总控（960x540 参考分辨率，严格遵守 docs/art-direction.md 第 3/6 节）：
/// - 8px 网格对齐、中文统一（血/气/修为/级）、标签不压条、全部文字 >= 16px；
/// - 血/气/经验条采用毛笔笔刷质感；
/// - 底部等级以朱砂方印与修为条编组对齐；
/// - 右上角提供移动端触控暂停按钮。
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

    private Canvas _canvas;
    private PlayerHPBar _playerHPBar;
    private StaminaBar _staminaBar;
    private ComboCounter _comboCounter;
    private ExpBar _expBar;
    private Button _pauseButton;
    private WaveSpawner _waveSpawner;
    private WaveObjectiveView _waveObjectiveView;
    private BossHPBar _bossHpBar;
    private bool _playerHudInitialized;
    private bool _spawnerEventsSubscribed;
    private int _currentWaveIndex;
    private int _totalWaves;
    private int _aliveEnemies;
    private readonly List<Sprite> _ownedSprites = new List<Sprite>();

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

        if (GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }
    }

    private GameObject CreateInkPanelObject(Transform parent, string name, int width, int height, Vector2 position)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchoredPosition = position;
        var inkPanel = go.AddComponent<InkPanel>();
        inkPanel.Configure(width, height);
        return go;
    }

    /// <summary>
    /// 创建毛笔笔刷质感进度条（非纯色矩形，带手绘槽底与飞白笔刷填充）。
    /// </summary>
    private (Slider slider, Image fillImg) CreateInkBrushSlider(
        Transform parent,
        string name,
        Vector2 size,
        Vector2 anchorMinMaxPivot,
        Vector2 position,
        Color fillColor)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = anchorMinMaxPivot;
        rect.anchorMax = anchorMinMaxPivot;
        rect.pivot = anchorMinMaxPivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        var slider = go.AddComponent<Slider>();
        slider.interactable = false;

        // 槽底
        var bgGo = new GameObject("Background");
        bgGo.transform.SetParent(go.transform, false);
        var bgImg = bgGo.AddComponent<Image>();
        var trackSprite = InkUiArtFactory.CreateInkBarTrackSprite((int)size.x, (int)size.y);
        _ownedSprites.Add(trackSprite);
        bgImg.sprite = trackSprite;
        bgImg.color = Color.white;
        var bgRect = bgGo.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        // 填充区域
        var fillAreaGo = new GameObject("Fill Area");
        fillAreaGo.transform.SetParent(go.transform, false);
        var fillAreaRect = fillAreaGo.AddComponent<RectTransform>();
        fillAreaRect.anchorMin = Vector2.zero;
        fillAreaRect.anchorMax = Vector2.one;
        fillAreaRect.offsetMin = new Vector2(3f, 2f);
        fillAreaRect.offsetMax = new Vector2(-3f, -2f);

        // 毛笔笔刷填充
        var fillGo = new GameObject("Fill");
        fillGo.transform.SetParent(fillAreaGo.transform, false);
        var fillImg = fillGo.AddComponent<Image>();
        var fillSprite = InkUiArtFactory.CreateInkBrushBarFillSprite(
            Mathf.Max(32, (int)size.x - 6),
            Mathf.Max(10, (int)size.y - 4));
        _ownedSprites.Add(fillSprite);
        fillImg.sprite = fillSprite;
        fillImg.color = fillColor;
        var fillRect = fillGo.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(0f, 1f);
        fillRect.pivot = new Vector2(0f, 0.5f);
        fillRect.sizeDelta = Vector2.zero;

        slider.fillRect = fillRect;
        return (slider, fillImg);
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

        // 左上角：血 / 气 状态面板（264 x 72，左上锚点 (16, -16)）
        var statusPanel = CreateInkPanelObject(_canvas.transform, "StatusPanel", 264, 72, new Vector2(16f, -16f));
        var statusRect = statusPanel.GetComponent<RectTransform>();
        statusRect.anchorMin = new Vector2(0f, 1f);
        statusRect.anchorMax = new Vector2(0f, 1f);
        statusRect.pivot = new Vector2(0f, 1f);

        // 第一行：血（标签 x=12 宽 28，血条 x=48，严格不重叠）
        CreateAlignedLabel(
            statusPanel.transform,
            "HpLabel",
            "血",
            new Vector2(0f, 1f),
            new Vector2(12f, -8f),
            new Vector2(28f, 26f),
            ShuiMoPalette.Vermillion,
            TextAnchor.MiddleCenter,
            CombatUiFontProvider.FontSizeLabel);

        var (hpSlider, hpFillImg) = CreateInkBrushSlider(
            statusPanel.transform,
            "HPBar",
            new Vector2(200f, 16f),
            new Vector2(0f, 1f),
            new Vector2(48f, -13f),
            ShuiMoPalette.Vermillion);
        var hpBar = hpSlider.gameObject.AddComponent<PlayerHPBar>();
        hpBar.hpSlider = hpSlider;
        hpBar.fillImage = hpFillImg;
        hpBar.Initialize(playerStats);
        _playerHPBar = hpBar;

        // 第二行：气
        CreateAlignedLabel(
            statusPanel.transform,
            "StaminaLabel",
            "气",
            new Vector2(0f, 1f),
            new Vector2(12f, -38f),
            new Vector2(28f, 26f),
            ShuiMoPalette.FlowerBlue,
            TextAnchor.MiddleCenter,
            CombatUiFontProvider.FontSizeLabel);

        var (staminaSlider, staminaFillImg) = CreateInkBrushSlider(
            statusPanel.transform,
            "StaminaBar",
            new Vector2(200f, 16f),
            new Vector2(0f, 1f),
            new Vector2(48f, -43f),
            ShuiMoPalette.FlowerBlue);
        var staminaBar = staminaSlider.gameObject.AddComponent<StaminaBar>();
        staminaBar.staminaSlider = staminaSlider;
        staminaBar.fillImage = staminaFillImg;
        staminaBar.Initialize(playerStats);
        _staminaBar = staminaBar;

        // 底部：等级印章 + 修为标签 + 经验条编组
        CreateExpBar(playerStats);

        // 右上角：移动端触控暂停按钮 + 连击计数器
        CreatePauseButton();
        CreateComboCounter();

        _playerHudInitialized = true;
    }

    /// <summary>
    /// 创建右上角触控暂停按钮（旧纸不规则墨框 + 手绘毛笔双竖图标 + 中文标签 20px）。
    /// </summary>
    private void CreatePauseButton()
    {
        var btnGo = CreateInkPanelObject(_canvas.transform, "BtnPause", 96, 44, new Vector2(-16f, -16f));
        var rt = btnGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);

        var button = btnGo.AddComponent<Button>();
        button.targetGraphic = btnGo.GetComponent<RawImage>();
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color32(0xF2, 0xEC, 0xE0, 0xFF);
        colors.pressedColor = new Color32(0xC9, 0xC3, 0xB8, 0xFF);
        colors.disabledColor = new Color32(0x8A, 0x85, 0x7E, 0xB8);
        colors.fadeDuration = 0.18f;
        button.colors = colors;
        button.onClick.AddListener(HandlePauseButtonClick);
        _pauseButton = button;

        // 毛笔双竖暂停图标
        var iconGo = new GameObject("PauseIcon");
        iconGo.transform.SetParent(btnGo.transform, false);
        var iconRect = iconGo.AddComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = new Vector2(10f, 0f);
        iconRect.sizeDelta = new Vector2(20f, 20f);
        var iconImg = iconGo.AddComponent<Image>();
        var pauseSprite = InkUiArtFactory.CreateInkPauseIconSprite(64);
        _ownedSprites.Add(pauseSprite);
        iconImg.sprite = pauseSprite;
        iconImg.raycastTarget = false;

        // “暂停”中文标签（20px Bold）
        var label = CreateAlignedLabel(
            btnGo.transform,
            "PauseLabel",
            "暂停",
            new Vector2(1f, 0.5f),
            new Vector2(-10f, 0f),
            new Vector2(52f, 28f),
            ShuiMoPalette.InkBlack,
            TextAnchor.MiddleCenter,
            CombatUiFontProvider.FontSizeLabel);
        label.raycastTarget = false;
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

    /// <summary>
    /// 创建水墨风格连击计数器（位于右上角暂停按钮下方）。
    /// </summary>
    private void CreateComboCounter()
    {
        var go = new GameObject("ComboCounter");
        go.transform.SetParent(_canvas.transform, false);
        var rect = go.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-16f, -68f);
        rect.sizeDelta = new Vector2(160f, 48f);

        var txt = go.AddComponent<Text>();
        txt.text = "";
        CombatUiFontProvider.Apply(txt, UiFontWeight.Bold, FontStyle.Bold);
        txt.fontSize = CombatUiFontProvider.FontSizeSubTitle;
        txt.color = ShuiMoPalette.InkBlack;
        txt.alignment = TextAnchor.UpperRight;
        txt.raycastTarget = false;

        var counter = go.AddComponent<ComboCounter>();
        counter.comboText = txt;
        _comboCounter = counter;
    }

    /// <summary>
    /// 创建底部修为与等级编组（左侧等级朱砂方印 16px + “修为”20px + 毛笔笔刷经验条）。
    /// </summary>
    private void CreateExpBar(CharacterStats stats)
    {
        var panel = CreateInkPanelObject(_canvas.transform, "ExpPanel", 408, 56, new Vector2(0f, 16f));
        var panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0f);
        panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);

        var sealGo = new GameObject("LevelSeal");
        sealGo.transform.SetParent(panel.transform, false);
        var sealRect = sealGo.AddComponent<RectTransform>();
        sealRect.anchorMin = new Vector2(0f, 0.5f);
        sealRect.anchorMax = new Vector2(0f, 0.5f);
        sealRect.pivot = new Vector2(0f, 0.5f);
        sealRect.anchoredPosition = new Vector2(12f, 0f);
        sealRect.sizeDelta = new Vector2(40f, 40f);
        var sealImg = sealGo.AddComponent<Image>();
        var sealSprite = InkUiArtFactory.CreateSealSprite(80, ShuiMoPalette.Vermillion);
        _ownedSprites.Add(sealSprite);
        sealImg.sprite = sealSprite;

        var levelText = CreateAlignedLabel(
            sealGo.transform,
            "LevelText",
            $"{stats.level}级",
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(38f, 28f),
            ShuiMoPalette.RicePaper,
            TextAnchor.MiddleCenter,
            CombatUiFontProvider.FontSizeBody);

        CreateAlignedLabel(
            panel.transform,
            "ExpLabel",
            "修为",
            new Vector2(0f, 0.5f),
            new Vector2(60f, 0f),
            new Vector2(48f, 28f),
            ShuiMoPalette.InkBlack,
            TextAnchor.MiddleLeft,
            CombatUiFontProvider.FontSizeLabel);

        var (expSlider, expFillImg) = CreateInkBrushSlider(
            panel.transform,
            "ExpBar",
            new Vector2(280f, 16f),
            new Vector2(0f, 0.5f),
            new Vector2(112f, 0f),
            ShuiMoPalette.BurntSienna);

        var expBar = expSlider.gameObject.AddComponent<ExpBar>();
        expBar.expSlider = expSlider;
        expBar.fillImage = expFillImg;
        expBar.levelText = levelText;
        expBar.Initialize(stats);
        _expBar = expBar;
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
        int fontSize)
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
        CombatUiFontProvider.Apply(txt, UiFontWeight.Bold, FontStyle.Bold);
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
            throw new System.ArgumentNullException(nameof(playerStats));
        }

        if (waveSpawner == null)
        {
            throw new System.ArgumentNullException(nameof(waveSpawner));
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
    }

    private void EnsureBattleViews()
    {
        if (_waveObjectiveView == null)
        {
            var objectiveObject = new GameObject("WaveObjectiveView");
            objectiveObject.transform.SetParent(_canvas.transform, false);
            var rect = objectiveObject.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -12f);
            rect.sizeDelta = new Vector2(224f, 60f);

            _waveObjectiveView = objectiveObject.AddComponent<WaveObjectiveView>();
            _waveObjectiveView.waveText = CreateBattleLabel(
                objectiveObject.transform,
                "WaveText",
                new Vector2(0f, 0f),
                CombatUiFontProvider.FontSizeLabel,
                34f);
            _waveObjectiveView.aliveText = CreateBattleLabel(
                objectiveObject.transform,
                "AliveText",
                new Vector2(0f, -34f),
                CombatUiFontProvider.FontSizeBody,
                26f);
        }

        if (_bossHpBar == null)
        {
            var panel = CreateInkPanelObject(_canvas.transform, "BossHPBar", 368, 64, new Vector2(0f, -76f));
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 1f);
            panelRect.anchorMax = new Vector2(0.5f, 1f);
            panelRect.pivot = new Vector2(0.5f, 1f);

            var sliderParts = CreateInkBrushSlider(
                panel.transform,
                "BossHealthSlider",
                new Vector2(328f, 16f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -12f),
                ShuiMoPalette.Vermillion);
            var bossName = CreateBattleLabel(panel.transform, "BossName", new Vector2(-84f, -34f), CombatUiFontProvider.FontSizeBody, 24f);
            bossName.rectTransform.sizeDelta = new Vector2(160f, 24f);
            bossName.alignment = TextAnchor.MiddleLeft;
            var phase = CreateBattleLabel(panel.transform, "PhaseText", new Vector2(84f, -34f), CombatUiFontProvider.FontSizeBody, 24f);
            phase.rectTransform.sizeDelta = new Vector2(160f, 24f);
            phase.alignment = TextAnchor.MiddleRight;

            _bossHpBar = panel.AddComponent<BossHPBar>();
            _bossHpBar.bossSlider = sliderParts.slider;
            _bossHpBar.bossNameText = bossName;
            _bossHpBar.phaseText = phase;
            panel.SetActive(false);
        }
    }

    private static Text CreateBattleLabel(
        Transform parent,
        string name,
        Vector2 position,
        int fontSize,
        float height = 28f)
    {
        var labelObject = new GameObject(name);
        labelObject.transform.SetParent(parent, false);
        var rect = labelObject.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(200f, height);

        var text = labelObject.AddComponent<Text>();
        CombatUiFontProvider.Apply(text, UiFontWeight.Bold, FontStyle.Bold);
        text.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        text.color = ShuiMoPalette.InkBlack;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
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
