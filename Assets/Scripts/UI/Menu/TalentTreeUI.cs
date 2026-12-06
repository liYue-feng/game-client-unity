using System;
using System.Collections;
using System.Collections.Generic;
using Game.Gameplay.Onboarding;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨意象天赋树 UI（方案乙 · 写意留白，960x540 参考分辨率，支持横竖屏自适应）：
/// - 淡远山宣纸底 + 顶部回锋返回笔触（back-stroke）+ 小横卷标题（志莽行书“天赋树”+朱砂“悟”印）；
/// - 四条经脉仅保留干净的同列相邻毛笔连线，选中跨支前置节点时以朱砂高亮环提示其前置节点，杜绝线条交叉压字；
/// - 右侧（竖屏为下方）采用竖挂轴装裱 ScrollPanel（scroll-v）展示天赋详情与朱砂“研习”主按钮。
/// </summary>
public class TalentTreeUI : MonoBehaviour
{
    public event Action OnClose;

    private Canvas _canvas;
    private RectTransform _canvasRect;
    private RectTransform _topBar;
    private RectTransform _closeBtnRect;
    private RectTransform _resetBtnRect;
    private RectTransform _stylesBtnRect;
    private RectTransform _titleScrollRect;
    private RectTransform _pointsRect;
    private RectTransform _spentRect;

    private RectTransform _graphContainer;
    private RectTransform _lineLayer;
    private RectTransform _nodeLayer;

    private ScrollPanel _detailScrollPanel;
    private RectTransform _detailScrollRect;
    private Text _detailBranchText;
    private Text _detailNameText;
    private Text _detailLevelText;
    private RawImage _detailDividerImg;
    private Text _detailDescText;
    private Text _detailPrereqText;
    private Text _detailCostText;
    private Button _learnButton;
    private InkButton _learnInkButton;

    private Text _pointsText;
    private Text _spentText;

    private Texture2D _paperTex;
    private Texture2D _branchSpineTex;
    private Texture2D _dividerTex;
    private Sprite _lineSprite;
    private Sprite _prereqRingSprite;
    private Sprite _nodeLearnedSprite;
    private Sprite _nodeLearnedSelSprite;
    private Sprite _nodeMaxSprite;
    private Sprite _nodeMaxSelSprite;
    private Sprite _nodeReadySprite;
    private Sprite _nodeReadySelSprite;
    private Sprite _nodeLockedSprite;
    private Sprite _nodeLockedSelSprite;

    private readonly Dictionary<string, NodeView> _nodeViews = new Dictionary<string, NodeView>();
    private readonly List<NodeView> _nodeViewList = new List<NodeView>();
    private readonly List<EdgeView> _edgeViews = new List<EdgeView>();
    private readonly List<BranchView> _branchViews = new List<BranchView>();
    private string _selectedTalentId;
    private bool _built;
    private Vector2 _lastCanvasSize;

    public string SelectedTalentId => _selectedTalentId;

    private sealed class BranchView
    {
        public string Key;
        public string ShortGlyph;
        public string FullTitle;
        public Color AccentColor;
        public RectTransform SpineRect;
        public RectTransform HeaderRect;
        public List<TalentNode> Nodes;
    }

    private sealed class NodeView
    {
        public TalentNode Node;
        public string BranchKey;
        public int ColumnIndex;
        public int RowIndex;
        public RectTransform RootRect;
        public Image CircleImage;
        public Image PrereqHighlightRing;
        public Button Button;
        public Text NameText;
        public Text LevelText;
    }

    private sealed class EdgeView
    {
        public string FromTalentId;
        public string ToTalentId;
        public RectTransform Rect;
        public Image LineImage;
    }

    public static TalentTreeUI Show(Action onClose = null)
    {
        var existing = FindObjectOfType<TalentTreeUI>();
        if (existing != null)
        {
            if (onClose != null)
            {
                existing.OnClose += onClose;
            }
            return existing;
        }

        var go = new GameObject("TalentTreeUI_Runtime");
        var ui = go.AddComponent<TalentTreeUI>();
        if (onClose != null)
        {
            ui.OnClose += onClose;
        }
        ui.EnsureBuilt();
        return ui;
    }

    public void Close()
    {
        AudioManager.Instance?.PlaySFX("ui_cancel");
        OnClose?.Invoke();
        Destroy(gameObject);
    }

    public void SelectTalent(string talentId)
    {
        if (string.IsNullOrEmpty(talentId) || !_nodeViews.ContainsKey(talentId))
        {
            return;
        }

        _selectedTalentId = talentId;
        RefreshNodes();
        OnboardingHost.ExistingInstance?.NotifyTargetContextChanged();
    }

    public void RefreshLayoutNow()
    {
        ApplyResponsiveLayout();
        RefreshNodes();
    }

    private void Start()
    {
        EnsureBuilt();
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

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        BuildUI();
        OnboardingHost.Instance.PushMenuScreen(
            OnboardingCatalog.TalentTreeScreen,
            this,
            OnboardingHost.HasAffordableUnlockableTalent());
    }

