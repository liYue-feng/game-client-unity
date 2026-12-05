using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨风格成就录 UI（960x540 参考分辨率，支持横竖屏自适应）：
/// - 保留分类列表结构，去掉整齐方框，每行底部用一笔手绘墨迹分隔；
/// - 进度条使用毛笔笔刷质感；
/// - “领取”做成朱砂篆刻小印（InkButtonStyle.Seal）；
/// - 任何文字均 >= 16px（标题 32、条目标题/按钮 20、正文/进度/奖励 16）。
/// </summary>
public class AchievementUI : MonoBehaviour
{
    public event Action OnClose;

    private Canvas _canvas;
    private RectTransform _canvasRect;
    private RectTransform _listPanelRect;
    private RectTransform _contentRect;
    private Text _summaryText;
    private string _currentCategory = "combat";
    private readonly List<GameObject> _itemObjects = new List<GameObject>();
    private readonly Dictionary<string, InkButton> _tabButtons = new Dictionary<string, InkButton>();

    private Texture2D _paperTex;
    private Texture2D _rowDividerTex;
    private Texture2D _headerDividerTex;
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
        InkUiLayout.EnsureCanvasScaler(canvasGo);
        canvasGo.AddComponent<GraphicRaycaster>();
        _canvasRect = canvasGo.GetComponent<RectTransform>();

        // 宣纸背景
        var overlay = new GameObject("Overlay");
        overlay.transform.SetParent(canvasGo.transform, false);
        var ovRT = overlay.AddComponent<RectTransform>();
        ovRT.anchorMin = Vector2.zero;
        ovRT.anchorMax = Vector2.one;
        ovRT.offsetMin = Vector2.zero;
        ovRT.offsetMax = Vector2.zero;
        var overlayImg = overlay.AddComponent<RawImage>();
        _paperTex = InkUiArtFactory.CreateRicePaperTexture(256, 256);
        overlayImg.texture = _paperTex;
        overlayImg.uvRect = new Rect(0f, 0f, 4f, 3f);

        // 共享水墨分隔笔迹与毛笔进度条纹理
        _rowDividerTex = InkUiArtFactory.CreateInkDividerTexture(512, 10, ShuiMoPalette.InkLight, opacity: 0.72f);
        _headerDividerTex = InkUiArtFactory.CreateInkDividerTexture(512, 10, ShuiMoPalette.InkDeep, opacity: 0.55f);
        _barTrackSprite = InkUiArtFactory.CreateInkBarTrackSprite(360, 16);
        _barFillSprite = InkUiArtFactory.CreateInkBrushBarFillSprite(360, 14);
        _sealSprite = InkUiArtFactory.CreateSealSprite(64, ShuiMoPalette.Vermillion);

