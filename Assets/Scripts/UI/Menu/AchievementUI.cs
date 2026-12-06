using System;
using System.Collections;
using System.Collections.Generic;
using Game.Gameplay.Onboarding;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨风格成就录 UI（方案乙 · 写意留白，960x540 参考分辨率）：
/// - 淡远山宣纸底 + 回锋返回笔触（back-stroke）+ 小横卷标题（志莽行书“成就录”+朱砂“铭”印）；
/// - 列表置入装裱画框 ScrollPanel（panel-mounted），每行以一笔手绘墨迹分隔；
/// - 进度条使用 UIKit 毛笔笔刷素材（bar-track + bar-hp/bar-exp）；
/// - “领取”按钮采用朱砂篆刻方印（InkButtonStyle.Seal）；所有文字均 >= 16px。
/// </summary>
public class AchievementUI : MonoBehaviour
{
    public event Action OnClose;

    private Canvas _canvas;
    private RectTransform _canvasRect;
    private RectTransform _contentRect;
    private Text _summaryText;
    private string _currentCategory = "combat";
    private readonly List<GameObject> _itemObjects = new List<GameObject>();
    private readonly Dictionary<string, InkButton> _tabButtons = new Dictionary<string, InkButton>();

    private Texture2D _paperTex;
    private Texture2D _rowDividerTex;
    private Texture2D _headerDividerTex;
    private Sprite _fallbackBarTrack;
    private Sprite _fallbackBarFill;
    private bool _built;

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

    private void Start()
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
        OnboardingHost.Instance.PushMenuScreen(OnboardingCatalog.AchievementsScreen, this);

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

