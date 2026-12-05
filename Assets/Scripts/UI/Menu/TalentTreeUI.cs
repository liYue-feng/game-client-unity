using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨意象天赋树 UI（960x540 参考分辨率，支持横竖屏自适应）：
/// - 彻底摒弃方格卡片与网页后台仪表盘感；
/// - 四条分支各由一笔竖向淡墨贯通，节点呈现为手绘墨圈/印章（已研习浓墨、未解锁淡墨、可研习朱砂提示）；
/// - 节点间以毛笔连线表示前置关系；
/// - 点选节点后在侧边（竖屏为下方）旧纸卷轴中展示详情与“研习”主按钮；
/// - 所有文字均 >= 16px，四分支严格遵循规范色板（墨主调，朱砂/花青/赭石克制点缀）。
/// </summary>
public class TalentTreeUI : MonoBehaviour
{
    public event Action OnClose;

    private Canvas _canvas;
    private RectTransform _canvasRect;
    private RectTransform _topBar;
    private RectTransform _closeBtnRect;
    private RectTransform _resetBtnRect;
    private RectTransform _titleRect;
    private RectTransform _sealRect;
    private RectTransform _pointsRect;
    private RectTransform _spentRect;

    private RectTransform _graphContainer;
    private RectTransform _lineLayer;
    private RectTransform _nodeLayer;

