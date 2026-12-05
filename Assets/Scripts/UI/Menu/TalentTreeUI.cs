using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨风格天赋树UI：四列分支排布（8px 网格、1920x1080 响应式缩放、旧纸墨边），
/// 支持主菜单直接打开/关闭、手机触控点击研习与重置退还点数。
/// </summary>
public class TalentTreeUI : MonoBehaviour
{
    public event Action OnClose;

    private Canvas _canvas;
    private GameObject _panel;
    private Text _pointsText;
    private Text _spentText;
    private Texture2D _paperTex;
    private Texture2D _nodeNormalTex;
    private Texture2D _nodeUnlockedTex;
    private Texture2D _nodeMaxTex;
    private Texture2D _nodeLockedTex;
    private Sprite _sealSprite;
    private readonly List<NodeView> _nodeViews = new List<NodeView>();
    private bool _built;

    private sealed class NodeView
    {
        public string TalentId;
        public RawImage Background;
        public Button Button;
        public Text NameText;
        public Text LevelText;
        public Text DescText;
        public Text StateText;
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

    void Start()
    {
        EnsureBuilt();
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
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // 宣纸全屏底
        var overlay = new GameObject("Overlay");
        overlay.transform.SetParent(canvasGo.transform, false);
        var overlayRT = overlay.AddComponent<RectTransform>();
        overlayRT.anchorMin = Vector2.zero;
        overlayRT.anchorMax = Vector2.one;
        overlayRT.sizeDelta = Vector2.zero;
        var overlayImg = overlay.AddComponent<RawImage>();
        _paperTex = InkUiArtFactory.CreateRicePaperTexture(256, 256);
        overlayImg.texture = _paperTex;
        overlayImg.uvRect = new Rect(0f, 0f, 6f, 4f);

        // 共享节点纹理（四种水墨状态）
        _nodeNormalTex = InkUiArtFactory.CreateAgedPaperPanelTexture(320, 136, ShuiMoPalette.AgedPaper, ShuiMoPalette.InkDeep, 3.0f);
        _nodeUnlockedTex = InkUiArtFactory.CreateAgedPaperPanelTexture(320, 136, ShuiMoPalette.AgedPaper, ShuiMoPalette.Vermillion, 3.4f);
        _nodeMaxTex = InkUiArtFactory.CreateAgedPaperPanelTexture(320, 136, ShuiMoPalette.AgedPaper, ShuiMoPalette.BurntSienna, 3.8f);
        _nodeLockedTex = InkUiArtFactory.CreateAgedPaperPanelTexture(320, 136, ShuiMoPalette.RicePaper, ShuiMoPalette.InkPale, 2.4f);

        // 顶部返回按钮
        var closeBtn = CreateInkActionButton(canvasGo.transform, "BtnCloseTalent", "返回", new Vector2(144f, 56f), InkButtonStyle.BrushUnderline);
        var closeRT = closeBtn.GetComponent<RectTransform>();
        closeRT.anchorMin = new Vector2(0f, 1f);
        closeRT.anchorMax = new Vector2(0f, 1f);
        closeRT.pivot = new Vector2(0f, 1f);
        closeRT.anchoredPosition = new Vector2(40f, -32f);
        closeBtn.onClick.AddListener(Close);

        // 重置按钮
        var resetBtn = CreateInkActionButton(canvasGo.transform, "BtnResetTalent", "重置天赋", new Vector2(176f, 56f), InkButtonStyle.BrushUnderlineSubtle);
        var resetRT = resetBtn.GetComponent<RectTransform>();
        resetRT.anchorMin = new Vector2(0f, 1f);
        resetRT.anchorMax = new Vector2(0f, 1f);
        resetRT.pivot = new Vector2(0f, 1f);
        resetRT.anchoredPosition = new Vector2(208f, -32f);
        resetBtn.onClick.AddListener(() =>
        {
            AudioManager.Instance?.PlaySFX("ui_click");
            TalentManager.Instance.ResetAll();
            RefreshNodes();
        });

        // 标题 + 朱砂方印
        var title = CreateText(canvasGo.transform, "Title", "天赋树", CombatUiFontProvider.FontSizeTitle, TextAnchor.MiddleCenter, ShuiMoPalette.InkBlack, UiFontWeight.Bold);
        var titleRT = title.GetComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.5f, 1f);
        titleRT.anchorMax = new Vector2(0.5f, 1f);
        titleRT.pivot = new Vector2(0.5f, 1f);
        titleRT.anchoredPosition = new Vector2(-24f, -16f);
        titleRT.sizeDelta = new Vector2(240f, 80f);