    private void BuildUI()
    {
        var canvasGo = new GameObject("AchievementCanvas");
        canvasGo.transform.SetParent(transform, false);
        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 100;
        InkUiLayout.EnsureCanvasScaler(canvasGo);
        canvasGo.AddComponent<GraphicRaycaster>();
        _canvasRect = canvasGo.GetComponent<RectTransform>();

        // 宣纸背景 + 淡远山
        var overlay = new GameObject("Overlay");
        overlay.transform.SetParent(canvasGo.transform, false);
        Stretch(overlay.AddComponent<RectTransform>());
        var overlayImg = overlay.AddComponent<RawImage>();
        _paperTex = InkUiArtFactory.CreateRicePaperTexture(256, 256);
        overlayImg.texture = _paperTex;
        overlayImg.uvRect = new Rect(0f, 0f, 4f, 3f);

        var farGo = new GameObject("AchievementFarMountain");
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

        _rowDividerTex = InkUiArtFactory.CreateInkDividerTexture(512, 10, ShuiMoPalette.InkLight, opacity: 0.72f);
        _headerDividerTex = InkUiArtFactory.CreateInkDividerTexture(512, 10, ShuiMoPalette.InkDeep, opacity: 0.55f);
        if (InkUiKitAssets.BarTrack == null)
        {
            _fallbackBarTrack = InkUiArtFactory.CreateInkBarTrackSprite(360, 16);
        }
        if (InkUiKitAssets.BarHp == null)
        {
            _fallbackBarFill = InkUiArtFactory.CreateInkBrushBarFillSprite(360, 14);
        }

        // 左上回锋返回笔触
        var closeBtn = InkButton.Create(
            canvasGo.transform,
            "BtnCloseAchievement",
            "返 回",
            InkButtonStyle.BackStroke,
            new Vector2(108f, 38f),
            Close,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.RicePaper);
        var cRT = closeBtn.GetComponent<RectTransform>();
        cRT.anchorMin = new Vector2(0f, 1f);
        cRT.anchorMax = new Vector2(0f, 1f);
        cRT.pivot = new Vector2(0f, 1f);
        cRT.anchoredPosition = new Vector2(20f, -14f);

        // 顶部小横卷题眉 + 志莽行书“成就录” + 朱砂“铭”印
        var titleScroll = ScrollPanel.Create(canvasGo.transform, "TitleScroll", ScrollPanelStyle.WaveFrame, new Vector2(248f, 60f));
        var tsRt = titleScroll.GetComponent<RectTransform>();
        tsRt.anchorMin = new Vector2(0.5f, 1f);
        tsRt.anchorMax = new Vector2(0.5f, 1f);
        tsRt.pivot = new Vector2(0.5f, 1f);
        tsRt.anchoredPosition = new Vector2(0f, -4f);

        var title = CreateText(titleScroll.ContentRoot, "Title", "成就录", CombatUiFontProvider.FontSizeTitle, TextAnchor.MiddleCenter, ShuiMoPalette.InkBlack, UiFontRole.HeroTitle);
        title.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        title.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        title.rectTransform.anchoredPosition = new Vector2(-18f, 0f);
        title.rectTransform.sizeDelta = new Vector2(128f, 40f);

        var seal = SealBadge.Create(
            titleScroll.ContentRoot,
            "AchievementSeal",
            "铭",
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

        // 完成统计
        _summaryText = CreateText(canvasGo.transform, "SummaryText", string.Empty, CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleRight, ShuiMoPalette.InkDeep, UiFontRole.BodyBold);
        var sRT = _summaryText.rectTransform;
        sRT.anchorMin = new Vector2(1f, 1f);
        sRT.anchorMax = new Vector2(1f, 1f);
        sRT.pivot = new Vector2(1f, 1f);
        sRT.anchoredPosition = new Vector2(-24f, -18f);
        sRT.sizeDelta = new Vector2(224f, 32f);

        // 装裱画框主面板（容纳分类页签 + 滚动成就列表）
        var mountedPanel = ScrollPanel.Create(canvasGo.transform, "AchievementMountPanel", ScrollPanelStyle.MountedPanel, new Vector2(888f, 452f));
        var mpRt = mountedPanel.GetComponent<RectTransform>();
        mpRt.anchorMin = new Vector2(0.5f, 0.5f);
        mpRt.anchorMax = new Vector2(0.5f, 0.5f);
        mpRt.pivot = new Vector2(0.5f, 0.5f);
        mpRt.anchoredPosition = new Vector2(0f, -26f);

        Transform inner = mountedPanel.ContentRoot;

        // 分类标签栏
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
            tabGo.transform.SetParent(inner, false);
            var tabRT = tabGo.AddComponent<RectTransform>();
            tabRT.anchorMin = new Vector2(0.5f, 1f);
            tabRT.anchorMax = new Vector2(0.5f, 1f);
            tabRT.pivot = new Vector2(0.5f, 1f);
            tabRT.anchoredPosition = new Vector2(-192f + i * 128f, -2f);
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

        // 页签下分隔墨线
        var headerDivGo = new GameObject("HeaderDivider");
        headerDivGo.transform.SetParent(inner, false);
        var hdRt = headerDivGo.AddComponent<RectTransform>();
        hdRt.anchorMin = new Vector2(0.5f, 1f);
        hdRt.anchorMax = new Vector2(0.5f, 1f);
        hdRt.pivot = new Vector2(0.5f, 1f);
        hdRt.anchoredPosition = new Vector2(0f, -42f);
        hdRt.sizeDelta = new Vector2(740f, 8f);
        var hdImg = headerDivGo.AddComponent<RawImage>();
        hdImg.texture = _headerDividerTex;
        hdImg.raycastTarget = false;

        // 滚动列表容器
        var listPanel = new GameObject("ItemContainer");
        listPanel.transform.SetParent(inner, false);
        var listPanelRect = listPanel.AddComponent<RectTransform>();
        listPanelRect.anchorMin = new Vector2(0f, 0f);
        listPanelRect.anchorMax = new Vector2(1f, 1f);
        listPanelRect.offsetMin = new Vector2(8f, 4f);
        listPanelRect.offsetMax = new Vector2(-8f, -54f);

        var scroll = listPanel.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 28f;

        var vp = new GameObject("Viewport");
        vp.transform.SetParent(listPanel.transform, false);
        var vpRT = vp.AddComponent<RectTransform>();
        Stretch(vpRT);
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

    private void RefreshItems()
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
        const float itemHeight = 82f;
        const float itemSpacing = 6f;
        _contentRect.sizeDelta = new Vector2(0f, items.Count * (itemHeight + itemSpacing));

        for (int i = 0; i < items.Count; i++)
        {
            var go = CreateAchievementItem(_contentRect, items[i], i, itemHeight, itemSpacing, mgr.IsOnline);
            _itemObjects.Add(go);
        }
    }

    private GameObject CreateAchievementItem(Transform parent, Achievement ach, int index, float itemHeight, float itemSpacing, bool online)
    {
        var go = new GameObject($"Ach_{ach.id}");
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -index * (itemHeight + itemSpacing));
        rt.sizeDelta = new Vector2(0f, itemHeight);

        var nameTxt = CreateText(
            go.transform,
            "Name",
            ach.displayName,
            CombatUiFontProvider.FontSizeLabel,
            TextAnchor.MiddleLeft,
            ach.isCompleted ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkBlack,
            UiFontRole.Calligraphy);
        var nRT = nameTxt.rectTransform;
        nRT.anchorMin = new Vector2(0f, 1f);
        nRT.anchorMax = new Vector2(0f, 1f);
        nRT.pivot = new Vector2(0f, 1f);
        nRT.anchoredPosition = new Vector2(8f, -8f);
        nRT.sizeDelta = new Vector2(156f, 26f);

        var descTxt = CreateText(
            go.transform,
            "Desc",
            ach.description,
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleLeft,
            ShuiMoPalette.InkMedium,
            UiFontRole.Body);
        var dRT = descTxt.rectTransform;
        dRT.anchorMin = new Vector2(0f, 1f);
        dRT.anchorMax = new Vector2(1f, 1f);
        dRT.pivot = new Vector2(0f, 1f);
        dRT.offsetMin = new Vector2(170f, -34f);
        dRT.offsetMax = new Vector2(-196f, -10f);

        // UIKit 毛笔进度条
        const float barWidth = 376f;
        var barBgGo = new GameObject("ProgressBg");
        barBgGo.transform.SetParent(go.transform, false);
        var bgRT = barBgGo.AddComponent<RectTransform>();
        bgRT.anchorMin = new Vector2(0f, 0f);
        bgRT.anchorMax = new Vector2(0f, 0f);
        bgRT.pivot = new Vector2(0f, 0f);
        bgRT.anchoredPosition = new Vector2(8f, 18f);
        bgRT.sizeDelta = new Vector2(barWidth, 16f);
        var bgImg = barBgGo.AddComponent<Image>();
        bgImg.sprite = InkUiKitAssets.BarTrack ?? _fallbackBarTrack;
        bgImg.color = InkUiKitAssets.BarTrack != null
            ? new Color(0.55f, 0.52f, 0.48f, 0.55f)
            : Color.white;

        var barGo = new GameObject("ProgressFill");
        barGo.transform.SetParent(barBgGo.transform, false);
        var fillRT = barGo.AddComponent<RectTransform>();
        fillRT.anchorMin = new Vector2(0f, 0.5f);
        fillRT.anchorMax = new Vector2(0f, 0.5f);
        fillRT.pivot = new Vector2(0f, 0.5f);
        fillRT.anchoredPosition = new Vector2(2f, 0f);
        fillRT.sizeDelta = new Vector2((barWidth - 4f) * ach.Progress, 14f);
        var fillImg = barGo.AddComponent<Image>();
        Sprite kitFill = ach.isCompleted ? InkUiKitAssets.BarExp : InkUiKitAssets.BarHp;
        if (kitFill != null)
        {
            fillImg.sprite = kitFill;
            fillImg.color = Color.white;
        }
        else
        {
            fillImg.sprite = _fallbackBarFill;
            fillImg.color = ach.isCompleted ? ShuiMoPalette.BurntSienna : ShuiMoPalette.Vermillion;
        }

        var progTxt = CreateText(
            go.transform,
            "ProgressText",
            ach.ProgressText,
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleLeft,
            ShuiMoPalette.InkDeep,
            UiFontRole.Body);
        var pRT = progTxt.rectTransform;
        pRT.anchorMin = new Vector2(0f, 0f);
        pRT.anchorMax = new Vector2(0f, 0f);
        pRT.pivot = new Vector2(0f, 0f);
        pRT.anchoredPosition = new Vector2(396f, 14f);
        pRT.sizeDelta = new Vector2(120f, 24f);

        bool titleOnly = online && !ach.IsServerAwarded;
        var rewardTxt = CreateText(
            go.transform,
            "RewardText",
            titleOnly ? "在线仅称号" : $"奖励 +{ach.rewardTalentPoints} 点",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleRight,
            ShuiMoPalette.BurntSienna,
            titleOnly ? UiFontRole.Calligraphy : UiFontRole.BodyBold);
        var rRT = rewardTxt.rectTransform;
        rRT.anchorMin = new Vector2(1f, 0.5f);
        rRT.anchorMax = new Vector2(1f, 0.5f);
        rRT.pivot = new Vector2(1f, 0.5f);
        rRT.anchoredPosition = new Vector2(-84f, 4f);
        rRT.sizeDelta = new Vector2(120f, 28f);

        if (!online && ach.isCompleted && !ach.isClaimed)
        {
            string achId = ach.id;
            var claimBtn = InkButton.Create(
                go.transform,
                "BtnClaim",
                "领取",
                InkButtonStyle.Seal,
                new Vector2(58f, 48f),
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
                titleOnly && ach.isCompleted ? "已达成" : ach.isClaimed ? (online ? "已到账" : "已领取") : "进行中",
                CombatUiFontProvider.FontSizeBody,
                TextAnchor.MiddleRight,
                ach.isClaimed ? ShuiMoPalette.BurntSienna : ShuiMoPalette.InkLight,
                UiFontRole.Body);
            var stRT = statusTxt.rectTransform;
            stRT.anchorMin = new Vector2(1f, 0.5f);
            stRT.anchorMax = new Vector2(1f, 0.5f);
            stRT.pivot = new Vector2(1f, 0.5f);
            stRT.anchoredPosition = new Vector2(-8f, 4f);
            stRT.sizeDelta = new Vector2(72f, 28f);
        }

        // 底部一笔手绘墨迹分隔线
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
        UiFontRole role)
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

    private void OnDestroy()
    {
        OnboardingHost.ExistingInstance?.PopMenuScreen(this);

        var mgr = AchievementManager.Instance;
        if (mgr != null)
        {
            mgr.OnProgressUpdated -= HandleAchievementChanged;
            mgr.OnCompleted -= HandleAchievementChanged;
        }

        if (_paperTex != null) { Destroy(_paperTex); _paperTex = null; }
        if (_rowDividerTex != null) { Destroy(_rowDividerTex); _rowDividerTex = null; }
        if (_headerDividerTex != null) { Destroy(_headerDividerTex); _headerDividerTex = null; }
        DestroySprite(ref _fallbackBarTrack);
        DestroySprite(ref _fallbackBarFill);
    }

    private IEnumerator LoadFarBackdropAsync(Image farImg)
    {
        yield return DeferredGameAssets.Ensure(DeferredGameAssets.UiBackdrop);
        if (this == null || !isActiveAndEnabled || farImg == null) yield break;
        farImg.sprite = InkUiKitAssets.GetBackgroundLayer(1, "far");
        farImg.enabled = farImg.sprite != null;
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
