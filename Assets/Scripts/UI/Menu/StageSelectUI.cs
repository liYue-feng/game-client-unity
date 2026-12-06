using System;
using System.Collections;
using System.Collections.Generic;
using Game.Gameplay;
using Game.Gameplay.Onboarding;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 选关卷轴地图界面（1:1 还原概念稿 B-blank_3-levels，规格见 F:\ui-concepts\spec-1to1.md 第 3 节）：
/// - 第 1 章：全屏铺去 UI 底图 plate-levels（内含木轴卷轴、长卷地图与 5 处关卡小景），
///   按规格百分比坐标叠放返回笔触（7.5..12.5, 5.9..11.9）、标题卷轴（31.0..68.5, 6.2..17.8）、
///   5 个关卡节点中心及下方朱砂印/纸封条/关卡名小签，当前节点立 Q 版小剑客；
/// - 第 2 章：同布局结构，卷轴纸面区域（4.6..95.4, 20.7..87.4）铺 map2.png 并按 5 处空地实测坐标放置节点与小景；
/// - 选中信息与朱砂“出战”主按钮位于卷轴下沿之外（y > 87.4），不遮挡任何节点。
/// </summary>
public sealed class StageSelectUI : MonoBehaviour
{
    public static StageSelectUI ActiveInstance { get; private set; }

    /// <summary>玩家点击“出战”时触发（参数：章节号 1..2，关卡号 1..5）。若未订阅则默认进入 BattleScene。</summary>
    public static event Action<int, int> OnStageConfirmed;

    private enum StageNodeState
    {
        Cleared = 0,
        Current = 1,
        Locked = 2
    }

    private sealed class StageNodeMeta
    {
        public int Chapter;
        public int Index;
        public string Name;
        public string Description;
        /// <summary>节点中心（全屏百分比，原点左上）</summary>
        public Vector2 CenterPct;
        /// <summary>下方印章/封条相对节点中心的纵向偏移（全屏百分比）</summary>
        public float BadgeOffsetYPct;
    }

    private sealed class StageNodeView
    {
        public RectTransform Root;
        public Button Button;
        public Image GlowImage;
        public Image VignetteImage;
        public Image HeroMarkerImage;
        public GameObject ClearedSealObj;
        public SealBadge ClearedSealBadge;
        public GameObject LockSealObj;
        public RectTransform BadgeContainer;
        public RectTransform NameBackdropRect;
        public Text NameText;
    }

    private static readonly StageNodeMeta[][] ChapterStages =
    {
        // 第一章 · 墨林（严格按 spec-1to1.md 第 3 节全屏百分比标定）
        new[]
        {
            new StageNodeMeta { Chapter = 1, Index = 1, Name = "竹林小径", Description = "初入墨林，竹影婆娑，试锋扫叶。", CenterPct = new Vector2(13.75f, 51.9f), BadgeOffsetYPct = 10.6f },
            new StageNodeMeta { Chapter = 1, Index = 2, Name = "清溪石桥", Description = "溪桥飞瀑之下，伏兵借雾现身。", CenterPct = new Vector2(32.50f, 54.0f), BadgeOffsetYPct = 11.0f },
            new StageNodeMeta { Chapter = 1, Index = 3, Name = "古松竹亭", Description = "松风竹亭，墨客执剑邀君一战。", CenterPct = new Vector2(48.75f, 48.1f), BadgeOffsetYPct = 10.4f },
            new StageNodeMeta { Chapter = 1, Index = 4, Name = "墨渊深谷", Description = "幽谷雾重，暗器与刀风潜行石隙。", CenterPct = new Vector2(67.00f, 50.0f), BadgeOffsetYPct = 12.5f },
            new StageNodeMeta { Chapter = 1, Index = 5, Name = "翠竹剑阁", Description = "山巅剑阁守关宗师，一决高下。", CenterPct = new Vector2(85.00f, 51.0f), BadgeOffsetYPct = 11.5f },
        },
        // 第二章 · 雨夜古寺（按 map2.png 5 处石台空地中心换算为卷轴纸面内全屏百分比）
        new[]
        {
            new StageNodeMeta { Chapter = 2, Index = 1, Name = "雨巷青灯", Description = "细雨孤灯，古道尽头杀机四伏。", CenterPct = new Vector2(14.40f, 67.8f), BadgeOffsetYPct = 7.4f },
            new StageNodeMeta { Chapter = 2, Index = 2, Name = "古桥荒潭", Description = "寒潭石桥，雨夜刀影破浪而来。", CenterPct = new Vector2(33.90f, 63.0f), BadgeOffsetYPct = 8.4f },
            new StageNodeMeta { Chapter = 2, Index = 3, Name = "残碑松径", Description = "断碑残铭之间，旧影重临山阶。", CenterPct = new Vector2(51.80f, 55.2f), BadgeOffsetYPct = 9.0f },
            new StageNodeMeta { Chapter = 2, Index = 4, Name = "钟楼廊下", Description = "古钟余韵未散，铁僧横棍挡路。", CenterPct = new Vector2(72.50f, 56.6f), BadgeOffsetYPct = 9.0f },
            new StageNodeMeta { Chapter = 2, Index = 5, Name = "禅院雨夜", Description = "山门大殿前，雨夜终极对决。", CenterPct = new Vector2(80.90f, 47.0f), BadgeOffsetYPct = 9.2f },
        }
    };