    private GameObject _detailScrollGo;
    private InkPanel _detailPanel;
    private RectTransform _detailScrollRect;
    private RectTransform _topRodRect;
    private RectTransform _bottomRodRect;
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
    private Sprite _sealSprite;
    private Sprite _lineSprite;
    private Sprite _scrollRodSprite;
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
        public float BranchOffsetX;
        public RectTransform RootRect;
        public Image CircleImage;
        public Button Button;
        public Text NameText;
        public Text LevelText;
    }

    private sealed class EdgeView
    {
        public string FromTalentId;
        public string ToTalentId;
        public bool IsBypassArc;
        public RectTransform Rect;
        public Image LineImage;
        public RectTransform SecondRect;
        public Image SecondLineImage;
    }

    /// <summary>在主菜单打开天赋树（复用已有实例）</summary>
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

    /// <summary>点选指定天赋节点以在卷轴中展示详情</summary>
    public void SelectTalent(string talentId)
    {
        if (string.IsNullOrEmpty(talentId) || !_nodeViews.ContainsKey(talentId))
        {
            return;
        }

        _selectedTalentId = talentId;
        RefreshNodes();
    }

    /// <summary>强制按当前画布尺寸重新排布（用于横竖屏切换测试）</summary>
    public void RefreshLayoutNow()
    {
        ApplyResponsiveLayout();
        RefreshNodes();
    }

    void Start()
    {
        EnsureBuilt();
    }

    void LateUpdate()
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
    }

    void BuildUI()
    {
        var canvasGo = new GameObject("TalentCanvas");
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 100;
        InkUiLayout.EnsureCanvasScaler(canvasGo);
        canvasGo.AddComponent<GraphicRaycaster>();
        _canvasRect = canvasGo.GetComponent<RectTransform>();

        // 宣纸底
        var overlay = new GameObject("Overlay");
        overlay.transform.SetParent(canvasGo.transform, false);
        var overlayRT = overlay.AddComponent<RectTransform>();
        overlayRT.anchorMin = Vector2.zero;
        overlayRT.anchorMax = Vector2.one;
        overlayRT.offsetMin = Vector2.zero;
        overlayRT.offsetMax = Vector2.zero;
        var overlayImg = overlay.AddComponent<RawImage>();
        _paperTex = InkUiArtFactory.CreateRicePaperTexture(256, 256);
        overlayImg.texture = _paperTex;
        overlayImg.uvRect = new Rect(0f, 0f, 4f, 3f);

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
        _branchSpineTex = InkUiArtFactory.CreateCalligraphyAccentStroke(40, 360, vertical: true, ShuiMoPalette.InkPale, maxAlpha: 0.42f);
        _dividerTex = InkUiArtFactory.CreateInkDividerTexture(256, 10, ShuiMoPalette.InkLight, opacity: 0.78f);
        _sealSprite = InkUiArtFactory.CreateSealSprite(64, ShuiMoPalette.Vermillion);
        _lineSprite = InkUiArtFactory.CreateInkBrushLineSprite(128, 12);
        _scrollRodSprite = InkUiArtFactory.CreateScrollRodSprite(256, 14);

        // 墨圈/印章四种状态 × 选中/未选中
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
        _topBar.sizeDelta = new Vector2(0f, 64f);

        var closeBtn = InkButton.Create(barGo.transform, "BtnCloseTalent", "返回", InkButtonStyle.Secondary, new Vector2(88f, 36f), Close, CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.InkBlack);
        _closeBtnRect = closeBtn.GetComponent<RectTransform>();

        var resetBtn = InkButton.Create(barGo.transform, "BtnResetTalent", "重置", InkButtonStyle.Secondary, new Vector2(88f, 36f), () =>
        {
            AudioManager.Instance?.PlaySFX("ui_click");
            TalentManager.Instance.ResetAll();
            RefreshNodes();
        }, CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.InkMedium);
        _resetBtnRect = resetBtn.GetComponent<RectTransform>();

        var title = CreateText(barGo.transform, "Title", "天赋树", CombatUiFontProvider.FontSizeTitle, TextAnchor.MiddleCenter, ShuiMoPalette.InkBlack, UiFontWeight.Bold);
        _titleRect = title.rectTransform;

        var sealGo = new GameObject("TalentSeal");
        sealGo.transform.SetParent(barGo.transform, false);
        _sealRect = sealGo.AddComponent<RectTransform>();
        var sealImg = sealGo.AddComponent<Image>();
        sealImg.sprite = _sealSprite;
        var sealTxt = CreateText(sealGo.transform, "SealGlyph", "悟", CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleCenter, ShuiMoPalette.RicePaper, UiFontWeight.Bold);
        Stretch(sealTxt.rectTransform);

        _pointsText = CreateText(barGo.transform, "AvailablePoints", string.Empty, CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleRight, ShuiMoPalette.Vermillion, UiFontWeight.Bold);
        _pointsRect = _pointsText.rectTransform;

        _spentText = CreateText(barGo.transform, "SpentPoints", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleRight, ShuiMoPalette.InkMedium, UiFontWeight.Regular);
        _spentRect = _spentText.rectTransform;
    }

    private void BuildGraphArea(Transform parent)
    {
        var graphGo = new GameObject("NodeContainer");
        graphGo.transform.SetParent(parent, false);
        _graphContainer = graphGo.AddComponent<RectTransform>();

        // 底层：分支竖向墨线 + 前置毛笔连线
        var lineLayerGo = new GameObject("BrushConnections");
        lineLayerGo.transform.SetParent(graphGo.transform, false);
        _lineLayer = lineLayerGo.AddComponent<RectTransform>();
        Stretch(_lineLayer);

        // 上层：分支徽标 + 节点墨圈
        var nodeLayerGo = new GameObject("NodesLayer");
        nodeLayerGo.transform.SetParent(graphGo.transform, false);
        _nodeLayer = nodeLayerGo.AddComponent<RectTransform>();
        Stretch(_nodeLayer);

        // 四条分支：仅用规范色板，以墨为主、朱砂/花青/赭石克制点缀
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

            // 一笔竖向墨线串起整条分支
            var spineGo = new GameObject($"BranchSpine_{key}");
            spineGo.transform.SetParent(_lineLayer, false);
            var spineRt = spineGo.AddComponent<RectTransform>();
            var spineImg = spineGo.AddComponent<RawImage>();
            spineImg.texture = _branchSpineTex;
            spineImg.color = Color.Lerp(ShuiMoPalette.InkPale, accent, 0.22f);
            spineImg.raycastTarget = false;

            // 分支脉名（主字焦墨，极细小点缀色，克制去仪表盘感）
            var headerGo = new GameObject($"Branch_{key}");
            headerGo.transform.SetParent(_nodeLayer, false);
            var headerRt = headerGo.AddComponent<RectTransform>();
            headerRt.sizeDelta = new Vector2(112f, 32f);
            var headerTxt = CreateText(headerGo.transform, "BranchTitle", glyph, CombatUiFontProvider.FontSizeSubTitle, TextAnchor.MiddleCenter, ShuiMoPalette.InkBlack, UiFontWeight.Bold);
            headerTxt.rectTransform.anchoredPosition = new Vector2(-14f, 0f);
            headerTxt.rectTransform.sizeDelta = new Vector2(40f, 32f);

            var tagTxt = CreateText(headerGo.transform, "BranchTag", fullTitle.Substring(fullTitle.Length - 2), CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleLeft, accent, UiFontWeight.Regular);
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
                // 为侧支节点做轻微错落偏移，打破方格僵硬感并让前置连线更清晰
                float offsetX = 0f;
                if (node.id == "sword_blood" || node.id == "shield_regen")
                {
                    offsetX = 20f;
                }
                else if (node.id == "sword_momentum" || node.id == "shield_fortress")
                {
                    offsetX = -12f;
                }

                var view = CreateTalentNodeCircle(node, col, row, offsetX);
                _nodeViews[node.id] = view;
                _nodeViewList.Add(view);
            }
        }

        // 创建所有前置关系的毛笔连线
        for (int i = 0; i < _nodeViewList.Count; i++)
        {
            var targetView = _nodeViewList[i];
            if (targetView.Node.prerequisites == null) continue;
            for (int p = 0; p < targetView.Node.prerequisites.Count; p++)
            {
                string preId = targetView.Node.prerequisites[p];
                if (!_nodeViews.ContainsKey(preId)) continue;

                var edgeGo = new GameObject($"Edge_{preId}_to_{targetView.Node.id}");
                edgeGo.transform.SetParent(_lineLayer, false);
                var edgeRt = edgeGo.AddComponent<RectTransform>();
                edgeRt.anchorMin = new Vector2(0.5f, 0.5f);
                edgeRt.anchorMax = new Vector2(0.5f, 0.5f);
                edgeRt.pivot = new Vector2(0.5f, 0.5f);
                var img = edgeGo.AddComponent<Image>();
                img.sprite = _lineSprite;
                img.raycastTarget = false;

                var fromView = _nodeViews[preId];
                bool isBypass = fromView.ColumnIndex == targetView.ColumnIndex &&
                                (targetView.RowIndex - fromView.RowIndex) > 1;
                RectTransform secondRt = null;
                Image secondImg = null;
                if (isBypass)
                {
                    var seg2Go = new GameObject($"Edge_{preId}_to_{targetView.Node.id}_Seg2");
                    seg2Go.transform.SetParent(_lineLayer, false);
                    secondRt = seg2Go.AddComponent<RectTransform>();
                    secondRt.anchorMin = new Vector2(0.5f, 0.5f);
                    secondRt.anchorMax = new Vector2(0.5f, 0.5f);
                    secondRt.pivot = new Vector2(0.5f, 0.5f);
                    secondImg = seg2Go.AddComponent<Image>();
                    secondImg.sprite = _lineSprite;
                    secondImg.raycastTarget = false;
                }

                _edgeViews.Add(new EdgeView
                {
                    FromTalentId = preId,
                    ToTalentId = targetView.Node.id,
                    IsBypassArc = isBypass,
                    Rect = edgeRt,
                    LineImage = img,
                    SecondRect = secondRt,
                    SecondLineImage = secondImg
                });
            }
        }
    }

    private NodeView CreateTalentNodeCircle(TalentNode node, int colIndex, int rowIndex, float offsetX)
    {
        var go = new GameObject($"TalentNode_{node.id}");
        go.transform.SetParent(_nodeLayer, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(68f, 84f);

        // 墨圈本体（56x56 居中偏上，留出下方清晰等级数字）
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

        // 圈内 2 字天赋名（20px Bold，清晰可读）
        var nameTxt = CreateText(circleGo.transform, "Name", node.displayName, CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, ShuiMoPalette.InkBlack, UiFontWeight.Bold);
        Stretch(nameTxt.rectTransform);
        nameTxt.raycastTarget = false;

        // 圈下等级标（16px，绝不小于 16px）
        var lvTxt = CreateText(go.transform, "Level", "0/5", CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleCenter, ShuiMoPalette.InkMedium, UiFontWeight.Regular);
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
            BranchOffsetX = offsetX,
            RootRect = rt,
            CircleImage = circleImg,
            Button = btn,
            NameText = nameTxt,
            LevelText = lvTxt
        };
    }

    private void BuildDetailScroll(Transform parent)
    {
        _detailScrollGo = new GameObject("DetailScroll");
        _detailScrollGo.transform.SetParent(parent, false);
        _detailScrollRect = _detailScrollGo.AddComponent<RectTransform>();
        _detailPanel = _detailScrollGo.AddComponent<InkPanel>();
        _detailPanel.Configure(312, 424);

        // 卷轴上下墨木轴杆
        var topRodGo = new GameObject("ScrollRodTop");
        topRodGo.transform.SetParent(_detailScrollGo.transform, false);
        _topRodRect = topRodGo.AddComponent<RectTransform>();
        var topRodImg = topRodGo.AddComponent<Image>();
        topRodImg.sprite = _scrollRodSprite;
        topRodImg.raycastTarget = false;

        var botRodGo = new GameObject("ScrollRodBottom");
        botRodGo.transform.SetParent(_detailScrollGo.transform, false);
        _bottomRodRect = botRodGo.AddComponent<RectTransform>();
        var botRodImg = botRodGo.AddComponent<Image>();
        botRodImg.sprite = _scrollRodSprite;
        botRodImg.raycastTarget = false;

        _detailBranchText = CreateText(_detailScrollGo.transform, "DetailBranch", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleLeft, ShuiMoPalette.InkMedium, UiFontWeight.Bold);
        _detailNameText = CreateText(_detailScrollGo.transform, "DetailName", string.Empty, CombatUiFontProvider.FontSizeSubTitle, TextAnchor.MiddleLeft, ShuiMoPalette.InkBlack, UiFontWeight.Bold);
        _detailLevelText = CreateText(_detailScrollGo.transform, "DetailLevel", string.Empty, CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleRight, ShuiMoPalette.Vermillion, UiFontWeight.Bold);

        var divGo = new GameObject("DetailDivider");
        divGo.transform.SetParent(_detailScrollGo.transform, false);
        _detailDividerImg = divGo.AddComponent<RawImage>();
        _detailDividerImg.texture = _dividerTex;
        _detailDividerImg.raycastTarget = false;

        _detailDescText = CreateText(_detailScrollGo.transform, "DetailDesc", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.UpperLeft, ShuiMoPalette.InkDeep, UiFontWeight.Regular);
        _detailDescText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _detailDescText.lineSpacing = 1.25f;

        _detailPrereqText = CreateText(_detailScrollGo.transform, "DetailPrereq", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.UpperLeft, ShuiMoPalette.InkMedium, UiFontWeight.Regular);
        _detailPrereqText.horizontalOverflow = HorizontalWrapMode.Wrap;

        _detailCostText = CreateText(_detailScrollGo.transform, "DetailCost", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleLeft, ShuiMoPalette.InkBlack, UiFontWeight.Bold);

        _learnButton = InkButton.Create(
            _detailScrollGo.transform,
            "BtnLearnTalent",
            "研 习",
            InkButtonStyle.Primary,
            new Vector2(216f, 48f),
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
        }
        else
        {
            AudioManager.Instance?.PlaySFX("ui_cancel");
        }

        RefreshNodes();
    }

    private void PickInitialSelection()
    {
        var mgr = TalentManager.Instance;
        // 优先选中一个已研习或可研习节点，打开即呈现有意义的详情卷轴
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
            // 竖屏 540x960：双层顶部栏 + 上部经脉图 + 下部横向旧纸卷轴
            _topBar.sizeDelta = new Vector2(0f, 104f);

            AnchorTopLeft(_closeBtnRect, new Vector2(16f, -12f), new Vector2(88f, 36f));
            AnchorTopLeft(_resetBtnRect, new Vector2(112f, -12f), new Vector2(88f, 36f));
            AnchorTopRight(_pointsRect, new Vector2(-16f, -12f), new Vector2(240f, 32f));

            AnchorTopCenter(_titleRect, new Vector2(-20f, -52f), new Vector2(144f, 40f));
            AnchorTopCenter(_sealRect, new Vector2(60f, -54f), new Vector2(36f, 36f));
            AnchorTopRight(_spentRect, new Vector2(-16f, -60f), new Vector2(180f, 24f));

            PlaceCenterOffset(_graphContainer, new Vector2(0f, 104f), new Vector2(512f, 480f));
            LayoutGraphNodes(colSpacing: 120f, firstRowY: 144f, rowSpacing: 100f, headerY: 208f, spineHeight: 376f, offsetScale: 0.7f);

            int scrollW = InkUiLayout.ClampPanelWidth(496, _canvasRect, 20f);
            int scrollH = 256;
            PlaceCenterOffset(_detailScrollRect, new Vector2(0f, -312f), new Vector2(scrollW, scrollH));
            _detailPanel.Configure(scrollW, scrollH);
            LayoutDetailScrollPortrait(scrollW, scrollH);
        }
        else
        {
            // 横屏 960x540：单层顶部栏 + 左侧四脉经脉图 + 右侧旧纸卷轴
            _topBar.sizeDelta = new Vector2(0f, 64f);

            AnchorTopLeft(_closeBtnRect, new Vector2(16f, -12f), new Vector2(88f, 36f));
            AnchorTopLeft(_resetBtnRect, new Vector2(112f, -12f), new Vector2(88f, 36f));
            AnchorTopCenter(_titleRect, new Vector2(-20f, -8f), new Vector2(144f, 44f));
            AnchorTopCenter(_sealRect, new Vector2(62f, -12f), new Vector2(36f, 36f));
            AnchorTopRight(_pointsRect, new Vector2(-16f, -6f), new Vector2(240f, 28f));
            AnchorTopRight(_spentRect, new Vector2(-16f, -36f), new Vector2(240f, 22f));

            PlaceCenterOffset(_graphContainer, new Vector2(-164f, -28f), new Vector2(592f, 448f));
            LayoutGraphNodes(colSpacing: 140f, firstRowY: 132f, rowSpacing: 96f, headerY: 196f, spineHeight: 360f, offsetScale: 1f);

            const int scrollW = 312;
            const int scrollH = 424;
            PlaceCenterOffset(_detailScrollRect, new Vector2(308f, -28f), new Vector2(scrollW, scrollH));
            _detailPanel.Configure(scrollW, scrollH);
            LayoutDetailScrollLandscape(scrollW, scrollH);
        }

        UpdateEdgeGeometry();
    }

    private void LayoutGraphNodes(float colSpacing, float firstRowY, float rowSpacing, float headerY, float spineHeight, float offsetScale)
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
            float x = startX + view.ColumnIndex * colSpacing + view.BranchOffsetX * offsetScale;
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

            // 墨圈圆心位于 RootRect 上部 (0, +12)，等级标签在底部 -30..-42
            Vector2 fromCenter = fromView.RootRect.anchoredPosition + new Vector2(0f, 12f);
            Vector2 toCenter = toView.RootRect.anchoredPosition + new Vector2(0f, 12f);

            if (edge.IsBypassArc && edge.SecondRect != null)
            {
                // 同列跨行前置（如 剑锋->饮血、锻体->回生）：绕右侧优雅折线，绝不压过中间节点和数字
                Vector2 startPt = fromCenter + new Vector2(28f, -10f);
                Vector2 elbowPt = new Vector2(Mathf.Max(fromCenter.x, toCenter.x) + 46f, (fromCenter.y + toCenter.y) * 0.5f);
                Vector2 endPt = toCenter + new Vector2(26f, 12f);
                PlaceLineSegment(edge.Rect, startPt, elbowPt, 8f);
                PlaceLineSegment(edge.SecondRect, elbowPt, endPt, 8f);
                continue;
            }

            if (fromView.ColumnIndex == toView.ColumnIndex && toView.RowIndex == fromView.RowIndex + 1)
            {
                // 同列相邻上下节点：从上方等级标签下方出发连至下方墨圈上缘，绝不压数字
                Vector2 startPt = fromView.RootRect.anchoredPosition + new Vector2(0f, -44f);
                Vector2 endPt = toView.RootRect.anchoredPosition + new Vector2(0f, 40f);
                PlaceLineSegment(edge.Rect, startPt, endPt, 9f);
            }
            else
            {
                // 跨列前置（如 剑道->宗师）：从圆缘内缩连接
                Vector2 delta = toCenter - fromCenter;
                float distance = delta.magnitude;
                if (distance < 4f) continue;
                Vector2 dir = delta / distance;
                Vector2 startPt = fromCenter + dir * 30f;
                Vector2 endPt = toCenter - dir * 30f;
                PlaceLineSegment(edge.Rect, startPt, endPt, 9f);
            }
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

    private void LayoutDetailScrollLandscape(int width, int height)
    {
        float halfH = height * 0.5f;
        PlaceCenterOffset(_topRodRect, new Vector2(0f, halfH + 2f), new Vector2(width + 16f, 14f));
        PlaceCenterOffset(_bottomRodRect, new Vector2(0f, -halfH - 2f), new Vector2(width + 16f, 14f));

        float innerW = width - 48f;
        PlaceCenterOffset(_detailBranchText.rectTransform, new Vector2(0f, 168f), new Vector2(innerW, 24f));
        PlaceCenterOffset(_detailNameText.rectTransform, new Vector2(-44f, 132f), new Vector2(innerW - 88f, 36f));
        PlaceCenterOffset(_detailLevelText.rectTransform, new Vector2(innerW * 0.5f - 48f, 132f), new Vector2(96f, 32f));

        PlaceCenterOffset(_detailDividerImg.rectTransform, new Vector2(0f, 104f), new Vector2(innerW, 10f));
        PlaceCenterOffset(_detailDescText.rectTransform, new Vector2(0f, 44f), new Vector2(innerW, 88f));
        PlaceCenterOffset(_detailPrereqText.rectTransform, new Vector2(0f, -32f), new Vector2(innerW, 48f));
        PlaceCenterOffset(_detailCostText.rectTransform, new Vector2(0f, -80f), new Vector2(innerW, 32f));
        PlaceCenterOffset(_learnButton.GetComponent<RectTransform>(), new Vector2(0f, -152f), new Vector2(216f, 48f));
    }

    private void LayoutDetailScrollPortrait(int width, int height)
    {
        float halfH = height * 0.5f;
        PlaceCenterOffset(_topRodRect, new Vector2(0f, halfH + 2f), new Vector2(width + 16f, 14f));
        PlaceCenterOffset(_bottomRodRect, new Vector2(0f, -halfH - 2f), new Vector2(width + 16f, 14f));

        float innerW = width - 48f;
        PlaceCenterOffset(_detailBranchText.rectTransform, new Vector2(0f, 92f), new Vector2(innerW, 24f));
        PlaceCenterOffset(_detailNameText.rectTransform, new Vector2(-56f, 60f), new Vector2(innerW - 112f, 32f));
        PlaceCenterOffset(_detailLevelText.rectTransform, new Vector2(innerW * 0.5f - 56f, 60f), new Vector2(112f, 32f));

        PlaceCenterOffset(_detailDividerImg.rectTransform, new Vector2(0f, 36f), new Vector2(innerW, 10f));
        PlaceCenterOffset(_detailDescText.rectTransform, new Vector2(-96f, -12f), new Vector2(innerW - 192f, 64f));
        PlaceCenterOffset(_detailPrereqText.rectTransform, new Vector2(-96f, -72f), new Vector2(innerW - 192f, 44f));
        PlaceCenterOffset(_detailCostText.rectTransform, new Vector2(innerW * 0.5f - 88f, -10f), new Vector2(176f, 28f));
        PlaceCenterOffset(_learnButton.GetComponent<RectTransform>(), new Vector2(innerW * 0.5f - 88f, -64f), new Vector2(168f, 48f));
    }

    void RefreshNodes()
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

        // 更新所有节点墨圈状态
        for (int i = 0; i < _nodeViewList.Count; i++)
        {
            var view = _nodeViewList[i];
            var node = mgr.AllTalents.Find(t => t.id == view.Node.id);
            if (node == null) continue;
            view.Node = node;

            bool isSelected = string.Equals(node.id, _selectedTalentId, StringComparison.Ordinal);
            view.LevelText.text = $"{node.currentLevel}/{node.maxLevel}";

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

        // 更新前置毛笔连线浓淡
        for (int i = 0; i < _edgeViews.Count; i++)
        {
            var edge = _edgeViews[i];
            var fromNode = mgr.AllTalents.Find(t => t.id == edge.FromTalentId);
            var toNode = mgr.AllTalents.Find(t => t.id == edge.ToTalentId);
            bool activeEdge = fromNode != null && fromNode.IsUnlocked;
            bool bothLearned = activeEdge && toNode != null && toNode.IsUnlocked;
            Color edgeColor = bothLearned
                ? ShuiMoPalette.InkBlack
                : activeEdge
                    ? ShuiMoPalette.InkMedium
                    : ShuiMoPalette.InkPale;
            edge.LineImage.color = edgeColor;
            if (edge.SecondLineImage != null)
            {
                edge.SecondLineImage.color = edgeColor;
            }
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
            _learnInkButton.ConfigureStyle(InkButtonStyle.Primary, "研 习", CombatUiFontProvider.FontSizeLabel, ShuiMoPalette.RicePaper);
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
        UiFontWeight weight)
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
        CombatUiFontProvider.Apply(txt, weight);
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

    void OnDestroy()
    {
        if (TalentManager.HasInstance)
        {
            TalentManager.CurrentInstance.OnTalentChanged -= RefreshNodes;
        }

        DestroyTexture(ref _paperTex);
        DestroyTexture(ref _branchSpineTex);
        DestroyTexture(ref _dividerTex);
        DestroySprite(ref _sealSprite);
        DestroySprite(ref _lineSprite);
        DestroySprite(ref _scrollRodSprite);
        DestroySprite(ref _nodeLearnedSprite);
        DestroySprite(ref _nodeLearnedSelSprite);
        DestroySprite(ref _nodeMaxSprite);
        DestroySprite(ref _nodeMaxSelSprite);
        DestroySprite(ref _nodeReadySprite);
        DestroySprite(ref _nodeReadySelSprite);
        DestroySprite(ref _nodeLockedSprite);
        DestroySprite(ref _nodeLockedSelSprite);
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