    private void BuildUI()
    {
        var canvasGo = new GameObject("TalentCanvas");
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 100;
        InkUiLayout.EnsureCanvasScaler(canvasGo);
        canvasGo.AddComponent<GraphicRaycaster>();
        _canvasRect = canvasGo.GetComponent<RectTransform>();

        // 宣纸底 + 淡远山背景
        var overlay = new GameObject("Overlay");
        overlay.transform.SetParent(canvasGo.transform, false);
        Stretch(overlay.AddComponent<RectTransform>());
        var overlayImg = overlay.AddComponent<RawImage>();
        _paperTex = InkUiArtFactory.CreateRicePaperTexture(256, 256);
        overlayImg.texture = _paperTex;
        overlayImg.uvRect = new Rect(0f, 0f, 4f, 3f);

        var farGo = new GameObject("TalentFarMountain");
        farGo.transform.SetParent(canvasGo.transform, false);
        Stretch(farGo.AddComponent<RectTransform>());
        var farImg = farGo.AddComponent<Image>();
        farImg.sprite = InkUiKitAssets.GetBackgroundLayer(1, "far");
        farImg.color = new Color(1f, 1f, 1f, 0.24f);
        farImg.raycastTarget = false;
        farImg.enabled = farImg.sprite != null;
        if (farImg.sprite == null && !DeferredGameAssets.IsReady(DeferredGameAssets.UiBackdrop))
        {
            StartCoroutine(LoadFarBackdropAsync(farImg));
        }

        BuildSharedArt();
        BuildTopBar(canvasGo.transform);
        BuildGraphArea(canvasGo.transform);
        BuildDetailScroll(canvasGo.transform);

        PickInitialSelection();
        ApplyResponsiveLayout();
        RefreshNodes();

        TalentManager.Instance.OnTalentChanged += RefreshNodes;
    }

    private void BuildSharedArt()
    {
        _branchSpineTex = InkUiArtFactory.CreateCalligraphyAccentStroke(40, 360, vertical: true, ShuiMoPalette.InkPale, maxAlpha: 0.34f);
        _dividerTex = InkUiArtFactory.CreateInkDividerTexture(256, 10, ShuiMoPalette.InkLight, opacity: 0.78f);
        _lineSprite = InkUiArtFactory.CreateInkBrushLineSprite(128, 12);
        _prereqRingSprite = InkUiArtFactory.CreateTalentNodeCircleSprite(
            96,
            new Color(0f, 0f, 0f, 0f),
            new Color(ShuiMoPalette.Vermillion.r, ShuiMoPalette.Vermillion.g, ShuiMoPalette.Vermillion.b, 0.72f),
            filled: false,
            vermillionCue: false,
            selectedRing: true);

        _nodeLearnedSprite = InkUiArtFactory.CreateTalentNodeCircleSprite(96, ShuiMoPalette.InkDeep, ShuiMoPalette.InkBlack, filled: true, vermillionCue: false, selectedRing: false);
        _nodeLearnedSelSprite = InkUiArtFactory.CreateTalentNodeCircleSprite(96, ShuiMoPalette.InkDeep, ShuiMoPalette.InkBlack, filled: true, vermillionCue: false, selectedRing: true);

        _nodeMaxSprite = InkUiArtFactory.CreateTalentNodeCircleSprite(96, ShuiMoPalette.InkBlack, ShuiMoPalette.BurntSienna, filled: true, vermillionCue: false, selectedRing: false);
        _nodeMaxSelSprite = InkUiArtFactory.CreateTalentNodeCircleSprite(96, ShuiMoPalette.InkBlack, ShuiMoPalette.BurntSienna, filled: true, vermillionCue: false, selectedRing: true);

        _nodeReadySprite = InkUiArtFactory.CreateTalentNodeCircleSprite(96, ShuiMoPalette.AgedPaper, ShuiMoPalette.InkDeep, filled: true, vermillionCue: true, selectedRing: false, accentColor: ShuiMoPalette.Vermillion);
        _nodeReadySelSprite = InkUiArtFactory.CreateTalentNodeCircleSprite(96, ShuiMoPalette.AgedPaper, ShuiMoPalette.InkDeep, filled: true, vermillionCue: true, selectedRing: true, accentColor: ShuiMoPalette.Vermillion);

        var paleFill = new Color(ShuiMoPalette.RicePaper.r, ShuiMoPalette.RicePaper.g, ShuiMoPalette.RicePaper.b, 0.85f);
        _nodeLockedSprite = InkUiArtFactory.CreateTalentNodeCircleSprite(96, paleFill, ShuiMoPalette.InkLight, filled: false, vermillionCue: false, selectedRing: false);
        _nodeLockedSelSprite = InkUiArtFactory.CreateTalentNodeCircleSprite(96, paleFill, ShuiMoPalette.InkLight, filled: false, vermillionCue: false, selectedRing: true);
    }