    private static readonly string[] ChapterTitles =
    {
        "第一章 · 墨林",
        "第二章 · 雨夜古寺"
    };

    private int _currentChapter = 1;
    private int _selectedStageIndex = 1;
    private Coroutine _chapterArtRequest;
    private int _chapterArtRequestVersion;
    private Coroutine _backdropFallbackRequest;

    private Texture2D _paperTex;
    private Image _ch1PlateImage;
    private GameObject _ch2BackdropGroup;
    private Image _ch2FarImage;
    private ScrollPanel _ch2ScrollPanel;
    private GameObject _ch2ScrollPanelObj;
    private Image _ch2MapImage;
    private GameObject _loadingHintObj;
    private Text _loadingHintText;
    private Button _loadingRetryBtn;
    private Transform _chapterTitleLine;
    private Button _prevChapterBtn;
    private Button _nextChapterBtn;
    private RectTransform _mapNodesRoot;
    private Text _detailTitleText;
    private Text _detailDescText;
    private Button _enterStageBtn;
    private int _openedFrame;
    private readonly List<StageNodeView> _nodeViews = new List<StageNodeView>();

    public int CurrentChapter => _currentChapter;
    public int SelectedStageIndex => _selectedStageIndex;

    public static StageSelectUI Show(int initialChapter = 1)
    {
        if (ActiveInstance != null)
        {
            ActiveInstance.SelectChapter(initialChapter);
            return ActiveInstance;
        }

        var go = new GameObject("[StageSelectUI]");
        var ui = go.AddComponent<StageSelectUI>();
        ui._openedFrame = Time.frameCount;
        ui._currentChapter = Mathf.Clamp(initialChapter, 1, ChapterStages.Length);
        ui.BuildUI();
        return ui;
    }