        CreateHeaderSeal(canvasGo.transform, "TalentSeal", "悟", new Vector2(104f, -32f));

        // 右上角天赋点统计
        _pointsText = CreateText(canvasGo.transform, "AvailablePoints", string.Empty, CombatUiFontProvider.FontSizeSubTitle, TextAnchor.MiddleRight, ShuiMoPalette.Vermillion, UiFontWeight.Bold);
        var ptRT = _pointsText.GetComponent<RectTransform>();
        ptRT.anchorMin = new Vector2(1f, 1f);
        ptRT.anchorMax = new Vector2(1f, 1f);
        ptRT.pivot = new Vector2(1f, 1f);
        ptRT.anchoredPosition = new Vector2(-48f, -16f);
        ptRT.sizeDelta = new Vector2(400f, 52f);

        _spentText = CreateText(canvasGo.transform, "SpentPoints", string.Empty, CombatUiFontProvider.FontSizeCaption, TextAnchor.MiddleRight, ShuiMoPalette.InkMedium, UiFontWeight.Regular);
        var spRT = _spentText.GetComponent<RectTransform>();
        spRT.anchorMin = new Vector2(1f, 1f);
        spRT.anchorMax = new Vector2(1f, 1f);
        spRT.pivot = new Vector2(1f, 1f);
        spRT.anchoredPosition = new Vector2(-48f, -72f);
        spRT.sizeDelta = new Vector2(400f, 28f);

        // 节点主容器（8px 网格，适配 1920x1080 与 960x540）
        _panel = new GameObject("NodeContainer");
        _panel.transform.SetParent(canvasGo.transform, false);
        var panelRT = _panel.AddComponent<RectTransform>();
        panelRT.anchorMin = new Vector2(0.5f, 0.5f);
        panelRT.anchorMax = new Vector2(0.5f, 0.5f);
        panelRT.anchoredPosition = new Vector2(0f, -40f);
        panelRT.sizeDelta = new Vector2(1800f, 880f);

        BuildTalentNodes();
        RefreshNodes();

        TalentManager.Instance.OnTalentChanged += RefreshNodes;
    }

    private void CreateHeaderSeal(Transform parent, string name, string glyph, Vector2 anchoredPos)
    {
        var sealGo = new GameObject(name);
        sealGo.transform.SetParent(parent, false);
        var rt = sealGo.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(48f, 48f);

        var img = sealGo.AddComponent<Image>();
        _sealSprite = InkUiArtFactory.CreateSealSprite(64, ShuiMoPalette.Vermillion);
        img.sprite = _sealSprite;

        var txt = CreateText(sealGo.transform, "SealGlyph", glyph, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleCenter, ShuiMoPalette.RicePaper, UiFontWeight.Bold);
        var trt = txt.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.sizeDelta = Vector2.zero;
    }

    void BuildTalentNodes()
    {
        var branchOrder = new[]
        {
            ("sword", "剑 · 攻伐", -648f, ShuiMoPalette.Vermillion),
            ("shield", "盾 · 守御", -216f, ShuiMoPalette.FlowerBlue),
            ("speed", "风 · 身法", 216f, ShuiMoPalette.BurntSienna),
            ("wisdom", "智 · 悟道", 648f, ShuiMoPalette.InkBlack)
        };

        var grouped = new Dictionary<string, List<TalentNode>>();
        foreach (var (key, _, _, _) in branchOrder)
        {
            grouped[key] = new List<TalentNode>();
        }

        foreach (var talent in TalentManager.Instance.AllTalents)
        {
            if (grouped.TryGetValue(talent.branch, out var list))
            {
                list.Add(talent);
            }
        }

        const float headerY = 384f;
        const float firstNodeY = 272f;
        const float rowStep = 192f;

        foreach (var (branchKey, branchLabel, colX, branchColor) in branchOrder)
        {
            var header = CreateText(
                _panel.transform,
                $"Branch_{branchKey}",
                branchLabel,
                CombatUiFontProvider.FontSizeSubTitle,
                TextAnchor.MiddleCenter,
                branchColor,
                UiFontWeight.Bold);
            var hRT = header.GetComponent<RectTransform>();
            hRT.anchoredPosition = new Vector2(colX, headerY);
            hRT.sizeDelta = new Vector2(368f, 48f);

            var nodes = grouped[branchKey];
            for (int i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                var pos = new Vector2(colX, firstNodeY - i * rowStep);
                var view = CreateTalentNodeUI(node, pos);
                _nodeViews.Add(view);
            }
        }
    }

