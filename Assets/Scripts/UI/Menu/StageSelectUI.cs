using System;
using System.Collections.Generic;
using Game.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 选关卷轴地图界面（方案乙 · 写意留白，960x540 参考分辨率，严格对齐 B-blank_3-levels.png）：
/// - 淡远山宣纸背景 + 顶部回锋笔触返回按钮（back-stroke，严禁西式箭头）+ 小横卷章节标题（“第一章 · 墨林” / “第二章 · 雨夜古寺”）；
/// - 中央横卷轴装裱（scroll-h）承载手绘长卷地图（map1 / map2），5 处留白空地分别放置水墨关卡小景（vig1-1..5 / vig2-1..5）；
/// - 节点三态：已通关（朱砂方印“通”）、当前可选（select-glow 墨晕环）、未解锁（淡墨虚化 + 斜贴“封”字纸封条 lock-seal，严禁挂锁）；
/// - 底部详情条 + 朱砂主按钮“出战”（支持 OnStageConfirmed 事件供关卡框架分支无缝接入）。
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
        public Vector2 AnchorPosition;
        public StageNodeState DefaultState;
    }

    private sealed class StageNodeView
    {
        public RectTransform Root;
        public Button Button;
        public Image GlowImage;
        public Image VignetteImage;
        public GameObject ClearedSealObj;
        public GameObject LockSealObj;
        public Text NameText;
    }

    private static readonly StageNodeMeta[][] ChapterStages =
    {
        // 第一章 · 墨林（坐标对应 map1.png 五处蜿蜒小径空地中心）
        new[]
        {
            new StageNodeMeta { Chapter = 1, Index = 1, Name = "竹林小径", Description = "初入墨林，竹影婆娑，试锋扫叶。", AnchorPosition = new Vector2(0.105f, 0.42f), DefaultState = StageNodeState.Cleared },
            new StageNodeMeta { Chapter = 1, Index = 2, Name = "清溪石桥", Description = "溪桥飞瀑之下，伏兵借雾现身。", AnchorPosition = new Vector2(0.305f, 0.44f), DefaultState = StageNodeState.Cleared },
            new StageNodeMeta { Chapter = 1, Index = 3, Name = "古松竹亭", Description = "松风竹亭，墨客执剑邀君一战。", AnchorPosition = new Vector2(0.500f, 0.37f), DefaultState = StageNodeState.Current },
            new StageNodeMeta { Chapter = 1, Index = 4, Name = "墨渊深谷", Description = "幽谷雾重，暗器与刀风潜行石隙。", AnchorPosition = new Vector2(0.705f, 0.37f), DefaultState = StageNodeState.Locked },
            new StageNodeMeta { Chapter = 1, Index = 5, Name = "翠竹剑阁", Description = "山巅剑阁守关宗师，一决高下。", AnchorPosition = new Vector2(0.895f, 0.37f), DefaultState = StageNodeState.Locked },
        },
        // 第二章 · 雨夜古寺（坐标对应 map2.png 五处石阶平台中心）
        new[]
        {
            new StageNodeMeta { Chapter = 2, Index = 1, Name = "雨巷青灯", Description = "细雨孤灯，古道尽头杀机四伏。", AnchorPosition = new Vector2(0.105f, 0.28f), DefaultState = StageNodeState.Current },
            new StageNodeMeta { Chapter = 2, Index = 2, Name = "古桥荒潭", Description = "寒潭石桥，雨夜刀影破浪而来。", AnchorPosition = new Vector2(0.305f, 0.37f), DefaultState = StageNodeState.Locked },
            new StageNodeMeta { Chapter = 2, Index = 3, Name = "残碑松径", Description = "断碑残铭之间，旧影重临山阶。", AnchorPosition = new Vector2(0.502f, 0.49f), DefaultState = StageNodeState.Locked },
            new StageNodeMeta { Chapter = 2, Index = 4, Name = "钟楼廊下", Description = "古钟余韵未散，铁僧横棍挡路。", AnchorPosition = new Vector2(0.720f, 0.47f), DefaultState = StageNodeState.Locked },
            new StageNodeMeta { Chapter = 2, Index = 5, Name = "禅院雨夜", Description = "山门大殿前，雨夜终极对决。", AnchorPosition = new Vector2(0.858f, 0.61f), DefaultState = StageNodeState.Locked },
        }
    };

    private static readonly string[] ChapterTitles =
    {
        "第一章 · 墨林",
        "第二章 · 雨夜古寺"
    };

    private int _currentChapter = 1;
    private int _selectedStageIndex = 3;

    private Texture2D _paperTex;
    private Image _backdropFarImage;
    private Transform _chapterTitleLine;
    private Button _prevChapterBtn;
    private Button _nextChapterBtn;
    private Image _chapterMapImage;
    private RectTransform _mapNodesRoot;
    private Text _detailTitleText;
    private Text _detailDescText;
    private Button _enterStageBtn;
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
        ui._currentChapter = Mathf.Clamp(initialChapter, 1, ChapterStages.Length);
        ui.BuildUI();
        return ui;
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
        var canvasGo = new GameObject("StageSelectCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        InkUiLayout.EnsureCanvasScaler(canvasGo);
        canvasGo.AddComponent<GraphicRaycaster>();

        // 1. 宣纸底 + 淡远山背景
        var paperGo = new GameObject("PaperBackground");
        paperGo.transform.SetParent(canvasGo.transform, false);
        Stretch(paperGo.AddComponent<RectTransform>());
        var paperRaw = paperGo.AddComponent<RawImage>();
        _paperTex = InkUiArtFactory.CreateRicePaperTexture(256, 256);
        paperRaw.texture = _paperTex;
        paperRaw.uvRect = new Rect(0f, 0f, 4f, 3f);
        paperRaw.raycastTarget = false;

        var farGo = new GameObject("ChapterFarBackground");
        farGo.transform.SetParent(canvasGo.transform, false);
        Stretch(farGo.AddComponent<RectTransform>());
        _backdropFarImage = farGo.AddComponent<Image>();
        _backdropFarImage.color = new Color(1f, 1f, 1f, 0.34f);
        _backdropFarImage.raycastTarget = false;

        // 2. 顶部栏：回锋返回笔触 + 章节横卷标题 + 章节切换
        var backBtn = InkButton.Create(
            canvasGo.transform,
            "BtnBackStageSelect",
            "返 回",
            InkButtonStyle.BackStroke,
            new Vector2(116f, 40f),
            () =>
            {
                AudioManager.Instance?.PlaySFX("ui_click");
                Close();
            },
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.RicePaper);
        var backRt = backBtn.GetComponent<RectTransform>();
        backRt.anchorMin = new Vector2(0f, 1f);
        backRt.anchorMax = new Vector2(0f, 1f);
        backRt.pivot = new Vector2(0f, 1f);
        backRt.anchoredPosition = new Vector2(20f, -14f);

        var titleScroll = ScrollPanel.Create(
            canvasGo.transform,
            "ChapterTitleScroll",
            ScrollPanelStyle.WaveFrame,
            new Vector2(344f, 64f));
        var titleScrollRt = titleScroll.GetComponent<RectTransform>();
        titleScrollRt.anchorMin = new Vector2(0.5f, 1f);
        titleScrollRt.anchorMax = new Vector2(0.5f, 1f);
        titleScrollRt.pivot = new Vector2(0.5f, 1f);
        titleScrollRt.anchoredPosition = new Vector2(0f, -6f);

        _chapterTitleLine = CombatUiFontProvider.CreateSegmentedCalligraphyLine(
            titleScroll.ContentRoot,
            "ChapterTitleLine",
            ChapterTitles[0],
            UiFontRole.HeroTitle,
            26,
            ShuiMoPalette.InkBlack,
            2f);
        var lineRt = _chapterTitleLine.GetComponent<RectTransform>();
        lineRt.anchorMin = new Vector2(0.5f, 0.5f);
        lineRt.anchorMax = new Vector2(0.5f, 0.5f);
        lineRt.pivot = new Vector2(0.5f, 0.5f);
        lineRt.anchoredPosition = Vector2.zero;

        _prevChapterBtn = InkButton.Create(
            canvasGo.transform,
            "BtnPrevChapter",
            "上一章",
            InkButtonStyle.Secondary,
            new Vector2(96f, 36f),
            () => SelectChapter(_currentChapter - 1),
            CombatUiFontProvider.FontSizeLabel);
        var prevRt = _prevChapterBtn.GetComponent<RectTransform>();
        prevRt.anchorMin = new Vector2(0.5f, 1f);
        prevRt.anchorMax = new Vector2(0.5f, 1f);
        prevRt.pivot = new Vector2(0.5f, 1f);
        prevRt.anchoredPosition = new Vector2(-228f, -18f);

        _nextChapterBtn = InkButton.Create(
            canvasGo.transform,
            "BtnNextChapter",
            "下一章",
            InkButtonStyle.Secondary,
            new Vector2(96f, 36f),
            () => SelectChapter(_currentChapter + 1),
            CombatUiFontProvider.FontSizeLabel);
        var nextRt = _nextChapterBtn.GetComponent<RectTransform>();
        nextRt.anchorMin = new Vector2(0.5f, 1f);
        nextRt.anchorMax = new Vector2(0.5f, 1f);
        nextRt.pivot = new Vector2(0.5f, 1f);
        nextRt.anchoredPosition = new Vector2(228f, -18f);

        // 3. 中央横卷轴装裱地图（scroll-h + map1/map2 + 5 个水墨小景节点）
        var mapScroll = ScrollPanel.Create(
            canvasGo.transform,
            "MapScrollPanel",
            ScrollPanelStyle.HorizontalScroll,
            new Vector2(904f, 376f));
        var mapScrollRt = mapScroll.GetComponent<RectTransform>();
        mapScrollRt.anchorMin = new Vector2(0.5f, 0.5f);
        mapScrollRt.anchorMax = new Vector2(0.5f, 0.5f);
        mapScrollRt.pivot = new Vector2(0.5f, 0.5f);
        mapScrollRt.anchoredPosition = new Vector2(0f, 8f);

        var mapGo = new GameObject("ChapterMapImage");
        mapGo.transform.SetParent(mapScroll.ContentRoot, false);
        Stretch(mapGo.AddComponent<RectTransform>());
        _chapterMapImage = mapGo.AddComponent<Image>();
        _chapterMapImage.preserveAspect = false;
        _chapterMapImage.raycastTarget = false;

        var nodesGo = new GameObject("StageNodes");
        nodesGo.transform.SetParent(mapScroll.ContentRoot, false);
        _mapNodesRoot = nodesGo.AddComponent<RectTransform>();
        Stretch(_mapNodesRoot);

        CreateNodeViews();

        // 4. 底部关卡详情与朱砂“出战”主按钮
        var footerGo = new GameObject("StageFooterBar");
        footerGo.transform.SetParent(canvasGo.transform, false);
        var footerRt = footerGo.AddComponent<RectTransform>();
        footerRt.anchorMin = new Vector2(0.5f, 0f);
        footerRt.anchorMax = new Vector2(0.5f, 0f);
        footerRt.pivot = new Vector2(0.5f, 0f);
        footerRt.anchoredPosition = new Vector2(0f, 10f);
        footerRt.sizeDelta = new Vector2(880f, 64f);
        var footerBg = footerGo.AddComponent<Image>();
        footerBg.color = new Color(
            ShuiMoPalette.RicePaper.r,
            ShuiMoPalette.RicePaper.g,
            ShuiMoPalette.RicePaper.b,
            0.88f);
        footerBg.raycastTarget = false;

        _detailTitleText = CreateText(footerGo.transform, "SelectedStageTitle", "", 22, TextAnchor.MiddleLeft, UiFontRole.Calligraphy);
        _detailTitleText.color = ShuiMoPalette.InkBlack;
        var dtRt = _detailTitleText.rectTransform;
        dtRt.anchorMin = new Vector2(0f, 0.5f);
        dtRt.anchorMax = new Vector2(0f, 0.5f);
        dtRt.pivot = new Vector2(0f, 0.5f);
        dtRt.anchoredPosition = new Vector2(20f, 12f);
        dtRt.sizeDelta = new Vector2(560f, 28f);

        _detailDescText = CreateText(footerGo.transform, "SelectedStageDesc", "", CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleLeft, UiFontRole.Body);
        _detailDescText.color = ShuiMoPalette.InkDeep;
        var ddRt = _detailDescText.rectTransform;
        ddRt.anchorMin = new Vector2(0f, 0.5f);
        ddRt.anchorMax = new Vector2(0f, 0.5f);
        ddRt.pivot = new Vector2(0f, 0.5f);
        ddRt.anchoredPosition = new Vector2(20f, -14f);
        ddRt.sizeDelta = new Vector2(640f, 24f);

        _enterStageBtn = InkButton.Create(
            footerGo.transform,
            "BtnEnterStage",
            "出  战",
            InkButtonStyle.PrimaryVermilion,
            new Vector2(168f, 48f),
            HandleEnterStage,
            22,
            ShuiMoPalette.RicePaper);
        var enterRt = _enterStageBtn.GetComponent<RectTransform>();
        enterRt.anchorMin = new Vector2(1f, 0.5f);
        enterRt.anchorMax = new Vector2(1f, 0.5f);
        enterRt.pivot = new Vector2(1f, 0.5f);
        enterRt.anchoredPosition = new Vector2(-16f, 0f);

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
            rootRt.sizeDelta = new Vector2(132f, 118f);

            var hitImg = nodeGo.AddComponent<Image>();
            hitImg.color = new Color(1f, 1f, 1f, 0.001f);

            var btn = nodeGo.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => SelectStage(stageIndexOneBased));

            // 选中态水墨光晕（select-glow）
            var glowGo = new GameObject("SelectGlow");
            glowGo.transform.SetParent(nodeGo.transform, false);
            var glowRt = glowGo.AddComponent<RectTransform>();
            glowRt.anchorMin = new Vector2(0.5f, 0.5f);
            glowRt.anchorMax = new Vector2(0.5f, 0.5f);
            glowRt.anchoredPosition = new Vector2(0f, 12f);
            glowRt.sizeDelta = new Vector2(132f, 108f);
            var glowImg = glowGo.AddComponent<Image>();
            glowImg.sprite = InkUiKitAssets.SelectGlow;
            glowImg.color = new Color(1f, 1f, 1f, 0.78f);
            glowImg.preserveAspect = true;
            glowImg.raycastTarget = false;

            // 水墨小景（vig1-1..5 / vig2-1..5）
            var vigGo = new GameObject("Vignette");
            vigGo.transform.SetParent(nodeGo.transform, false);
            var vigRt = vigGo.AddComponent<RectTransform>();
            vigRt.anchorMin = new Vector2(0.5f, 0.5f);
            vigRt.anchorMax = new Vector2(0.5f, 0.5f);
            vigRt.anchoredPosition = new Vector2(0f, 14f);
            vigRt.sizeDelta = new Vector2(116f, 82f);
            var vigImg = vigGo.AddComponent<Image>();
            vigImg.preserveAspect = true;
            vigImg.raycastTarget = false;

            // 已通关朱砂“通”字小印
            var clearedBadge = SealBadge.Create(
                nodeGo.transform,
                "ClearedSeal",
                "通",
                SealShape.Square,
                new Vector2(28f, 28f),
                CombatUiFontProvider.FontSizeBody,
                solidFill: true,
                sealColor: ShuiMoPalette.Vermillion,
                fontRole: UiFontRole.Calligraphy);
            var csRt = clearedBadge.GetComponent<RectTransform>();
            csRt.anchorMin = new Vector2(1f, 1f);
            csRt.anchorMax = new Vector2(1f, 1f);
            csRt.pivot = new Vector2(1f, 1f);
            csRt.anchoredPosition = new Vector2(-4f, -4f);

            // 未解锁斜贴纸封条（lock-seal + “封”字，严禁西式挂锁）
            var lockGo = new GameObject("LockSeal");
            lockGo.transform.SetParent(nodeGo.transform, false);
            var lockRt = lockGo.AddComponent<RectTransform>();
            lockRt.anchorMin = new Vector2(0.5f, 0.5f);
            lockRt.anchorMax = new Vector2(0.5f, 0.5f);
            lockRt.anchoredPosition = new Vector2(0f, 14f);
            lockRt.sizeDelta = new Vector2(96f, 64f);
            var lockImg = lockGo.AddComponent<Image>();
            lockImg.sprite = InkUiKitAssets.LockSeal;
            lockImg.preserveAspect = true;
            lockImg.color = new Color(1f, 1f, 1f, 0.94f);
            lockImg.raycastTarget = false;

            var lockGlyph = CreateText(lockGo.transform, "LockGlyph", "封", 18, TextAnchor.MiddleCenter, UiFontRole.Calligraphy);
            lockGlyph.color = ShuiMoPalette.Vermillion;
            lockGlyph.raycastTarget = false;
            Stretch(lockGlyph.rectTransform);

            // 关卡名底条（柔和宣纸衬底 + 马善政楷书 18px）
            var nameBgGo = new GameObject("NameBackdrop");
            nameBgGo.transform.SetParent(nodeGo.transform, false);
            var nameBgRt = nameBgGo.AddComponent<RectTransform>();
            nameBgRt.anchorMin = new Vector2(0.5f, 0f);
            nameBgRt.anchorMax = new Vector2(0.5f, 0f);
            nameBgRt.pivot = new Vector2(0.5f, 0f);
            nameBgRt.anchoredPosition = new Vector2(0f, 0f);
            nameBgRt.sizeDelta = new Vector2(104f, 26f);
            var nameBgImg = nameBgGo.AddComponent<Image>();
            nameBgImg.color = new Color(
                ShuiMoPalette.RicePaper.r,
                ShuiMoPalette.RicePaper.g,
                ShuiMoPalette.RicePaper.b,
                0.86f);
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
                ClearedSealObj = clearedBadge.gameObject,
                LockSealObj = lockGo,
                NameText = nameTxt
            });
        }
    }

    public void SelectChapter(int chapterOneBased)
    {
        _currentChapter = Mathf.Clamp(chapterOneBased, 1, ChapterStages.Length);
        var stages = ChapterStages[_currentChapter - 1];

        // 默认选中当前章中“当前可挑战”关卡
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

        if (_backdropFarImage != null)
        {
            _backdropFarImage.sprite = InkUiKitAssets.GetBackgroundLayer(_currentChapter, "far");
            _backdropFarImage.enabled = _backdropFarImage.sprite != null;
        }

        if (_chapterMapImage != null)
        {
            _chapterMapImage.sprite = InkUiKitAssets.GetChapterMap(_currentChapter);
            _chapterMapImage.enabled = _chapterMapImage.sprite != null;
        }

        if (_chapterTitleLine != null)
        {
            CombatUiFontProvider.SetSegmentedCalligraphyContent(
                _chapterTitleLine,
                ChapterTitles[_currentChapter - 1],
                UiFontRole.HeroTitle,
                26,
                ShuiMoPalette.InkBlack);
        }

        if (_prevChapterBtn != null) _prevChapterBtn.interactable = _currentChapter > 1;
        if (_nextChapterBtn != null) _nextChapterBtn.interactable = _currentChapter < ChapterStages.Length;

        RefreshNodes();
        RefreshDetailBar();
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
        for (int i = 0; i < _nodeViews.Count && i < stages.Length; i++)
        {
            var meta = stages[i];
            var view = _nodeViews[i];

            view.Root.anchorMin = meta.AnchorPosition;
            view.Root.anchorMax = meta.AnchorPosition;
            view.Root.pivot = new Vector2(0.5f, 0.5f);
            view.Root.anchoredPosition = Vector2.zero;

            view.VignetteImage.sprite = InkUiKitAssets.GetStageVignette(_currentChapter, meta.Index);
            view.VignetteImage.enabled = view.VignetteImage.sprite != null;

            bool isSelected = meta.Index == _selectedStageIndex;
            var state = StateFor(meta, highestCleared);
            bool isCleared = state == StageNodeState.Cleared;
            bool isLocked = state == StageNodeState.Locked;

            view.VignetteImage.color = isLocked
                ? new Color(0.75f, 0.72f, 0.68f, 0.56f)
                : Color.white;

            view.GlowImage.enabled = isSelected && view.GlowImage.sprite != null;
            view.ClearedSealObj.SetActive(isCleared);
            view.LockSealObj.SetActive(isLocked);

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