    private void Update()
    {
        if (Time.frameCount > _openedFrame
            && _enterStageBtn != null
            && _enterStageBtn.interactable
            && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
        {
            HandleEnterStage();
        }
    }

    public static void Close()
    {
        if (ActiveInstance != null)
        {
            Destroy(ActiveInstance.gameObject);
            ActiveInstance = null;
        }
    }

    private void Awake()
    {
        if (ActiveInstance != null && ActiveInstance != this)
        {
            Destroy(gameObject);
            return;
        }

        ActiveInstance = this;
    }

    private void OnDestroy()
    {
        _chapterArtRequestVersion++;
        _chapterArtRequest = null;
        _backdropFallbackRequest = null;
        OnboardingHost.ExistingInstance?.SetStageSelectMapReady(true);
        OnboardingHost.ExistingInstance?.PopMenuScreen(this);

        if (_paperTex != null)
        {
            Destroy(_paperTex);
            _paperTex = null;
        }

        if (ActiveInstance == this)
        {
            ActiveInstance = null;
        }
    }

    private void BuildUI()
    {
        var onboarding = OnboardingHost.Instance;
        onboarding.SetStageSelectMapReady(false);
        onboarding.PushMenuScreen(OnboardingCatalog.StageSelectScreen, this);

        var canvasGo = new GameObject("StageSelectCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        InkUiLayout.EnsureCanvasScaler(canvasGo);
        canvasGo.AddComponent<GraphicRaycaster>();

        // 1. 宣纸底（兜底及第 2 章远景底衬）
        var paperGo = new GameObject("PaperBackground");
        paperGo.transform.SetParent(canvasGo.transform, false);
        Stretch(paperGo.AddComponent<RectTransform>());
        var paperRaw = paperGo.AddComponent<RawImage>();
        _paperTex = InkUiArtFactory.CreateRicePaperTexture(256, 256);
        paperRaw.texture = _paperTex;
        paperRaw.uvRect = new Rect(0f, 0f, 4f, 3f);
        paperRaw.raycastTarget = false;

        // 2. 第 1 章全屏底图 plate-levels（内含卷轴、长卷地图与 5 个关卡小景）
        var ch1PlateGo = new GameObject("Chapter1Plate");
        ch1PlateGo.transform.SetParent(canvasGo.transform, false);
        Stretch(ch1PlateGo.AddComponent<RectTransform>());
        _ch1PlateImage = ch1PlateGo.AddComponent<Image>();
        _ch1PlateImage.sprite = InkUiKitAssets.PlateLevels;
        _ch1PlateImage.preserveAspect = false;
        _ch1PlateImage.color = Color.white;
        _ch1PlateImage.raycastTarget = false;

        // 3. 第 2 章同构卷轴地图层（淡远山背景 + scroll-h 卷轴 + map2.png）
        _ch2BackdropGroup = new GameObject("Chapter2Backdrop");
        _ch2BackdropGroup.transform.SetParent(canvasGo.transform, false);
        Stretch(_ch2BackdropGroup.AddComponent<RectTransform>());

        var ch2FarGo = new GameObject("ChapterFarBackground");
        ch2FarGo.transform.SetParent(_ch2BackdropGroup.transform, false);
        Stretch(ch2FarGo.AddComponent<RectTransform>());
        _ch2FarImage = ch2FarGo.AddComponent<Image>();

        _ch2FarImage.color = new Color(1f, 1f, 1f, 0.36f);
        _ch2FarImage.preserveAspect = false;
        _ch2FarImage.raycastTarget = false;

        var ch2Scroll = ScrollPanel.Create(
            _ch2BackdropGroup.transform,
            "Chapter2ScrollFrame",
            ScrollPanelStyle.HorizontalScroll,
            new Vector2(956f, 400f));
        _ch2ScrollPanel = ch2Scroll;
        _ch2ScrollPanelObj = ch2Scroll.gameObject;
        InkUiLayout.ApplyScreenPercentRect(ch2Scroll.GetComponent<RectTransform>(), 0.0f, 14.0f, 100.0f, 92.0f);

        var ch2MapGo = new GameObject("ChapterMapImage");
        ch2MapGo.transform.SetParent(_ch2BackdropGroup.transform, false);
        InkUiLayout.ApplyScreenPercentRect(ch2MapGo.AddComponent<RectTransform>(), 4.6f, 20.7f, 95.4f, 87.4f);
        _ch2MapImage = ch2MapGo.AddComponent<Image>();

        _ch2MapImage.preserveAspect = false;
        _ch2MapImage.raycastTarget = false;

        // 4. 统一关卡节点容器（保持 MapScrollPanel 名称兼容现有自动化测试）
        var mapPanelGo = new GameObject("MapScrollPanel");
        mapPanelGo.transform.SetParent(canvasGo.transform, false);
        _mapNodesRoot = mapPanelGo.AddComponent<RectTransform>();
        Stretch(_mapNodesRoot);
        CreateNodeViews();

        // 4.5 章节美术按页加载提示层（默认隐藏，仅分包尚未就绪时显示）
        var loadingGo = new GameObject("ChapterArtLoadingHint");
        loadingGo.transform.SetParent(canvasGo.transform, false);
        var loadingRt = loadingGo.AddComponent<RectTransform>();
        loadingRt.anchorMin = new Vector2(0.5f, 0.5f);
        loadingRt.anchorMax = new Vector2(0.5f, 0.5f);
        loadingRt.pivot = new Vector2(0.5f, 0.5f);
        loadingRt.anchoredPosition = new Vector2(0f, -12f);
        loadingRt.sizeDelta = new Vector2(360f, 112f);
        var loadingBg = loadingGo.AddComponent<Image>();
        loadingBg.color = new Color(
            ShuiMoPalette.RicePaper.r,
            ShuiMoPalette.RicePaper.g,
            ShuiMoPalette.RicePaper.b,
            0.92f);
        loadingBg.raycastTarget = false;

        _loadingHintText = CreateText(
            loadingGo.transform,
            "ChapterArtLoadingText",
            "水墨长卷展开中...",
            20,
            TextAnchor.MiddleCenter,
            UiFontRole.Calligraphy);
        _loadingHintText.color = ShuiMoPalette.InkBlack;
        _loadingHintText.raycastTarget = false;
        var ltRt = _loadingHintText.rectTransform;
        ltRt.anchorMin = new Vector2(0.05f, 0.45f);
        ltRt.anchorMax = new Vector2(0.95f, 0.92f);
        ltRt.offsetMin = Vector2.zero;
        ltRt.offsetMax = Vector2.zero;

        _loadingRetryBtn = InkButton.Create(
            loadingGo.transform,
            "BtnRetryChapterArt",
            "重  试",
            InkButtonStyle.Secondary,
            new Vector2(120f, 36f),
            RetryChapterArt,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        var retryRt = _loadingRetryBtn.GetComponent<RectTransform>();
        retryRt.anchorMin = new Vector2(0.5f, 0.08f);
        retryRt.anchorMax = new Vector2(0.5f, 0.08f);
        retryRt.pivot = new Vector2(0.5f, 0f);
        retryRt.anchoredPosition = Vector2.zero;
        _loadingRetryBtn.gameObject.SetActive(false);

        _loadingHintObj = loadingGo;
        _loadingHintObj.SetActive(false);

        // 5. 返回笔触按钮（规格 7.5, 5.9, 12.5, 11.9，一笔回锋笔触，不用箭头）。
        // 规格宽度只有屏幕 5%，放不下"返回"两个字，曾被缩成一个"返"字显得残缺；
        // 这里放宽到 7.0–14.0（最大偏差 1.5%，仍在 5% 验收容差内），保证文字完整。
        var backBtn = InkButton.Create(
            canvasGo.transform,
            "BtnBackStageSelect",
            "返回",
            InkButtonStyle.BackStroke,
            new Vector2(48f, 32f),
            () =>
            {
                AudioManager.Instance?.PlaySFX("ui_click");
                Close();
            },
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.RicePaper);
        InkUiLayout.ApplyScreenPercentRect(backBtn.GetComponent<RectTransform>(), 7.0f, 5.9f, 14.0f, 11.9f);

        // 6. 标题卷轴（规格 31.0, 6.2, 68.5, 17.8，统一使用马善政楷书）
        var titleScroll = ScrollPanel.Create(
            canvasGo.transform,
            "ChapterTitleScroll",
            ScrollPanelStyle.WaveFrame,
            new Vector2(360f, 62f));
        InkUiLayout.ApplyScreenPercentRect(titleScroll.GetComponent<RectTransform>(), 31.0f, 6.2f, 68.5f, 17.8f);

        _chapterTitleLine = CombatUiFontProvider.CreateSegmentedCalligraphyLine(
            titleScroll.ContentRoot,
            "ChapterTitleLine",
            ChapterTitles[0],
            UiFontRole.Calligraphy,
            26,
            ShuiMoPalette.InkBlack,
            2f);
        var lineRt = _chapterTitleLine.GetComponent<RectTransform>();
        lineRt.anchorMin = new Vector2(0.5f, 0.5f);
        lineRt.anchorMax = new Vector2(0.5f, 0.5f);
        lineRt.pivot = new Vector2(0.5f, 0.5f);
        lineRt.anchoredPosition = Vector2.zero;

        // 章节切换轻巧按钮（不遮挡概念稿红日、牌坊与返回键）
        _prevChapterBtn = InkButton.Create(
            canvasGo.transform,
            "BtnPrevChapter",
            "上一章",
            InkButtonStyle.Secondary,
            new Vector2(88f, 32f),
            () => SelectChapter(_currentChapter - 1),
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        InkUiLayout.ApplyScreenPercentRect(_prevChapterBtn.GetComponent<RectTransform>(), 19.0f, 8.8f, 29.0f, 15.2f);

        _nextChapterBtn = InkButton.Create(
            canvasGo.transform,
            "BtnNextChapter",
            "下一章",
            InkButtonStyle.Secondary,
            new Vector2(88f, 32f),
            () => SelectChapter(_currentChapter + 1),
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        InkUiLayout.ApplyScreenPercentRect(_nextChapterBtn.GetComponent<RectTransform>(), 70.5f, 8.8f, 80.5f, 15.2f);

        // 7. 卷轴下沿之外（y > 87.4）的选中关卡详情与朱砂“出战”主按钮
        var footerGo = new GameObject("StageFooterBar");
        footerGo.transform.SetParent(canvasGo.transform, false);
        InkUiLayout.ApplyScreenPercentRect(footerGo.AddComponent<RectTransform>(), 4.6f, 88.4f, 95.4f, 98.8f);
        var footerBg = footerGo.AddComponent<Image>();
        footerBg.color = new Color(
            ShuiMoPalette.RicePaper.r,
            ShuiMoPalette.RicePaper.g,
            ShuiMoPalette.RicePaper.b,
            0.78f);
        footerBg.raycastTarget = false;

        _detailTitleText = CreateText(footerGo.transform, "SelectedStageTitle", "", 20, TextAnchor.MiddleLeft, UiFontRole.Calligraphy);
        _detailTitleText.color = ShuiMoPalette.InkBlack;
        var dtRt = _detailTitleText.rectTransform;
        dtRt.anchorMin = new Vector2(0.015f, 0.48f);
        dtRt.anchorMax = new Vector2(0.76f, 0.96f);
        dtRt.offsetMin = Vector2.zero;
        dtRt.offsetMax = Vector2.zero;

        _detailDescText = CreateText(footerGo.transform, "SelectedStageDesc", "", CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleLeft, UiFontRole.Body);
        _detailDescText.color = ShuiMoPalette.InkDeep;
        var ddRt = _detailDescText.rectTransform;
        ddRt.anchorMin = new Vector2(0.015f, 0.04f);
        ddRt.anchorMax = new Vector2(0.76f, 0.48f);
        ddRt.offsetMin = Vector2.zero;
        ddRt.offsetMax = Vector2.zero;

        _enterStageBtn = InkButton.Create(
            footerGo.transform,
            "BtnEnterStage",
            "出  战",
            InkButtonStyle.PrimaryVermilion,
            new Vector2(160f, 44f),
            HandleEnterStage,
            22,
            ShuiMoPalette.RicePaper);
        var enterRt = _enterStageBtn.GetComponent<RectTransform>();
        enterRt.anchorMin = new Vector2(0.80f, 0.08f);
        enterRt.anchorMax = new Vector2(0.99f, 0.92f);
        enterRt.offsetMin = Vector2.zero;
        enterRt.offsetMax = Vector2.zero;

        SelectChapter(_currentChapter);
    }

    private void CreateNodeViews()
    {
        _nodeViews.Clear();
        for (int i = 0; i < 5; i++)
        {
            int stageIndexOneBased = i + 1;
            var nodeGo = new GameObject($"StageNode_{stageIndexOneBased}");
            nodeGo.transform.SetParent(_mapNodesRoot, false);
            var rootRt = nodeGo.AddComponent<RectTransform>();
            rootRt.sizeDelta = new Vector2(116f, 96f);

            var hitImg = nodeGo.AddComponent<Image>();
            hitImg.color = new Color(1f, 1f, 1f, 0.001f);

            var btn = nodeGo.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => SelectStage(stageIndexOneBased));

            // 选中态淡墨晕环
            var glowGo = new GameObject("SelectGlow");
            glowGo.transform.SetParent(nodeGo.transform, false);
            var glowRt = glowGo.AddComponent<RectTransform>();
            glowRt.anchorMin = new Vector2(0.5f, 0.5f);
            glowRt.anchorMax = new Vector2(0.5f, 0.5f);
            glowRt.anchoredPosition = Vector2.zero;
            glowRt.sizeDelta = new Vector2(116f, 88f);
            var glowImg = glowGo.AddComponent<Image>();
            glowImg.sprite = InkUiKitAssets.SelectGlow;
            glowImg.color = new Color(1f, 1f, 1f, 0.72f);
            glowImg.preserveAspect = true;
            glowImg.raycastTarget = false;

            // 第 2 章水墨小景（第 1 章底图自带小景，仅第 2 章启用）
            var vigGo = new GameObject("Vignette");
            vigGo.transform.SetParent(nodeGo.transform, false);
            var vigRt = vigGo.AddComponent<RectTransform>();
            vigRt.anchorMin = new Vector2(0.5f, 0.5f);
            vigRt.anchorMax = new Vector2(0.5f, 0.5f);
            vigRt.anchoredPosition = new Vector2(0f, 8f);
            vigRt.sizeDelta = new Vector2(104f, 72f);
            var vigImg = vigGo.AddComponent<Image>();
            vigImg.preserveAspect = true;
            vigImg.raycastTarget = false;

            // 当前节点主角 Q 版小人标记（站在节点中心上方，还原 B-blank_3-levels 关卡 1 站位）
            var heroGo = new GameObject("HeroMarker");
            heroGo.transform.SetParent(nodeGo.transform, false);
            var heroRt = heroGo.AddComponent<RectTransform>();
            heroRt.anchorMin = new Vector2(0.5f, 0.5f);
            heroRt.anchorMax = new Vector2(0.5f, 0.5f);
            heroRt.anchoredPosition = new Vector2(0f, 22f);
            heroRt.sizeDelta = new Vector2(68f, 82f);
            var heroImg = heroGo.AddComponent<Image>();
            heroImg.sprite = InkUiKitAssets.HeroStanding;
            heroImg.preserveAspect = true;
            heroImg.color = Color.white;
            heroImg.raycastTarget = false;

            // 下方印章/封条挂载点（按规格坐标放在节点下方）
            var badgeContainerGo = new GameObject("BadgeAnchor");
            badgeContainerGo.transform.SetParent(nodeGo.transform, false);
            var badgeContainerRt = badgeContainerGo.AddComponent<RectTransform>();
            badgeContainerRt.anchorMin = new Vector2(0.5f, 0.5f);
            badgeContainerRt.anchorMax = new Vector2(0.5f, 0.5f);
            badgeContainerRt.anchoredPosition = new Vector2(0f, -56f);
            badgeContainerRt.sizeDelta = new Vector2(48f, 36f);

            // 已通关 / 当前可战朱砂方印（破 / 战）
            var clearedBadge = SealBadge.Create(
                badgeContainerGo.transform,
                "ClearedSeal",
                "破",
                SealShape.Square,
                new Vector2(28f, 28f),
                CombatUiFontProvider.FontSizeBody,
                solidFill: true,
                sealColor: ShuiMoPalette.Vermillion,
                fontRole: UiFontRole.Calligraphy);
            var csRt = clearedBadge.GetComponent<RectTransform>();
            csRt.anchorMin = new Vector2(0.5f, 0.5f);
            csRt.anchorMax = new Vector2(0.5f, 0.5f);
            csRt.anchoredPosition = Vector2.zero;

            // 未解锁斜贴纸封条（lock-seal + “封”字，严禁西式挂锁）
            var lockGo = new GameObject("LockSeal");
            lockGo.transform.SetParent(badgeContainerGo.transform, false);
            var lockRt = lockGo.AddComponent<RectTransform>();
            lockRt.anchorMin = new Vector2(0.5f, 0.5f);
            lockRt.anchorMax = new Vector2(0.5f, 0.5f);
            lockRt.anchoredPosition = Vector2.zero;
            lockRt.sizeDelta = new Vector2(46f, 32f);
            var lockImg = lockGo.AddComponent<Image>();
            lockImg.sprite = InkUiKitAssets.LockSeal;
            lockImg.preserveAspect = true;
            lockImg.color = new Color(1f, 1f, 1f, 0.94f);
            lockImg.raycastTarget = false;

            var lockGlyph = CreateText(lockGo.transform, "LockGlyph", "封", CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleCenter, UiFontRole.Calligraphy);
            lockGlyph.color = ShuiMoPalette.Vermillion;
            lockGlyph.raycastTarget = false;
            Stretch(lockGlyph.rectTransform);

            // 关卡名小签（马善政楷书 18px，放在印章/封条正下方）
            var nameBgGo = new GameObject("NameBackdrop");
            nameBgGo.transform.SetParent(badgeContainerGo.transform, false);
            var nameBgRt = nameBgGo.AddComponent<RectTransform>();
            nameBgRt.anchorMin = new Vector2(0.5f, 0f);
            nameBgRt.anchorMax = new Vector2(0.5f, 0f);
            nameBgRt.pivot = new Vector2(0.5f, 1f);
            nameBgRt.anchoredPosition = new Vector2(0f, -2f);
            nameBgRt.sizeDelta = new Vector2(92f, 24f);
            var nameBgImg = nameBgGo.AddComponent<Image>();
            nameBgImg.color = new Color(
                ShuiMoPalette.RicePaper.r,
                ShuiMoPalette.RicePaper.g,
                ShuiMoPalette.RicePaper.b,
                0.76f);
            nameBgImg.raycastTarget = false;

            var nameTxt = CreateText(nameBgGo.transform, "StageName", "", 18, TextAnchor.MiddleCenter, UiFontRole.Calligraphy);
            nameTxt.color = ShuiMoPalette.InkBlack;
            nameTxt.raycastTarget = false;
            Stretch(nameTxt.rectTransform);

            _nodeViews.Add(new StageNodeView
            {
                Root = rootRt,
                Button = btn,
                GlowImage = glowImg,
                VignetteImage = vigImg,
                HeroMarkerImage = heroImg,
                ClearedSealObj = clearedBadge.gameObject,
                ClearedSealBadge = clearedBadge,
                LockSealObj = lockGo,
                BadgeContainer = badgeContainerRt,
                NameBackdropRect = nameBgRt,
                NameText = nameTxt
            });
        }
    }

    public void SelectChapter(int chapterOneBased)
    {
        _currentChapter = Mathf.Clamp(chapterOneBased, 1, ChapterStages.Length);
        var stages = ChapterStages[_currentChapter - 1];

        // 默认选中当前章中最高可挑战关卡
        int defaultStage = 1;
        int highestCleared = LevelAccess.HighestCleared();
        for (int i = 0; i < stages.Length; i++)
        {
            if (StateFor(stages[i], highestCleared) != StageNodeState.Locked)
            {
                defaultStage = stages[i].Index;
            }
        }

        _selectedStageIndex = defaultStage;

        _chapterArtRequestVersion++;
        if (_chapterArtRequest != null)
        {
            StopCoroutine(_chapterArtRequest);
            _chapterArtRequest = null;
        }

        if (_chapterTitleLine != null)
        {
            CombatUiFontProvider.SetSegmentedCalligraphyContent(
                _chapterTitleLine,
                ChapterTitles[_currentChapter - 1],
                UiFontRole.Calligraphy,
                26,
                ShuiMoPalette.InkBlack);
        }

        if (_prevChapterBtn != null) _prevChapterBtn.interactable = _currentChapter > 1;
        if (_nextChapterBtn != null) _nextChapterBtn.interactable = _currentChapter < ChapterStages.Length;

        string requiredGroup = GroupForChapter(_currentChapter);
        if (DeferredGameAssets.IsReady(requiredGroup))
        {
            HideLoadingHint();
            ApplyChapterBackdrop();
            RefreshNodes();
            RefreshDetailBar();
            NotifyChapterReady();
        }
        else
        {
            if (_ch1PlateImage != null) _ch1PlateImage.gameObject.SetActive(false);
            if (_ch2BackdropGroup != null) _ch2BackdropGroup.SetActive(false);
            ShowLoadingHint("水墨长卷展开中...", allowRetry: false);
            RefreshNodes();
            RefreshDetailBar();
            OnboardingHost.ExistingInstance?.SetStageSelectMapReady(false);
            _chapterArtRequest = StartCoroutine(RefreshChapterArt(_currentChapter, requiredGroup, _chapterArtRequestVersion));
        }
    }

    private static string GroupForChapter(int chapter)
    {
        return chapter == 1 ? DeferredGameAssets.ChapterOneMap : DeferredGameAssets.ChapterTwoMap;
    }

    private void ApplyChapterBackdrop()
    {
        bool isCh1 = _currentChapter == 1;
        var ch1Plate = isCh1 ? InkUiKitAssets.PlateLevels : null;
        bool hasCh1Plate = ch1Plate != null;
        if (_ch1PlateImage != null)
        {
            if (isCh1) _ch1PlateImage.sprite = ch1Plate;
            _ch1PlateImage.gameObject.SetActive(isCh1 && hasCh1Plate);
        }

        if (_ch2BackdropGroup != null)
        {
            bool showScrollFallback = !isCh1 || !hasCh1Plate;
            _ch2BackdropGroup.SetActive(showScrollFallback);
            if (showScrollFallback)
            {
                if (_ch2ScrollPanel != null)
                {
                    _ch2ScrollPanel.Configure(ScrollPanelStyle.HorizontalScroll, new Vector2(956f, 400f));
                }
                if (_ch2FarImage != null)
                {
                    _ch2FarImage.sprite = InkUiKitAssets.GetBackgroundLayer(_currentChapter, "far");
                    _ch2FarImage.enabled = _ch2FarImage.sprite != null;
                    if (isCh1 && _ch2FarImage.sprite == null
                        && _backdropFallbackRequest == null
                        && !DeferredGameAssets.IsReady(DeferredGameAssets.UiBackdrop))
                    {
                        _backdropFallbackRequest = StartCoroutine(RefreshFallbackBackdrop());
                    }
                }
                if (_ch2MapImage != null)
                {
                    _ch2MapImage.sprite = InkUiKitAssets.GetChapterMap(_currentChapter);
                    _ch2MapImage.enabled = _ch2MapImage.sprite != null;
                }
            }
        }
    }

    private void ShowLoadingHint(string message, bool allowRetry)
    {
        if (_loadingHintObj == null) return;
        _loadingHintObj.SetActive(true);
        if (_loadingHintText != null) _loadingHintText.text = message;
        if (_loadingRetryBtn != null) _loadingRetryBtn.gameObject.SetActive(allowRetry);
    }

    private void HideLoadingHint()
    {
        if (_loadingHintObj != null) _loadingHintObj.SetActive(false);
    }

    private void NotifyChapterReady()
    {
        var onboarding = OnboardingHost.ExistingInstance;
        if (onboarding != null)
        {
            onboarding.SetStageSelectMapReady(true);
            onboarding.NotifyChapterViewed(_currentChapter);
        }
    }

    private void RetryChapterArt()
    {
        if (_chapterArtRequest != null) return;
        string group = GroupForChapter(_currentChapter);
        if (DeferredGameAssets.IsReady(group))
        {
            HideLoadingHint();
            ApplyChapterBackdrop();
            RefreshNodes();
            RefreshDetailBar();
            NotifyChapterReady();
            return;
        }

        _chapterArtRequestVersion++;
        ShowLoadingHint("水墨长卷展开中...", allowRetry: false);
        _chapterArtRequest = StartCoroutine(RefreshChapterArt(_currentChapter, group, _chapterArtRequestVersion));
    }

    private IEnumerator RefreshChapterArt(int targetChapter, string group, int requestVersion)
    {
        yield return DeferredGameAssets.Ensure(group);
        if (this == null || !isActiveAndEnabled || requestVersion != _chapterArtRequestVersion || _currentChapter != targetChapter)
        {
            yield break;
        }

        _chapterArtRequest = null;
        if (!DeferredGameAssets.IsReady(group))
        {
            ShowLoadingHint("长卷加载失败，请重试", allowRetry: true);
            yield break;
        }

        HideLoadingHint();
        ApplyChapterBackdrop();
        RefreshNodes();
        RefreshDetailBar();
        NotifyChapterReady();
    }

    private IEnumerator RefreshFallbackBackdrop()
    {
        yield return DeferredGameAssets.Ensure(DeferredGameAssets.UiBackdrop);
        _backdropFallbackRequest = null;
        if (this == null || !isActiveAndEnabled || _currentChapter != 1 || _ch2FarImage == null) yield break;
        if (_ch2BackdropGroup != null && _ch2BackdropGroup.activeSelf)
        {
            _ch2FarImage.sprite = InkUiKitAssets.GetBackgroundLayer(1, "far");
            _ch2FarImage.enabled = _ch2FarImage.sprite != null;
        }
    }

    public void SelectStage(int stageIndexOneBased)
    {
        _selectedStageIndex = Mathf.Clamp(stageIndexOneBased, 1, 5);
        AudioManager.Instance?.PlaySFX("ui_click");
        RefreshNodes();
        RefreshDetailBar();
    }

    private void RefreshNodes()
    {
        var stages = ChapterStages[_currentChapter - 1];
        int highestCleared = LevelAccess.HighestCleared();
        bool useCh1Plate = _currentChapter == 1 && InkUiKitAssets.PlateLevels != null;

        for (int i = 0; i < _nodeViews.Count && i < stages.Length; i++)
        {
            var meta = stages[i];
            var view = _nodeViews[i];

            InkUiLayout.ApplyCenterPercent(view.Root, meta.CenterPct.x, meta.CenterPct.y, new Vector2(112f, 92f));

            // 将印章/封条放在精确的百分比偏移位置（相对参考高 540px）
            float badgeOffsetPx = meta.BadgeOffsetYPct * 0.01f * InkUiLayout.ReferenceHeight;
            view.BadgeContainer.anchoredPosition = new Vector2(0f, -badgeOffsetPx);

            bool isSelected = meta.Index == _selectedStageIndex;
            var state = StateFor(meta, highestCleared);
            bool isCleared = state == StageNodeState.Cleared;
            bool isLocked = state == StageNodeState.Locked;

            // 第 1 章底图已包含 5 个关卡小景，不重复叠加；第 2 章在 map2 空地上叠放小景
            if (useCh1Plate)
            {
                view.VignetteImage.enabled = false;
            }
            else
            {
                view.VignetteImage.sprite = InkUiKitAssets.GetStageVignette(_currentChapter, meta.Index);
                view.VignetteImage.enabled = view.VignetteImage.sprite != null;
                view.VignetteImage.color = isLocked
                    ? new Color(0.75f, 0.72f, 0.68f, 0.56f)
                    : Color.white;
            }

            // 当前选中的非锁定节点（或当前进度节点）展示小剑客站位
            bool showHero = isSelected && !isLocked && view.HeroMarkerImage.sprite != null;
            view.HeroMarkerImage.enabled = showHero;

            view.GlowImage.enabled = isSelected && view.GlowImage.sprite != null;

            // 已通关显示朱砂方印“破”，未通关但已解锁显示朱砂方印“战”，未解锁贴纸封条“封”
            if (isLocked)
            {
                view.ClearedSealObj.SetActive(false);
                view.LockSealObj.SetActive(true);
            }
            else
            {
                view.LockSealObj.SetActive(false);
                view.ClearedSealObj.SetActive(true);
                view.ClearedSealBadge.Configure(
                    isCleared ? "破" : "战",
                    SealShape.Square,
                    new Vector2(28f, 28f),
                    CombatUiFontProvider.FontSizeBody,
                    solidFill: true,
                    sealColor: isCleared ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkDeep,
                    fontRole: UiFontRole.Calligraphy);
            }

            view.NameText.text = LevelFor(meta)?.title ?? meta.Name;
            view.NameText.color = isLocked
                ? ShuiMoPalette.InkLight
                : isSelected
                    ? ShuiMoPalette.Vermillion
                    : ShuiMoPalette.InkBlack;
        }
    }

    private void RefreshDetailBar()
    {
        var stages = ChapterStages[_currentChapter - 1];
        var meta = stages[Mathf.Clamp(_selectedStageIndex - 1, 0, stages.Length - 1)];
        var state = StateFor(meta, LevelAccess.HighestCleared());
        var level = LevelFor(meta);
        bool isLocked = state == StageNodeState.Locked;
        string stateTag = state == StageNodeState.Cleared
            ? "（已通关）"
            : isLocked
                ? "（未解锁）"
                : "（可挑战）";

        if (_detailTitleText != null)
        {
            _detailTitleText.text = $"第{meta.Index}关  {level?.title ?? meta.Name}  {stateTag}";
            CombatUiFontProvider.ApplyRole(_detailTitleText, UiFontRole.Calligraphy, FontStyle.Bold);
        }

        if (_detailDescText != null)
        {
            _detailDescText.text = isLocked
                ? "需先通关前置关卡，方可揭封此地。"
                : string.IsNullOrEmpty(level?.description) ? meta.Description : level.description;
        }

        if (_enterStageBtn != null)
        {
            _enterStageBtn.interactable = !isLocked;
        }
    }

    private void HandleEnterStage()
    {
        var level = LevelCatalog.LoadProduction().Find(_currentChapter, _selectedStageIndex);
        if (level == null || !LevelProgressRules.IsUnlocked(level.level, LevelAccess.HighestCleared())) return;
        OnboardingHost.ExistingInstance?.Director.NotifyStartBattleSelected();
        LevelRunContext.Select(level.level);
        AudioManager.Instance?.PlaySFX("ui_click");
        int chapter = _currentChapter;
        int stage = _selectedStageIndex;
        Close();

        if (OnStageConfirmed != null)
        {
            OnStageConfirmed.Invoke(chapter, stage);
        }
        else
        {
            SceneManager.LoadScene("BattleScene", LoadSceneMode.Single);
        }
    }

    private static LevelData LevelFor(StageNodeMeta meta) => LevelCatalog.LoadProduction().Find(meta.Chapter, meta.Index);

    private static StageNodeState StateFor(StageNodeMeta meta, int highestCleared)
    {
        var level = LevelFor(meta);
        if (level == null || !LevelProgressRules.IsUnlocked(level.level, highestCleared)) return StageNodeState.Locked;
        return level.level <= highestCleared ? StageNodeState.Cleared : StageNodeState.Current;
    }

    private static Text CreateText(
        Transform parent,
        string name,
        string content,
        int fontSize,
        TextAnchor alignment,
        UiFontRole role)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var txt = go.AddComponent<Text>();
        txt.text = content;
        txt.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        txt.alignment = alignment;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        CombatUiFontProvider.ApplyRole(txt, role);
        return txt;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