    NodeView CreateTalentNodeUI(TalentNode node, Vector2 position)
    {
        var go = new GameObject($"TalentNode_{node.id}");
        go.transform.SetParent(_panel.transform, false);

        var rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = position;
        rt.sizeDelta = new Vector2(384f, 160f);

        var bg = go.AddComponent<RawImage>();
        bg.texture = _nodeNormalTex;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = bg;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color32(0xF2, 0xEC, 0xE0, 0xFF);
        colors.pressedColor = new Color32(0xC9, 0xC3, 0xB8, 0xFF);
        colors.disabledColor = new Color32(0xFF, 0xFF, 0xFF, 0xE0);
        colors.fadeDuration = 0.18f;
        btn.colors = colors;

        string talentId = node.id;
        btn.onClick.AddListener(() =>
        {
            if (TalentManager.Instance.TryUpgradeTalent(talentId))
            {
                AudioManager.Instance?.PlaySFX("ui_confirm");
            }
            else
            {
                AudioManager.Instance?.PlaySFX("ui_cancel");
            }
            RefreshNodes();
        });

        // 名称（左上）
        var nameTxt = CreateText(go.transform, "Name", node.displayName, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleLeft, ShuiMoPalette.InkBlack, UiFontWeight.Bold);
        var nameRT = nameTxt.GetComponent<RectTransform>();
        nameRT.anchorMin = new Vector2(0f, 1f);
        nameRT.anchorMax = new Vector2(0f, 1f);
        nameRT.pivot = new Vector2(0f, 1f);
        nameRT.anchoredPosition = new Vector2(24f, -16f);
        nameRT.sizeDelta = new Vector2(200f, 36f);

        // 等级（右上）
        var lvTxt = CreateText(go.transform, "Level", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleRight, ShuiMoPalette.InkMedium, UiFontWeight.Bold);
        var lvRT = lvTxt.GetComponent<RectTransform>();
        lvRT.anchorMin = new Vector2(1f, 1f);
        lvRT.anchorMax = new Vector2(1f, 1f);
        lvRT.pivot = new Vector2(1f, 1f);
        lvRT.anchoredPosition = new Vector2(-24f, -16f);
        lvRT.sizeDelta = new Vector2(120f, 36f);

        // 效果描述（中部）
        var descTxt = CreateText(go.transform, "Desc", node.description, CombatUiFontProvider.FontSizeCaption, TextAnchor.MiddleLeft, ShuiMoPalette.InkDeep, UiFontWeight.Regular);
        var descRT = descTxt.GetComponent<RectTransform>();
        descRT.anchorMin = new Vector2(0f, 0.5f);
        descRT.anchorMax = new Vector2(1f, 0.5f);
        descRT.offsetMin = new Vector2(24f, -20f);
        descRT.offsetMax = new Vector2(-24f, 16f);

        // 状态提示（底部）
        var stateTxt = CreateText(go.transform, "State", string.Empty, CombatUiFontProvider.FontSizeCaption, TextAnchor.MiddleLeft, ShuiMoPalette.InkLight, UiFontWeight.Regular);
        var stRT = stateTxt.GetComponent<RectTransform>();
        stRT.anchorMin = new Vector2(0f, 0f);
        stRT.anchorMax = new Vector2(1f, 0f);
        stRT.pivot = new Vector2(0.5f, 0f);
        stRT.offsetMin = new Vector2(24f, 16f);
        stRT.offsetMax = new Vector2(-24f, 44f);

        return new NodeView
        {
            TalentId = node.id,
            Background = bg,
            Button = btn,
            NameText = nameTxt,
            LevelText = lvTxt,
            DescText = descTxt,
            StateText = stateTxt
        };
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
            _spentText.text = $"已研习投入：{mgr.TotalSpentPoints} 点";
        }

