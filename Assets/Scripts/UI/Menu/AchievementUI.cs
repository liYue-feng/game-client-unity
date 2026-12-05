using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨风格成就录UI：按分类展示全部成就、毛笔进度条与天赋点领奖。
/// 支持主菜单打开/关闭及触控滚动，严格遵守 8px 网格与水墨色板规范。
/// </summary>
public class AchievementUI : MonoBehaviour
{
    public event Action OnClose;

    private Canvas _canvas;
    private RectTransform _contentRect;
    private Text _summaryText;
    private string _currentCategory = "combat";
    private readonly List<GameObject> _itemObjects = new List<GameObject>();
    private readonly Dictionary<string, InkButton> _tabButtons = new Dictionary<string, InkButton>();

    private Texture2D _paperTex;
    private Texture2D _cardNormalTex;
    private Texture2D _cardDoneTex;
    private Sprite _barTrackSprite;
    private Sprite _barFillSprite;
    private Sprite _sealSprite;
    private bool _built;

    /// <summary>在主菜单打开成就录（复用已有实例）</summary>
    public static AchievementUI Show(Action onClose = null)
    {
        var existing = FindObjectOfType<AchievementUI>();
        if (existing != null)
        {
            if (onClose != null)
            {
                existing.OnClose += onClose;
            }
            return existing;
        }

        var go = new GameObject("AchievementUI_Runtime");
        var ui = go.AddComponent<AchievementUI>();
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
        RefreshItems();

        var mgr = AchievementManager.Instance;
        if (mgr != null)
        {
            mgr.OnProgressUpdated += HandleAchievementChanged;
            mgr.OnCompleted += HandleAchievementChanged;
        }
    }

    private void HandleAchievementChanged(Achievement _)
    {
        RefreshItems();
    }