    private void BuildTopBar(Transform parent)
    {
        var barGo = new GameObject("TopBar");
        barGo.transform.SetParent(parent, false);
        _topBar = barGo.AddComponent<RectTransform>();
        _topBar.anchorMin = new Vector2(0f, 1f);
        _topBar.anchorMax = new Vector2(1f, 1f);
        _topBar.pivot = new Vector2(0.5f, 1f);
        _topBar.anchoredPosition = Vector2.zero;
        _topBar.sizeDelta = new Vector2(0f, 68f);

        var closeBtn = InkButton.Create(barGo.transform, "BtnCloseTalent", "返 回", InkButtonStyle.BackStroke, new Vector2(108f, 38f), Close, CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.RicePaper);
        _closeBtnRect = closeBtn.GetComponent<RectTransform>();

        var resetBtn = InkButton.Create(barGo.transform, "BtnResetTalent", "重置", InkButtonStyle.Secondary, new Vector2(76f, 36f), () =>
        {
            AudioManager.Instance?.PlaySFX("ui_click");
            TalentManager.Instance.ResetAll();
            RefreshNodes();
        }, CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.InkMedium);
        _resetBtnRect = resetBtn.GetComponent<RectTransform>();

        var stylesBtn = InkButton.Create(barGo.transform, "BtnOpenStyles", "流派", InkButtonStyle.Secondary, new Vector2(76f, 36f), () =>
        {
            AudioManager.Instance?.PlaySFX("ui_click");
            StyleScrollUI.Show();
        }, CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.Vermillion);
        _stylesBtnRect = stylesBtn.GetComponent<RectTransform>();

        // 顶部小横卷题眉
        var titleScroll = ScrollPanel.Create(barGo.transform, "TitleScroll", ScrollPanelStyle.WaveFrame, new Vector2(240f, 60f));
        _titleScrollRect = titleScroll.GetComponent<RectTransform>();

        var title = CreateText(titleScroll.ContentRoot, "Title", "天赋树", CombatUiFontProvider.FontSizeTitle, TextAnchor.MiddleCenter, ShuiMoPalette.InkBlack, UiFontRole.HeroTitle);
        title.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        title.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        title.rectTransform.anchoredPosition = new Vector2(-18f, 0f);
        title.rectTransform.sizeDelta = new Vector2(128f, 40f);

        var seal = SealBadge.Create(
            titleScroll.ContentRoot,
            "TalentSeal",
            "悟",
            SealShape.Square,
            new Vector2(32f, 32f),
            CombatUiFontProvider.FontSizeBody,
            solidFill: true,
            sealColor: ShuiMoPalette.Vermillion,
            fontRole: UiFontRole.Calligraphy);
        var sealRt = seal.GetComponent<RectTransform>();
        sealRt.anchorMin = new Vector2(0.5f, 0.5f);
        sealRt.anchorMax = new Vector2(0.5f, 0.5f);
        sealRt.anchoredPosition = new Vector2(58f, 0f);

        _pointsText = CreateText(barGo.transform, "AvailablePoints", string.Empty, CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleRight, ShuiMoPalette.Vermillion, UiFontRole.BodyBold);
        _pointsRect = _pointsText.rectTransform;

        _spentText = CreateText(barGo.transform, "SpentPoints", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleRight, ShuiMoPalette.InkMedium, UiFontRole.Body);
        _spentRect = _spentText.rectTransform;
    }

    private void BuildGraphArea(Transform parent)
    {
        var graphGo = new GameObject("NodeContainer");
        graphGo.transform.SetParent(parent, false);
        _graphContainer = graphGo.AddComponent<RectTransform>();

        var lineLayerGo = new GameObject("BrushConnections");
        lineLayerGo.transform.SetParent(graphGo.transform, false);
        _lineLayer = lineLayerGo.AddComponent<RectTransform>();
        Stretch(_lineLayer);

        var nodeLayerGo = new GameObject("NodesLayer");
        nodeLayerGo.transform.SetParent(graphGo.transform, false);
        _nodeLayer = nodeLayerGo.AddComponent<RectTransform>();
        Stretch(_nodeLayer);

        var branchDefs = new[]
        {
            ("sword", "剑", "剑脉 · 攻伐", ShuiMoPalette.Vermillion),
            ("shield", "盾", "盾脉 · 守御", ShuiMoPalette.FlowerBlue),
            ("speed", "风", "风脉 · 身法", ShuiMoPalette.BurntSienna),
            ("wisdom", "智", "智脉 · 悟道", ShuiMoPalette.InkDeep)
        };

        var grouped = new Dictionary<string, List<TalentNode>>();
        foreach (var def in branchDefs)
        {
            grouped[def.Item1] = new List<TalentNode>();
        }

        foreach (var talent in TalentManager.Instance.AllTalents)
        {
            if (grouped.TryGetValue(talent.branch, out var list))
            {
                list.Add(talent);
            }
        }

        for (int col = 0; col < branchDefs.Length; col++)
        {
            var (key, glyph, fullTitle, accent) = branchDefs[col];
            var nodes = grouped[key];

            var spineGo = new GameObject($"BranchSpine_{key}");
            spineGo.transform.SetParent(_lineLayer, false);
            var spineRt = spineGo.AddComponent<RectTransform>();
            var spineImg = spineGo.AddComponent<RawImage>();
            spineImg.texture = _branchSpineTex;
            spineImg.color = Color.Lerp(ShuiMoPalette.InkPale, accent, 0.22f);
            spineImg.raycastTarget = false;

            var headerGo = new GameObject($"Branch_{key}");
            headerGo.transform.SetParent(_nodeLayer, false);
            var headerRt = headerGo.AddComponent<RectTransform>();
            headerRt.sizeDelta = new Vector2(112f, 32f);
            var headerTxt = CreateText(headerGo.transform, "BranchTitle", glyph, CombatUiFontProvider.FontSizeSubTitle, TextAnchor.MiddleCenter, ShuiMoPalette.InkBlack, UiFontRole.Calligraphy);
            headerTxt.rectTransform.anchoredPosition = new Vector2(-14f, 0f);
            headerTxt.rectTransform.sizeDelta = new Vector2(40f, 32f);

            var tagTxt = CreateText(headerGo.transform, "BranchTag", fullTitle.Substring(fullTitle.Length - 2), CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleLeft, accent, UiFontRole.Body);
            tagTxt.rectTransform.anchoredPosition = new Vector2(22f, -1f);
            tagTxt.rectTransform.sizeDelta = new Vector2(48f, 24f);

            _branchViews.Add(new BranchView
            {
                Key = key,
                ShortGlyph = glyph,
                FullTitle = fullTitle,
                AccentColor = accent,
                SpineRect = spineRt,
                HeaderRect = headerRt,
                Nodes = nodes
            });

            for (int row = 0; row < nodes.Count; row++)
            {
                var node = nodes[row];
                var view = CreateTalentNodeCircle(node, col, row);
                _nodeViews[node.id] = view;
                _nodeViewList.Add(view);
            }
        }

        // 仅绘制干净的同列相邻前置毛笔连线；跨列/跳行前置通过点选时的朱砂高亮环与右侧详情文字清晰标出
        for (int i = 0; i < _nodeViewList.Count; i++)
        {
            var targetView = _nodeViewList[i];
            if (targetView.Node.prerequisites == null) continue;
            for (int p = 0; p < targetView.Node.prerequisites.Count; p++)
            {
                string preId = targetView.Node.prerequisites[p];
                if (!_nodeViews.TryGetValue(preId, out var fromView)) continue;

                bool isDirectVertical = fromView.ColumnIndex == targetView.ColumnIndex &&
                                        targetView.RowIndex == fromView.RowIndex + 1;
                if (!isDirectVertical)
                {
                    continue;
                }

                var edgeGo = new GameObject($"Edge_{preId}_to_{targetView.Node.id}");
                edgeGo.transform.SetParent(_lineLayer, false);
                var edgeRt = edgeGo.AddComponent<RectTransform>();
                edgeRt.anchorMin = new Vector2(0.5f, 0.5f);
                edgeRt.anchorMax = new Vector2(0.5f, 0.5f);
                edgeRt.pivot = new Vector2(0.5f, 0.5f);
                var img = edgeGo.AddComponent<Image>();
                img.sprite = _lineSprite;
                img.raycastTarget = false;

                _edgeViews.Add(new EdgeView
                {
                    FromTalentId = preId,
                    ToTalentId = targetView.Node.id,
                    Rect = edgeRt,
                    LineImage = img
                });
            }
        }
    }