        for (int i = 0; i < _nodeViews.Count; i++)
        {
            var view = _nodeViews[i];
            var node = mgr.AllTalents.Find(t => t.id == view.TalentId);
            if (node == null) continue;

            view.LevelText.text = $"{node.currentLevel}/{node.maxLevel}";

            if (node.IsMaxLevel)
            {
                view.Background.texture = _nodeMaxTex;
                view.NameText.color = ShuiMoPalette.BurntSienna;
                view.LevelText.color = ShuiMoPalette.BurntSienna;
                view.DescText.color = ShuiMoPalette.InkDeep;
                view.StateText.text = "已臻圆满";
                view.StateText.color = ShuiMoPalette.BurntSienna;
                view.Button.interactable = false;
            }
            else if (mgr.CanUnlock(node.id))
            {
                bool enoughPoints = mgr.AvailablePoints >= node.costPerLevel;
                view.Background.texture = node.IsUnlocked ? _nodeUnlockedTex : _nodeNormalTex;
                view.NameText.color = node.IsUnlocked ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkBlack;
                view.LevelText.color = node.IsUnlocked ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkDeep;
                view.DescText.color = ShuiMoPalette.InkDeep;
                view.StateText.text = enoughPoints ? $"点击研习（消耗 {node.costPerLevel} 点）" : "天赋点不足";
                view.StateText.color = enoughPoints ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkLight;
                view.Button.interactable = enoughPoints;
            }
            else
            {
                view.Background.texture = _nodeLockedTex;
                view.NameText.color = ShuiMoPalette.InkLight;
                view.LevelText.color = ShuiMoPalette.InkLight;
                view.DescText.color = ShuiMoPalette.InkLight;
                view.StateText.text = BuildPrerequisiteHint(mgr, node);
                view.StateText.color = ShuiMoPalette.InkLight;
                view.Button.interactable = false;
            }
        }
    }

    private static string BuildPrerequisiteHint(TalentManager mgr, TalentNode node)
    {
        if (node.prerequisites == null || node.prerequisites.Count == 0)
        {
            return "未解锁";
        }

        var missing = new List<string>();
        for (int i = 0; i < node.prerequisites.Count; i++)
        {
            var pre = mgr.AllTalents.Find(t => t.id == node.prerequisites[i]);
            if (pre != null && !pre.IsUnlocked)
            {
                missing.Add(pre.displayName);
            }
        }

        return missing.Count > 0 ? $"前置：{string.Join("、", missing)}" : "未解锁";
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
        txt.fontSize = fontSize;
        txt.alignment = align;
        txt.color = color;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        CombatUiFontProvider.Apply(txt, weight);
        return txt;
    }

    private static Button CreateInkActionButton(
        Transform parent,
        string name,
        string label,
        Vector2 size,
        InkButtonStyle style)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = size;
        var ib = go.AddComponent<InkButton>();
        ib.ConfigureStyle(style, label, CombatUiFontProvider.FontSizeBody);
        return go.GetComponent<Button>();
    }

    void OnDestroy()
    {
        if (TalentManager.HasInstance)
        {
            TalentManager.CurrentInstance.OnTalentChanged -= RefreshNodes;
        }

        DestroyTexture(ref _paperTex);
        DestroyTexture(ref _nodeNormalTex);
        DestroyTexture(ref _nodeUnlockedTex);
        DestroyTexture(ref _nodeMaxTex);
        DestroyTexture(ref _nodeLockedTex);
        if (_sealSprite != null)
        {
            if (_sealSprite.texture != null) Destroy(_sealSprite.texture);
            Destroy(_sealSprite);
            _sealSprite = null;
        }
    }

    private static void DestroyTexture(ref Texture2D tex)
    {
        if (tex != null)
        {
            Destroy(tex);
            tex = null;
        }
    }
}