    void BuildUI()
    {
        var canvasGo = new GameObject("AchievementCanvas");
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

        // 宣纸背景
        var overlay = new GameObject("Overlay");
        overlay.transform.SetParent(canvasGo.transform, false);
        var ovRT = overlay.AddComponent<RectTransform>();
        ovRT.anchorMin = Vector2.zero;
        ovRT.anchorMax = Vector2.one;
        ovRT.sizeDelta = Vector2.zero;
        var overlayImg = overlay.AddComponent<RawImage>();
        _paperTex = InkUiArtFactory.CreateRicePaperTexture(256, 256);
        overlayImg.texture = _paperTex;
        overlayImg.uvRect = new Rect(0f, 0f, 6f, 4f);

        // 共享水墨卡面与进度条笔刷纹理
        _cardNormalTex = InkUiArtFactory.CreateAgedPaperPanelTexture(512, 104, ShuiMoPalette.AgedPaper, ShuiMoPalette.InkLight, 2.6f);
        _cardDoneTex = InkUiArtFactory.CreateAgedPaperPanelTexture(512, 104, ShuiMoPalette.AgedPaper, ShuiMoPalette.BurntSienna, 3.2f);
        _barTrackSprite = InkUiArtFactory.CreateInkBarTrackSprite(360, 18);
        _barFillSprite = InkUiArtFactory.CreateInkBrushBarFillSprite(360, 16);

        // 返回按钮
        var closeBtn = CreateInkActionButton(canvasGo.transform, "BtnCloseAchievement", "返回", new Vector2(144f, 56f), InkButtonStyle.BrushUnderline);
        var cRT = closeBtn.GetComponent<RectTransform>();
        cRT.anchorMin = new Vector2(0f, 1f);
        cRT.anchorMax = new Vector2(0f, 1f);
        cRT.pivot = new Vector2(0f, 1f);
        cRT.anchoredPosition = new Vector2(40f, -32f);
        closeBtn.onClick.AddListener(Close);

        // 标题 + 朱砂方印
        var title = CreateText(canvasGo.transform, "Title", "成就录", CombatUiFontProvider.FontSizeTitle, TextAnchor.MiddleCenter, ShuiMoPalette.InkBlack, UiFontWeight.Bold);
        var tRT = title.GetComponent<RectTransform>();
        tRT.anchorMin = new Vector2(0.5f, 1f);
        tRT.anchorMax = new Vector2(0.5f, 1f);
        tRT.pivot = new Vector2(0.5f, 1f);
        tRT.anchoredPosition = new Vector2(-24f, -16f);
        tRT.sizeDelta = new Vector2(240f, 80f);

        CreateHeaderSeal(canvasGo.transform, "AchievementSeal", "铭", new Vector2(104f, -32f));

        // 完成统计
        _summaryText = CreateText(canvasGo.transform, "SummaryText", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleRight, ShuiMoPalette.InkDeep, UiFontWeight.Bold);
        var sRT = _summaryText.GetComponent<RectTransform>();
        sRT.anchorMin = new Vector2(1f, 1f);
        sRT.anchorMax = new Vector2(1f, 1f);
        sRT.pivot = new Vector2(1f, 1f);
        sRT.anchoredPosition = new Vector2(-48f, -36f);
        sRT.sizeDelta = new Vector2(360f, 40f);

        // 分类标签栏（8px 网格）
        var tabs = new[]
        {
            ("combat", "战斗"),
            ("collection", "收集"),
            ("survival", "生存"),
            ("mastery", "精通")
        };

        for (int i = 0; i < tabs.Length; i++)
        {
            var (cat, label) = tabs[i];
            var tabGo = new GameObject($"Tab_{cat}");
            tabGo.transform.SetParent(canvasGo.transform, false);
            var tabRT = tabGo.AddComponent<RectTransform>();
            tabRT.anchorMin = new Vector2(0.5f, 1f);
            tabRT.anchorMax = new Vector2(0.5f, 1f);
            tabRT.pivot = new Vector2(0.5f, 1f);
            tabRT.anchoredPosition = new Vector2(-336f + i * 224f, -112f);
            tabRT.sizeDelta = new Vector2(184f, 56f);

            var ib = tabGo.AddComponent<InkButton>();
            ib.ConfigureStyle(InkButtonStyle.BrushUnderlineSubtle, label, CombatUiFontProvider.FontSizeBody);
            _tabButtons[cat] = ib;

            string targetCategory = cat;
            tabGo.GetComponent<Button>().onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("ui_click");
                _currentCategory = targetCategory;
                RefreshItems();
            });
        }

        // 滚动列表容器（1248 x 816）
        var listPanel = new GameObject("ItemContainer");
        listPanel.transform.SetParent(canvasGo.transform, false);
        var pRT = listPanel.AddComponent<RectTransform>();
        pRT.anchorMin = new Vector2(0.5f, 1f);
        pRT.anchorMax = new Vector2(0.5f, 1f);
        pRT.pivot = new Vector2(0.5f, 1f);
        pRT.anchoredPosition = new Vector2(0f, -192f);
        pRT.sizeDelta = new Vector2(1248f, 832f);

        var scroll = listPanel.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 32f;

        var vp = new GameObject("Viewport");
        vp.transform.SetParent(listPanel.transform, false);
        var vpRT = vp.AddComponent<RectTransform>();
        vpRT.anchorMin = Vector2.zero;
        vpRT.anchorMax = Vector2.one;
        vpRT.sizeDelta = Vector2.zero;
        vp.AddComponent<RectMask2D>();

        var content = new GameObject("Content");
        content.transform.SetParent(vp.transform, false);
        _contentRect = content.AddComponent<RectTransform>();
        _contentRect.anchorMin = new Vector2(0f, 1f);
        _contentRect.anchorMax = new Vector2(1f, 1f);
        _contentRect.pivot = new Vector2(0.5f, 1f);
        _contentRect.sizeDelta = new Vector2(0f, 0f);

        scroll.viewport = vpRT;
        scroll.content = _contentRect;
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

    void RefreshItems()
    {
        if (this == null || _contentRect == null)
        {
            return;
        }

        var mgr = AchievementManager.Instance;
        if (mgr == null)
        {
            _summaryText.text = "成就系统未就绪";
            return;
        }

        _summaryText.text = $"已达成：{mgr.CompletedCount}/{mgr.AllAchievements.Count}";

        // 更新标签选中态
        foreach (var kv in _tabButtons)
        {
            bool selected = kv.Key == _currentCategory;
            kv.Value.ConfigureStyle(
                selected ? InkButtonStyle.BrushUnderline : InkButtonStyle.BrushUnderlineSubtle,
                kv.Value.buttonText,
                CombatUiFontProvider.FontSizeBody,
                selected ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkMedium);
        }

        for (int i = 0; i < _itemObjects.Count; i++)
        {
            if (_itemObjects[i] != null)
            {
                Destroy(_itemObjects[i]);
            }
        }
        _itemObjects.Clear();

        var items = mgr.GetByCategory(_currentCategory);
        const float itemHeight = 112f;
        const float itemSpacing = 16f;
        _contentRect.sizeDelta = new Vector2(0f, items.Count * (itemHeight + itemSpacing));

        for (int i = 0; i < items.Count; i++)
        {
            var go = CreateAchievementItem(_contentRect, items[i], i, itemHeight, itemSpacing);
            _itemObjects.Add(go);
        }
    }

    GameObject CreateAchievementItem(Transform parent, Achievement ach, int index, float itemHeight, float itemSpacing)
    {
        var go = new GameObject($"Ach_{ach.id}");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -index * (itemHeight + itemSpacing));
        rt.sizeDelta = new Vector2(0f, itemHeight);

        var bg = go.AddComponent<RawImage>();
        bg.texture = ach.isCompleted ? _cardDoneTex : _cardNormalTex;

        // 名称
        var nameTxt = CreateText(
            go.transform,
            "Name",
            ach.displayName,
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleLeft,
            ach.isCompleted ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkBlack,
            UiFontWeight.Bold);
        var nRT = nameTxt.GetComponent<RectTransform>();
        nRT.anchorMin = new Vector2(0f, 1f);
        nRT.anchorMax = new Vector2(0f, 1f);
        nRT.pivot = new Vector2(0f, 1f);
        nRT.anchoredPosition = new Vector2(32f, -14f);
        nRT.sizeDelta = new Vector2(280f, 40f);

        // 描述
        var descTxt = CreateText(
            go.transform,
            "Desc",
            ach.description,
            CombatUiFontProvider.FontSizeCaption,
            TextAnchor.MiddleLeft,
            ShuiMoPalette.InkMedium,
            UiFontWeight.Regular);
        var dRT = descTxt.GetComponent<RectTransform>();
        dRT.anchorMin = new Vector2(0f, 1f);
        dRT.anchorMax = new Vector2(0f, 1f);
        dRT.pivot = new Vector2(0f, 1f);
        dRT.anchoredPosition = new Vector2(320f, -20f);
        dRT.sizeDelta = new Vector2(560f, 28f);

        // 进度条槽
        const float barWidth = 680f;
        var barBgGo = new GameObject("ProgressBg");
        barBgGo.transform.SetParent(go.transform, false);
        var bgRT = barBgGo.AddComponent<RectTransform>();
        bgRT.anchorMin = new Vector2(0f, 0f);
        bgRT.anchorMax = new Vector2(0f, 0f);
        bgRT.pivot = new Vector2(0f, 0f);
        bgRT.anchoredPosition = new Vector2(32f, 20f);
        bgRT.sizeDelta = new Vector2(barWidth, 20f);
        var bgImg = barBgGo.AddComponent<Image>();
        bgImg.sprite = _barTrackSprite;

        // 笔刷进度条填充
        var barGo = new GameObject("ProgressFill");
        barGo.transform.SetParent(barBgGo.transform, false);
        var fillRT = barGo.AddComponent<RectTransform>();
        fillRT.anchorMin = new Vector2(0f, 0.5f);
        fillRT.anchorMax = new Vector2(0f, 0.5f);
        fillRT.pivot = new Vector2(0f, 0.5f);
        fillRT.anchoredPosition = new Vector2(4f, 0f);
        fillRT.sizeDelta = new Vector2((barWidth - 8f) * ach.Progress, 14f);
        var fillImg = barGo.AddComponent<Image>();
        fillImg.sprite = _barFillSprite;
        fillImg.color = ach.isCompleted ? ShuiMoPalette.BurntSienna : ShuiMoPalette.Vermillion;

        // 进度数字
        var progTxt = CreateText(
            go.transform,
            "ProgressText",
            ach.ProgressText,
            CombatUiFontProvider.FontSizeCaption,
            TextAnchor.MiddleLeft,
            ShuiMoPalette.InkDeep,
            UiFontWeight.Regular);
        var pRT = progTxt.GetComponent<RectTransform>();
        pRT.anchorMin = new Vector2(0f, 0f);
        pRT.anchorMax = new Vector2(0f, 0f);
        pRT.pivot = new Vector2(0f, 0f);
        pRT.anchoredPosition = new Vector2(728f, 18f);
        pRT.sizeDelta = new Vector2(160f, 24f);

        // 右侧奖励文案
        var rewardTxt = CreateText(
            go.transform,
            "RewardText",
            $"奖励 {ach.rewardTalentPoints} 天赋点",
            CombatUiFontProvider.FontSizeCaption,
            TextAnchor.MiddleRight,
            ShuiMoPalette.BurntSienna,
            UiFontWeight.Bold);
        var rRT = rewardTxt.GetComponent<RectTransform>();
        rRT.anchorMin = new Vector2(1f, 1f);
        rRT.anchorMax = new Vector2(1f, 1f);
        rRT.pivot = new Vector2(1f, 1f);
        rRT.anchoredPosition = new Vector2(-32f, -16f);
        rRT.sizeDelta = new Vector2(200f, 28f);

        // 右下角状态/领奖按钮
        if (ach.isCompleted && !ach.isClaimed)
        {
            var claimBtn = CreateInkActionButton(go.transform, "BtnClaim", "领取", new Vector2(128f, 44f), InkButtonStyle.VermillionAccent);
            var cbRT = claimBtn.GetComponent<RectTransform>();
            cbRT.anchorMin = new Vector2(1f, 0f);
            cbRT.anchorMax = new Vector2(1f, 0f);
            cbRT.pivot = new Vector2(1f, 0f);
            cbRT.anchoredPosition = new Vector2(-32f, 16f);
            string achId = ach.id;
            claimBtn.onClick.AddListener(() =>
            {
                if (AchievementManager.Instance != null && AchievementManager.Instance.ClaimReward(achId))
                {
                    AudioManager.Instance?.PlaySFX("ui_confirm");
                }
                RefreshItems();
            });
        }
        else
        {
            var statusTxt = CreateText(
                go.transform,
                "Status",
                ach.isClaimed ? "已领取" : "进行中",
                CombatUiFontProvider.FontSizeCaption,
                TextAnchor.MiddleRight,
                ach.isClaimed ? ShuiMoPalette.BurntSienna : ShuiMoPalette.InkLight,
                UiFontWeight.Regular);
            var stRT = statusTxt.GetComponent<RectTransform>();
            stRT.anchorMin = new Vector2(1f, 0f);
            stRT.anchorMax = new Vector2(1f, 0f);
            stRT.pivot = new Vector2(1f, 0f);
            stRT.anchoredPosition = new Vector2(-32f, 20f);
            stRT.sizeDelta = new Vector2(128f, 28f);
        }

        return go;
    }

    private static Text CreateText(
        Transform parent,
        string name,
        string text,
        int size,
        TextAnchor align,
        Color color,
        UiFontWeight weight)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var txt = go.AddComponent<Text>();
        txt.text = text;
        txt.fontSize = size;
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
        var mgr = AchievementManager.Instance;
        if (mgr != null)
        {
            mgr.OnProgressUpdated -= HandleAchievementChanged;
            mgr.OnCompleted -= HandleAchievementChanged;
        }

        if (_paperTex != null) { Destroy(_paperTex); _paperTex = null; }
        if (_cardNormalTex != null) { Destroy(_cardNormalTex); _cardNormalTex = null; }
        if (_cardDoneTex != null) { Destroy(_cardDoneTex); _cardDoneTex = null; }
        DestroySprite(ref _barTrackSprite);
        DestroySprite(ref _barFillSprite);
        DestroySprite(ref _sealSprite);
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