    private NodeView CreateTalentNodeCircle(TalentNode node, int colIndex, int rowIndex)
    {
        var go = new GameObject($"TalentNode_{node.id}");
        go.transform.SetParent(_nodeLayer, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(68f, 84f);

        // 前置高亮朱砂外环（点选跨支节点时提示其前置来源）
        var prereqGo = new GameObject("PrereqHighlightRing");
        prereqGo.transform.SetParent(go.transform, false);
        var prereqRt = prereqGo.AddComponent<RectTransform>();
        prereqRt.anchorMin = new Vector2(0.5f, 1f);
        prereqRt.anchorMax = new Vector2(0.5f, 1f);
        prereqRt.pivot = new Vector2(0.5f, 1f);
        prereqRt.anchoredPosition = new Vector2(0f, 5f);
        prereqRt.sizeDelta = new Vector2(70f, 70f);
        var prereqRing = prereqGo.AddComponent<Image>();
        prereqRing.sprite = _prereqRingSprite;
        prereqRing.raycastTarget = false;
        prereqRing.enabled = false;

        var circleGo = new GameObject("InkCircle");
        circleGo.transform.SetParent(go.transform, false);
        var circleRt = circleGo.AddComponent<RectTransform>();
        circleRt.anchorMin = new Vector2(0.5f, 1f);
        circleRt.anchorMax = new Vector2(0.5f, 1f);
        circleRt.pivot = new Vector2(0.5f, 1f);
        circleRt.anchoredPosition = new Vector2(0f, 0f);
        circleRt.sizeDelta = new Vector2(60f, 60f);
        var circleImg = circleGo.AddComponent<Image>();
        circleImg.sprite = _nodeLockedSprite;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = circleImg;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color32(0xF6, 0xF2, 0xEA, 0xFF);
        colors.pressedColor = new Color32(0xD0, 0xC9, 0xBC, 0xFF);
        colors.fadeDuration = 0.16f;
        btn.colors = colors;

        string talentId = node.id;
        btn.onClick.AddListener(() =>
        {
            AudioManager.Instance?.PlaySFX("ui_click");
            SelectTalent(talentId);
        });

        var nameTxt = CreateText(circleGo.transform, "Name", node.displayName, CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, ShuiMoPalette.InkBlack, UiFontRole.Calligraphy);
        Stretch(nameTxt.rectTransform);
        nameTxt.raycastTarget = false;

        var lvTxt = CreateText(go.transform, "Level", "0/5", CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleCenter, ShuiMoPalette.InkMedium, UiFontRole.Body);
        var lvRt = lvTxt.rectTransform;
        lvRt.anchorMin = new Vector2(0.5f, 0f);
        lvRt.anchorMax = new Vector2(0.5f, 0f);
        lvRt.pivot = new Vector2(0.5f, 0f);
        lvRt.anchoredPosition = new Vector2(0f, 0f);
        lvRt.sizeDelta = new Vector2(68f, 22f);
        lvTxt.raycastTarget = false;

        return new NodeView
        {
            Node = node,
            BranchKey = node.branch,
            ColumnIndex = colIndex,
            RowIndex = rowIndex,
            RootRect = rt,
            CircleImage = circleImg,
            PrereqHighlightRing = prereqRing,
            Button = btn,
            NameText = nameTxt,
            LevelText = lvTxt
        };
    }

    private void BuildDetailScroll(Transform parent)
    {
        _detailScrollPanel = ScrollPanel.Create(parent, "DetailScroll", ScrollPanelStyle.VerticalScroll, new Vector2(316f, 440f));
        _detailScrollRect = _detailScrollPanel.GetComponent<RectTransform>();
        Transform content = _detailScrollPanel.ContentRoot;

        _detailBranchText = CreateText(content, "DetailBranch", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleLeft, ShuiMoPalette.InkMedium, UiFontRole.BodyBold);
        _detailNameText = CreateText(content, "DetailName", string.Empty, CombatUiFontProvider.FontSizeSubTitle, TextAnchor.MiddleLeft, ShuiMoPalette.InkBlack, UiFontRole.Calligraphy);
        _detailLevelText = CreateText(content, "DetailLevel", string.Empty, CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleRight, ShuiMoPalette.Vermillion, UiFontRole.BodyBold);

        var divGo = new GameObject("DetailDivider");
        divGo.transform.SetParent(content, false);
        _detailDividerImg = divGo.AddComponent<RawImage>();
        _detailDividerImg.texture = _dividerTex;
        _detailDividerImg.raycastTarget = false;

        _detailDescText = CreateText(content, "DetailDesc", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.UpperLeft, ShuiMoPalette.InkDeep, UiFontRole.Body);
        _detailDescText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _detailDescText.lineSpacing = 1.25f;

        _detailPrereqText = CreateText(content, "DetailPrereq", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.UpperLeft, ShuiMoPalette.InkMedium, UiFontRole.Body);
        _detailPrereqText.horizontalOverflow = HorizontalWrapMode.Wrap;

        _detailCostText = CreateText(content, "DetailCost", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleLeft, ShuiMoPalette.InkBlack, UiFontRole.BodyBold);

        _learnButton = InkButton.Create(
            content,
            "BtnLearnTalent",
            "研 习",
            InkButtonStyle.PrimaryVermilion,
            new Vector2(204f, 46f),
            HandleLearnSelectedTalent,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.RicePaper);
        _learnInkButton = _learnButton.GetComponent<InkButton>();
    }

    private void HandleLearnSelectedTalent()
    {
        if (string.IsNullOrEmpty(_selectedTalentId))
        {
            return;
        }

        if (TalentManager.Instance.TryUpgradeTalent(_selectedTalentId))
        {
            AudioManager.Instance?.PlaySFX("ui_confirm");
            OnboardingHost.ExistingInstance?.Director.NotifyTalentSpent();
        }
        else
        {
            AudioManager.Instance?.PlaySFX("ui_cancel");
        }

        RefreshNodes();
        OnboardingHost.ExistingInstance?.NotifyTargetContextChanged();
    }

    private void PickInitialSelection()
    {
        var mgr = TalentManager.Instance;
        for (int i = 0; i < mgr.AllTalents.Count; i++)
        {
            if (mgr.AllTalents[i].IsUnlocked)
            {
                _selectedTalentId = mgr.AllTalents[i].id;
                return;
            }
        }

        if (mgr.AllTalents.Count > 0)
        {
            _selectedTalentId = mgr.AllTalents[0].id;
        }
    }

    private void ApplyResponsiveLayout()
    {
        if (_canvasRect == null) return;
        _lastCanvasSize = _canvasRect.rect.size;
        bool portrait = InkUiLayout.IsPortrait(_canvasRect);

        if (portrait)
        {
            _topBar.sizeDelta = new Vector2(0f, 112f);

            AnchorTopLeft(_closeBtnRect, new Vector2(12f, -12f), new Vector2(104f, 38f));
            AnchorTopLeft(_resetBtnRect, new Vector2(124f, -12f), new Vector2(72f, 36f));
            AnchorTopLeft(_stylesBtnRect, new Vector2(204f, -12f), new Vector2(72f, 36f));
            AnchorTopRight(_pointsRect, new Vector2(-16f, -12f), new Vector2(240f, 30f));

            AnchorTopCenter(_titleScrollRect, new Vector2(0f, -48f), new Vector2(240f, 56f));
            AnchorTopRight(_spentRect, new Vector2(-16f, -66f), new Vector2(180f, 24f));

            PlaceCenterOffset(_graphContainer, new Vector2(0f, 96f), new Vector2(512f, 472f));
            LayoutGraphNodes(colSpacing: 120f, firstRowY: 136f, rowSpacing: 98f, headerY: 200f, spineHeight: 368f);

            int scrollW = InkUiLayout.ClampPanelWidth(504, _canvasRect, 16f);
            int scrollH = 264;
            PlaceCenterOffset(_detailScrollRect, new Vector2(0f, -312f), new Vector2(scrollW, scrollH));
            _detailScrollPanel.Configure(ScrollPanelStyle.MountedPanel, new Vector2(scrollW, scrollH));
            LayoutDetailScrollPortrait(scrollW - 72f);
        }
        else
        {
            _topBar.sizeDelta = new Vector2(0f, 68f);

            AnchorTopLeft(_closeBtnRect, new Vector2(16f, -14f), new Vector2(108f, 38f));
            AnchorTopLeft(_resetBtnRect, new Vector2(132f, -15f), new Vector2(76f, 36f));
            AnchorTopLeft(_stylesBtnRect, new Vector2(216f, -15f), new Vector2(76f, 36f));
            AnchorTopCenter(_titleScrollRect, new Vector2(-40f, -4f), new Vector2(244f, 60f));
            AnchorTopRight(_pointsRect, new Vector2(-16f, -8f), new Vector2(240f, 28f));
            AnchorTopRight(_spentRect, new Vector2(-16f, -38f), new Vector2(240f, 22f));

            PlaceCenterOffset(_graphContainer, new Vector2(-164f, -30f), new Vector2(592f, 444f));
            LayoutGraphNodes(colSpacing: 140f, firstRowY: 130f, rowSpacing: 96f, headerY: 194f, spineHeight: 356f);

            const float scrollW = 316f;
            const float scrollH = 440f;
            PlaceCenterOffset(_detailScrollRect, new Vector2(308f, -28f), new Vector2(scrollW, scrollH));
            _detailScrollPanel.Configure(ScrollPanelStyle.VerticalScroll, new Vector2(scrollW, scrollH));
            LayoutDetailScrollLandscape(scrollW - 104f);
        }

        UpdateEdgeGeometry();
    }

    private void LayoutGraphNodes(float colSpacing, float firstRowY, float rowSpacing, float headerY, float spineHeight)
    {
        float startX = -1.5f * colSpacing;
        for (int c = 0; c < _branchViews.Count; c++)
        {
            float colX = startX + c * colSpacing;
            var branch = _branchViews[c];
            PlaceCenterOffset(branch.HeaderRect, new Vector2(colX, headerY), new Vector2(112f, 32f));
            PlaceCenterOffset(branch.SpineRect, new Vector2(colX, firstRowY - rowSpacing * 1.45f), new Vector2(24f, spineHeight));
        }

        for (int i = 0; i < _nodeViewList.Count; i++)
        {
            var view = _nodeViewList[i];
            float x = startX + view.ColumnIndex * colSpacing;
            float y = firstRowY - view.RowIndex * rowSpacing;
            view.RootRect.anchoredPosition = new Vector2(x, y);
        }
    }

    private void UpdateEdgeGeometry()
    {
        for (int i = 0; i < _edgeViews.Count; i++)
        {
            var edge = _edgeViews[i];
            if (!_nodeViews.TryGetValue(edge.FromTalentId, out var fromView) ||
                !_nodeViews.TryGetValue(edge.ToTalentId, out var toView))
            {
                continue;
            }

            Vector2 startPt = fromView.RootRect.anchoredPosition + new Vector2(0f, -44f);
            Vector2 endPt = toView.RootRect.anchoredPosition + new Vector2(0f, 40f);
            PlaceLineSegment(edge.Rect, startPt, endPt, 9f);
        }
    }

    private static void PlaceLineSegment(RectTransform rect, Vector2 start, Vector2 end, float thickness)
    {
        Vector2 delta = end - start;
        float distance = delta.magnitude;
        if (distance < 2f)
        {
            rect.sizeDelta = Vector2.zero;
            return;
        }

        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        rect.anchoredPosition = (start + end) * 0.5f;
        rect.sizeDelta = new Vector2(distance, thickness);
        rect.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void LayoutDetailScrollLandscape(float innerW)
    {
        PlaceCenterOffset(_detailBranchText.rectTransform, new Vector2(0f, 140f), new Vector2(innerW, 24f));
        PlaceCenterOffset(_detailNameText.rectTransform, new Vector2(-40f, 108f), new Vector2(innerW - 80f, 32f));
        PlaceCenterOffset(_detailLevelText.rectTransform, new Vector2(innerW * 0.5f - 44f, 108f), new Vector2(88f, 30f));

        PlaceCenterOffset(_detailDividerImg.rectTransform, new Vector2(0f, 82f), new Vector2(innerW, 8f));
        PlaceCenterOffset(_detailDescText.rectTransform, new Vector2(0f, 32f), new Vector2(innerW, 76f));
        PlaceCenterOffset(_detailPrereqText.rectTransform, new Vector2(0f, -34f), new Vector2(innerW, 44f));
        PlaceCenterOffset(_detailCostText.rectTransform, new Vector2(0f, -76f), new Vector2(innerW, 28f));
        PlaceCenterOffset(_learnButton.GetComponent<RectTransform>(), new Vector2(0f, -132f), new Vector2(Mathf.Min(204f, innerW), 46f));
    }

    private void LayoutDetailScrollPortrait(float innerW)
    {
        PlaceCenterOffset(_detailBranchText.rectTransform, new Vector2(0f, 78f), new Vector2(innerW, 24f));
        PlaceCenterOffset(_detailNameText.rectTransform, new Vector2(-56f, 50f), new Vector2(innerW - 112f, 30f));
        PlaceCenterOffset(_detailLevelText.rectTransform, new Vector2(innerW * 0.5f - 56f, 50f), new Vector2(112f, 30f));

        PlaceCenterOffset(_detailDividerImg.rectTransform, new Vector2(0f, 28f), new Vector2(innerW, 8f));
        PlaceCenterOffset(_detailDescText.rectTransform, new Vector2(-88f, -12f), new Vector2(innerW - 176f, 58f));
        PlaceCenterOffset(_detailPrereqText.rectTransform, new Vector2(-88f, -64f), new Vector2(innerW - 176f, 38f));
        PlaceCenterOffset(_detailCostText.rectTransform, new Vector2(innerW * 0.5f - 82f, -8f), new Vector2(164f, 26f));
        PlaceCenterOffset(_learnButton.GetComponent<RectTransform>(), new Vector2(innerW * 0.5f - 82f, -54f), new Vector2(156f, 44f));
    }

    private void RefreshNodes()
    {
        if (this == null || _pointsText == null)
        {
            return;
        }

        var mgr = TalentManager.Instance;
        _pointsText.text = $"可用天赋点：{mgr.AvailablePoints}";
        if (_spentText != null)
        {
            _spentText.text = $"已投入：{mgr.TotalSpentPoints} 点";
        }

        // 收集当前选中节点的前置节点集合，用于朱砂高亮环提示
        var selectedPrereqs = new HashSet<string>();
        var selectedNode = mgr.AllTalents.Find(t => t.id == _selectedTalentId);
        if (selectedNode?.prerequisites != null)
        {
            for (int i = 0; i < selectedNode.prerequisites.Count; i++)
            {
                selectedPrereqs.Add(selectedNode.prerequisites[i]);
            }
        }

        for (int i = 0; i < _nodeViewList.Count; i++)
        {
            var view = _nodeViewList[i];
            var node = mgr.AllTalents.Find(t => t.id == view.Node.id);
            if (node == null) continue;
            view.Node = node;

            bool isSelected = string.Equals(node.id, _selectedTalentId, StringComparison.Ordinal);
            view.LevelText.text = $"{node.currentLevel}/{node.maxLevel}";

            if (view.PrereqHighlightRing != null)
            {
                view.PrereqHighlightRing.enabled = !isSelected && selectedPrereqs.Contains(node.id);
            }

            if (node.IsMaxLevel)
            {
                view.CircleImage.sprite = isSelected ? _nodeMaxSelSprite : _nodeMaxSprite;
                view.NameText.color = ShuiMoPalette.RicePaper;
                view.LevelText.color = ShuiMoPalette.BurntSienna;
            }
            else if (node.IsUnlocked)
            {
                view.CircleImage.sprite = isSelected ? _nodeLearnedSelSprite : _nodeLearnedSprite;
                view.NameText.color = ShuiMoPalette.RicePaper;
                view.LevelText.color = ShuiMoPalette.InkDeep;
            }
            else if (mgr.CanUnlock(node.id) && mgr.AvailablePoints >= node.costPerLevel)
            {
                view.CircleImage.sprite = isSelected ? _nodeReadySelSprite : _nodeReadySprite;
                view.NameText.color = ShuiMoPalette.InkBlack;
                view.LevelText.color = ShuiMoPalette.Vermillion;
            }
            else if (mgr.CanUnlock(node.id))
            {
                view.CircleImage.sprite = isSelected ? _nodeReadySelSprite : _nodeReadySprite;
                view.NameText.color = ShuiMoPalette.InkDeep;
                view.LevelText.color = ShuiMoPalette.InkMedium;
            }
            else
            {
                view.CircleImage.sprite = isSelected ? _nodeLockedSelSprite : _nodeLockedSprite;
                view.NameText.color = ShuiMoPalette.InkLight;
                view.LevelText.color = ShuiMoPalette.InkLight;
            }
        }

        for (int i = 0; i < _edgeViews.Count; i++)
        {
            var edge = _edgeViews[i];
            var fromNode = mgr.AllTalents.Find(t => t.id == edge.FromTalentId);
            var toNode = mgr.AllTalents.Find(t => t.id == edge.ToTalentId);
            bool activeEdge = fromNode != null && fromNode.IsUnlocked;
            bool bothLearned = activeEdge && toNode != null && toNode.IsUnlocked;
            edge.LineImage.color = bothLearned
                ? ShuiMoPalette.InkBlack
                : activeEdge
                    ? ShuiMoPalette.InkMedium
                    : ShuiMoPalette.InkPale;
        }

        RefreshDetailScroll(mgr);
    }

    private void RefreshDetailScroll(TalentManager mgr)
    {
        if (string.IsNullOrEmpty(_selectedTalentId) && mgr.AllTalents.Count > 0)
        {
            _selectedTalentId = mgr.AllTalents[0].id;
        }

        var node = mgr.AllTalents.Find(t => t.id == _selectedTalentId);
        if (node == null) return;

        var branch = _branchViews.Find(b => b.Key == node.branch);
        _detailBranchText.text = branch != null ? branch.FullTitle : node.branch;
        _detailBranchText.color = branch != null ? branch.AccentColor : ShuiMoPalette.InkMedium;

        _detailNameText.text = node.displayName;
        CombatUiFontProvider.ApplyRole(_detailNameText, UiFontRole.Calligraphy, FontStyle.Bold);
        _detailLevelText.text = $"{node.currentLevel} / {node.maxLevel}";
        _detailLevelText.color = node.IsMaxLevel
            ? ShuiMoPalette.BurntSienna
            : node.IsUnlocked
                ? ShuiMoPalette.Vermillion
                : ShuiMoPalette.InkMedium;

        string effectLine = $"每级效果：{node.description}";
        string totalLine = node.IsUnlocked
            ? $"\n当前修为：已研习 {node.currentLevel} 层"
            : "\n当前修为：尚未研习";
        _detailDescText.text = effectLine + totalLine;

        bool canUnlock = mgr.CanUnlock(node.id);
        if (node.prerequisites == null || node.prerequisites.Count == 0)
        {
            _detailPrereqText.text = "前置要求：无";
            _detailPrereqText.color = ShuiMoPalette.InkMedium;
        }
        else
        {
            var preNames = new List<string>();
            for (int i = 0; i < node.prerequisites.Count; i++)
            {
                var pre = mgr.AllTalents.Find(t => t.id == node.prerequisites[i]);
                if (pre != null)
                {
                    preNames.Add(pre.IsUnlocked ? $"{pre.displayName}（已通）" : pre.displayName);
                }
            }
            _detailPrereqText.text = $"前置要求：{string.Join("、", preNames)}";
            _detailPrereqText.color = canUnlock || node.IsMaxLevel ? ShuiMoPalette.InkMedium : ShuiMoPalette.Vermillion;
        }

        if (node.IsMaxLevel)
        {
            _detailCostText.text = "境界状态：已臻圆满";
            _detailCostText.color = ShuiMoPalette.BurntSienna;
            _learnInkButton.ConfigureStyle(InkButtonStyle.Primary, "已圆满", CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.RicePaper);
            _learnButton.interactable = false;
        }
        else if (!canUnlock)
        {
            _detailCostText.text = $"研习消耗：{node.costPerLevel} 点（前置未通）";
            _detailCostText.color = ShuiMoPalette.InkLight;
            _learnInkButton.ConfigureStyle(InkButtonStyle.Primary, "未解锁", CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.RicePaper);
            _learnButton.interactable = false;
        }
        else if (mgr.AvailablePoints < node.costPerLevel)
        {
            _detailCostText.text = $"研习消耗：{node.costPerLevel} 点（点数不足）";
            _detailCostText.color = ShuiMoPalette.InkLight;
            _learnInkButton.ConfigureStyle(InkButtonStyle.Primary, "研 习", CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.RicePaper);
            _learnButton.interactable = false;
        }
        else
        {
            _detailCostText.text = $"研习消耗：{node.costPerLevel} 天赋点";
            _detailCostText.color = ShuiMoPalette.Vermillion;
            _learnInkButton.ConfigureStyle(InkButtonStyle.PrimaryVermilion, "研 习", CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.RicePaper);
            _learnButton.interactable = true;
        }
    }

    private static Text CreateText(
        Transform parent,
        string name,
        string content,
        int fontSize,
        TextAnchor align,
        Color color,
        UiFontRole role)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var txt = go.AddComponent<Text>();
        txt.text = content;
        txt.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        txt.alignment = align;
        txt.color = color;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        CombatUiFontProvider.ApplyRole(txt, role);
        return txt;
    }

    private static void PlaceCenterOffset(RectTransform rt, Vector2 offset, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = offset;
        rt.sizeDelta = size;
    }

    private static void AnchorTopLeft(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void AnchorTopCenter(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void AnchorTopRight(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private void OnDestroy()
    {
        OnboardingHost.ExistingInstance?.PopMenuScreen(this);

        if (TalentManager.HasInstance)
        {
            TalentManager.CurrentInstance.OnTalentChanged -= RefreshNodes;
        }

        DestroyTexture(ref _paperTex);
        DestroyTexture(ref _branchSpineTex);
        DestroyTexture(ref _dividerTex);
        DestroySprite(ref _lineSprite);
        DestroySprite(ref _prereqRingSprite);
        DestroySprite(ref _nodeLearnedSprite);
        DestroySprite(ref _nodeLearnedSelSprite);
        DestroySprite(ref _nodeMaxSprite);
        DestroySprite(ref _nodeMaxSelSprite);
        DestroySprite(ref _nodeReadySprite);
        DestroySprite(ref _nodeReadySelSprite);
        DestroySprite(ref _nodeLockedSprite);
        DestroySprite(ref _nodeLockedSelSprite);
    }

    private IEnumerator LoadFarBackdropAsync(Image farImg)
    {
        yield return DeferredGameAssets.Ensure(DeferredGameAssets.UiBackdrop);
        if (this == null || !isActiveAndEnabled || farImg == null) yield break;
        farImg.sprite = InkUiKitAssets.GetBackgroundLayer(1, "far");
        farImg.enabled = farImg.sprite != null;
    }

    private static void DestroyTexture(ref Texture2D tex)
    {
        if (tex != null)
        {
            Destroy(tex);
            tex = null;
        }
    }

    private static void DestroySprite(ref Sprite sprite)
    {
        if (sprite != null)
        {
            if (sprite.texture != null) Destroy(sprite.texture);
            Destroy(sprite);
            sprite = null;
        }
    }
}