        // 返回按钮（次按钮样式：墨字 + 下方一笔淡墨）
        var closeBtn = InkButton.Create(
            canvasGo.transform,
            "BtnCloseAchievement",
            "返回",
            InkButtonStyle.Secondary,
            new Vector2(88f, 36f),
            Close,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        var cRT = closeBtn.GetComponent<RectTransform>();
        cRT.anchorMin = new Vector2(0f, 1f);
        cRT.anchorMax = new Vector2(0f, 1f);
        cRT.pivot = new Vector2(0f, 1f);
        cRT.anchoredPosition = new Vector2(24f, -12f);

        // 标题 + 朱砂方印
        var title = CreateText(canvasGo.transform, "Title", "成就录", CombatUiFontProvider.FontSizeTitle, TextAnchor.MiddleCenter, ShuiMoPalette.InkBlack, UiFontWeight.Bold);
        var tRT = title.rectTransform;
        tRT.anchorMin = new Vector2(0.5f, 1f);
        tRT.anchorMax = new Vector2(0.5f, 1f);
        tRT.pivot = new Vector2(0.5f, 1f);
        tRT.anchoredPosition = new Vector2(-20f, -8f);
        tRT.sizeDelta = new Vector2(144f, 44f);

        CreateHeaderSeal(canvasGo.transform, "AchievementSeal", "铭", new Vector2(64f, -12f));

        // 完成统计
        _summaryText = CreateText(canvasGo.transform, "SummaryText", string.Empty, CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleRight, ShuiMoPalette.InkDeep, UiFontWeight.Bold);
        var sRT = _summaryText.rectTransform;
        sRT.anchorMin = new Vector2(1f, 1f);
        sRT.anchorMax = new Vector2(1f, 1f);
        sRT.pivot = new Vector2(1f, 1f);
        sRT.anchoredPosition = new Vector2(-24f, -14f);
        sRT.sizeDelta = new Vector2(224f, 32f);

        // 分类标签栏（无方框，墨字 + 下方一笔墨迹）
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
            tabRT.anchoredPosition = new Vector2(-192f + i * 128f, -64f);
            tabRT.sizeDelta = new Vector2(104f, 36f);

            var ib = tabGo.AddComponent<InkButton>();
            ib.ConfigureStyle(InkButtonStyle.Secondary, label, CombatUiFontProvider.FontSizeLabel);
            _tabButtons[cat] = ib;

            string targetCategory = cat;
            tabGo.GetComponent<Button>().onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("ui_click");
                _currentCategory = targetCategory;
                RefreshItems();
            });
        }

        // 页签下方一笔轻淡总分隔墨线
        var headerDivGo = new GameObject("HeaderDivider");
        headerDivGo.transform.SetParent(canvasGo.transform, false);
        var hdRt = headerDivGo.AddComponent<RectTransform>();
        hdRt.anchorMin = new Vector2(0.5f, 1f);
        hdRt.anchorMax = new Vector2(0.5f, 1f);
        hdRt.pivot = new Vector2(0.5f, 1f);
        hdRt.anchoredPosition = new Vector2(0f, -104f);
        hdRt.sizeDelta = new Vector2(880f, 8f);
        var hdImg = headerDivGo.AddComponent<RawImage>();
        hdImg.texture = _headerDividerTex;
        hdImg.raycastTarget = false;

        // 滚动列表容器（精确容纳完整 4 行 = 384px，底部留白利落无半行裁切，上下平滑滚动）
        var listPanel = new GameObject("ItemContainer");
        listPanel.transform.SetParent(canvasGo.transform, false);
        _listPanelRect = listPanel.AddComponent<RectTransform>();
        _listPanelRect.anchorMin = new Vector2(0f, 0f);
        _listPanelRect.anchorMax = new Vector2(1f, 1f);
        _listPanelRect.offsetMin = new Vector2(40f, 36f);
        _listPanelRect.offsetMax = new Vector2(-40f, -120f);

        var scroll = listPanel.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 28f;

        var vp = new GameObject("Viewport");
        vp.transform.SetParent(listPanel.transform, false);
        var vpRT = vp.AddComponent<RectTransform>();
        vpRT.anchorMin = Vector2.zero;
        vpRT.anchorMax = Vector2.one;
        vpRT.offsetMin = Vector2.zero;
        vpRT.offsetMax = Vector2.zero;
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
        rt.sizeDelta = new Vector2(36f, 36f);

        var img = sealGo.AddComponent<Image>();
        img.sprite = _sealSprite;

        var txt = CreateText(sealGo.transform, "SealGlyph", glyph, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleCenter, ShuiMoPalette.RicePaper, UiFontWeight.Bold);
        var trt = txt.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;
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
                InkButtonStyle.Secondary,
                kv.Value.buttonText,
                CombatUiFontProvider.FontSizeLabel,
                selected ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkMedium,
                TextAnchor.MiddleCenter,
                selected ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkPale);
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
        const float itemHeight = 88f;
        const float itemSpacing = 8f;
        _contentRect.sizeDelta = new Vector2(0f, items.Count * (itemHeight + itemSpacing));

        for (int i = 0; i < items.Count; i++)
        {
            var go = CreateAchievementItem(_contentRect, items[i], i, itemHeight, itemSpacing);
            _itemObjects.Add(go);
        }
    }

    GameObject CreateAchievementItem(Transform parent, Achievement ach, int index, float itemHeight, float itemSpacing)
    {
        // 无整齐方框：每行透明宣纸留白，仅底部一笔手绘墨迹分隔
        var go = new GameObject($"Ach_{ach.id}");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -index * (itemHeight + itemSpacing));
        rt.sizeDelta = new Vector2(0f, itemHeight);

        // 名称（20px Bold，条目标题标准）
        var nameTxt = CreateText(
            go.transform,
            "Name",
            ach.displayName,
            CombatUiFontProvider.FontSizeLabel,
            TextAnchor.MiddleLeft,
            ach.isCompleted ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkBlack,
            UiFontWeight.Bold);
        var nRT = nameTxt.rectTransform;
        nRT.anchorMin = new Vector2(0f, 1f);
        nRT.anchorMax = new Vector2(0f, 1f);
        nRT.pivot = new Vector2(0f, 1f);
        nRT.anchoredPosition = new Vector2(8f, -10f);
        nRT.sizeDelta = new Vector2(168f, 28f);

        // 描述（16px Regular，紧随名称之后清晰可读）
        var descTxt = CreateText(
            go.transform,
            "Desc",
            ach.description,
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleLeft,
            ShuiMoPalette.InkMedium,
            UiFontWeight.Regular);
        var dRT = descTxt.rectTransform;
        dRT.anchorMin = new Vector2(0f, 1f);
        dRT.anchorMax = new Vector2(1f, 1f);
        dRT.pivot = new Vector2(0f, 1f);
        dRT.offsetMin = new Vector2(184f, -38f);
        dRT.offsetMax = new Vector2(-216f, -12f);

        // 笔刷进度条槽（左半区下部）
        const float barWidth = 440f;
        var barBgGo = new GameObject("ProgressBg");
        barBgGo.transform.SetParent(go.transform, false);
        var bgRT = barBgGo.AddComponent<RectTransform>();
        bgRT.anchorMin = new Vector2(0f, 0f);
        bgRT.anchorMax = new Vector2(0f, 0f);
        bgRT.pivot = new Vector2(0f, 0f);
        bgRT.anchoredPosition = new Vector2(8f, 20f);
        bgRT.sizeDelta = new Vector2(barWidth, 16f);
        var bgImg = barBgGo.AddComponent<Image>();
        bgImg.sprite = _barTrackSprite;

        // 笔刷进度条填充
        var barGo = new GameObject("ProgressFill");
        barGo.transform.SetParent(barBgGo.transform, false);
        var fillRT = barGo.AddComponent<RectTransform>();
        fillRT.anchorMin = new Vector2(0f, 0.5f);
        fillRT.anchorMax = new Vector2(0f, 0.5f);
        fillRT.pivot = new Vector2(0f, 0.5f);
        fillRT.anchoredPosition = new Vector2(3f, 0f);
        fillRT.sizeDelta = new Vector2((barWidth - 6f) * ach.Progress, 12f);
        var fillImg = barGo.AddComponent<Image>();
        fillImg.sprite = _barFillSprite;
        fillImg.color = ach.isCompleted ? ShuiMoPalette.BurntSienna : ShuiMoPalette.Vermillion;

        // 进度数字（16px）
        var progTxt = CreateText(
            go.transform,
            "ProgressText",
            ach.ProgressText,
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleLeft,
            ShuiMoPalette.InkDeep,
            UiFontWeight.Regular);
        var pRT = progTxt.rectTransform;
        pRT.anchorMin = new Vector2(0f, 0f);
        pRT.anchorMax = new Vector2(0f, 0f);
        pRT.pivot = new Vector2(0f, 0f);
        pRT.anchoredPosition = new Vector2(464f, 16f);
        pRT.sizeDelta = new Vector2(128f, 24f);

        // 右侧奖励说明（16px Bold 赭石）
        var rewardTxt = CreateText(
            go.transform,
            "RewardText",
            $"奖励 +{ach.rewardTalentPoints} 点",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleRight,
            ShuiMoPalette.BurntSienna,
            UiFontWeight.Bold);
        var rRT = rewardTxt.rectTransform;
        rRT.anchorMin = new Vector2(1f, 0.5f);
        rRT.anchorMax = new Vector2(1f, 0.5f);
        rRT.pivot = new Vector2(1f, 0.5f);
        rRT.anchoredPosition = new Vector2(-88f, 4f);
        rRT.sizeDelta = new Vector2(128f, 28f);

        // 最右侧：“领取”做成朱砂小印（56x56），已领/进行中显示简明状态
        if (ach.isCompleted && !ach.isClaimed)
        {
            string achId = ach.id;
            var claimBtn = InkButton.Create(
                go.transform,
                "BtnClaim",
                "领取",
                InkButtonStyle.Seal,
                new Vector2(60f, 52f),
                () =>
                {
                    if (AchievementManager.Instance != null && AchievementManager.Instance.ClaimReward(achId))
                    {
                        AudioManager.Instance?.PlaySFX("ui_confirm");
                    }
                    RefreshItems();
                },
                CombatUiFontProvider.FontSizeLabel,
                ShuiMoPalette.RicePaper);
            var cbRT = claimBtn.GetComponent<RectTransform>();
            cbRT.anchorMin = new Vector2(1f, 0.5f);
            cbRT.anchorMax = new Vector2(1f, 0.5f);
            cbRT.pivot = new Vector2(1f, 0.5f);
            cbRT.anchoredPosition = new Vector2(-8f, 4f);
        }
        else
        {
            var statusTxt = CreateText(
                go.transform,
                "Status",
                ach.isClaimed ? "已领取" : "进行中",
                CombatUiFontProvider.FontSizeBody,
                TextAnchor.MiddleRight,
                ach.isClaimed ? ShuiMoPalette.BurntSienna : ShuiMoPalette.InkLight,
                UiFontWeight.Regular);
            var stRT = statusTxt.rectTransform;
            stRT.anchorMin = new Vector2(1f, 0.5f);
            stRT.anchorMax = new Vector2(1f, 0.5f);
            stRT.pivot = new Vector2(1f, 0.5f);
            stRT.anchoredPosition = new Vector2(-8f, 4f);
            stRT.sizeDelta = new Vector2(72f, 28f);
        }

        // 底部一笔手绘墨迹分隔线（彻底去掉整齐方框）
        var divGo = new GameObject("RowInkDivider");
        divGo.transform.SetParent(go.transform, false);
        var divRt = divGo.AddComponent<RectTransform>();
        divRt.anchorMin = new Vector2(0f, 0f);
        divRt.anchorMax = new Vector2(1f, 0f);
        divRt.pivot = new Vector2(0.5f, 0f);
        divRt.offsetMin = new Vector2(4f, 0f);
        divRt.offsetMax = new Vector2(-4f, 8f);
        var divImg = divGo.AddComponent<RawImage>();
        divImg.texture = _rowDividerTex;
        divImg.raycastTarget = false;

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
        txt.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, size);
        txt.alignment = align;
        txt.color = color;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        CombatUiFontProvider.Apply(txt, weight);
        return txt;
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
        if (_rowDividerTex != null) { Destroy(_rowDividerTex); _rowDividerTex = null; }
        if (_headerDividerTex != null) { Destroy(_headerDividerTex); _headerDividerTex = null; }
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
