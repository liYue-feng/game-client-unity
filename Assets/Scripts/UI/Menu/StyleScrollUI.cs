using System;
using System.Collections;
using System.Collections.Generic;
using Game.Gameplay.Onboarding;
using Game.Online;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 正式水墨流派卷轴页（方案乙 · 写意留白，960x540 参考分辨率，套用 ScrollPanel / SealBadge / InkButton）：
/// - 宣纸底 + 淡远山背景 + 回锋返回笔触 + 小横卷标题（志莽行书“流 派”+ 朱砂方印“道”）+ 金币显示；
/// - 左侧横卷装裱展示五大武学流派（刃、印、毒、血、剑）的篆刻大印、主修标识与未解封纸封条；
/// - 右侧竖挂轴（ScrollPanelStyle.VerticalScroll）展示选中流派的属性倍率、特殊资源、招式说明及朱砂解封/设为主修按钮；
/// - 彻底取代结算页右上角临时流派解锁小面板。
/// </summary>
public sealed class StyleScrollUI : MonoBehaviour
{
    public static StyleScrollUI ActiveInstance { get; private set; }

    public event Action OnClose;

    private sealed class StyleCardView
    {
        public StyleData Data;
        public RectTransform Root;
        public Image CardBg;
        public Image SelectGlow;
        public SealBadge Seal;
        public GameObject LockSealObj;
        public Text NameText;
        public Text StatusText;
    }

    private Texture2D _paperTex;
    private Texture2D _dividerTex;
    private readonly List<Sprite> _ownedSprites = new List<Sprite>();
    private readonly List<StyleCardView> _cardViews = new List<StyleCardView>();

    private Text _goldText;
    private Text _detailNameText;
    private SealBadge _detailSeal;
    private Text _detailStatsText;
    private Text _detailResourceText;
    private Text _detailDescText;
    private Text _detailFeedbackText;
    private Button _actionButton;
    private InkButton _actionInkButton;

    private CombatStyleID _selectedStyle = CombatStyleID.Blade;

    public CombatStyleID SelectedStyle => _selectedStyle;

    public static StyleScrollUI Show(Action onClose = null)
    {
        if (ActiveInstance != null)
        {
            if (onClose != null) ActiveInstance.OnClose += onClose;
            ActiveInstance.RefreshAll();
            return ActiveInstance;
        }

        var go = new GameObject("StyleScrollUI_Runtime");
        var ui = go.AddComponent<StyleScrollUI>();
        if (onClose != null) ui.OnClose += onClose;
        ui.BuildUI();
        return ui;
    }

    public static void CloseActive()
    {
        if (ActiveInstance != null)
        {
            ActiveInstance.Close();
        }
    }

    public void Close()
    {
        AudioManager.Instance?.PlaySFX("ui_cancel");
        OnClose?.Invoke();
        Destroy(gameObject);
    }

    public void SelectStyle(CombatStyleID styleId)
    {
        _selectedStyle = styleId;
        if (_detailFeedbackText != null) _detailFeedbackText.text = string.Empty;
        RefreshAll();
    }

    private void Awake()
    {
        if (ActiveInstance != null && ActiveInstance != this)
        {
            Destroy(gameObject);
            return;
        }

        ActiveInstance = this;
        _selectedStyle = StyleUnlockStore.ResolveStartStyle();
    }

    private void OnDestroy()
    {
        OnboardingHost.ExistingInstance?.PopMenuScreen(this);

        if (_paperTex != null) { Destroy(_paperTex); _paperTex = null; }
        if (_dividerTex != null) { Destroy(_dividerTex); _dividerTex = null; }
        for (int i = 0; i < _ownedSprites.Count; i++)
        {
            var s = _ownedSprites[i];
            if (s != null)
            {
                if (s.texture != null) Destroy(s.texture);
                Destroy(s);
            }
        }
        _ownedSprites.Clear();

        if (ActiveInstance == this)
        {
            ActiveInstance = null;
        }
    }

    private void BuildUI()
    {
        var canvasGo = new GameObject("StyleScrollCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 105;
        InkUiLayout.EnsureCanvasScaler(canvasGo);
        canvasGo.AddComponent<GraphicRaycaster>();

        _dividerTex = InkUiArtFactory.CreateInkDividerTexture(240, 8, ShuiMoPalette.InkLight, opacity: 0.78f);

        // 1. 宣纸底 + 淡远山背景
        var paperGo = new GameObject("PaperBackground");
        paperGo.transform.SetParent(canvasGo.transform, false);
        Stretch(paperGo.AddComponent<RectTransform>());
        var paperImg = paperGo.AddComponent<RawImage>();
        _paperTex = InkUiArtFactory.CreateRicePaperTexture(256, 256);
        paperImg.texture = _paperTex;
        paperImg.uvRect = new Rect(0f, 0f, 4f, 3f);

        var farGo = new GameObject("StyleFarMountain");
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

        // 2. 顶部栏：回锋返回笔触 + 小横卷标题“流 派”+ 朱砂印“道” + 当前金币
        var backBtn = InkButton.Create(
            canvasGo.transform,
            "BtnCloseStyles",
            "返 回",
            InkButtonStyle.BackStroke,
            new Vector2(108f, 38f),
            Close,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.RicePaper);
        var backRt = backBtn.GetComponent<RectTransform>();
        backRt.anchorMin = new Vector2(0f, 1f);
        backRt.anchorMax = new Vector2(0f, 1f);
        backRt.pivot = new Vector2(0f, 1f);
        backRt.anchoredPosition = new Vector2(16f, -14f);

        var titleScroll = ScrollPanel.Create(
            canvasGo.transform,
            "StyleTitleScroll",
            ScrollPanelStyle.WaveFrame,
            new Vector2(252f, 60f));
        var titleRt = titleScroll.GetComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0.5f, 1f);
        titleRt.anchorMax = new Vector2(0.5f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.anchoredPosition = new Vector2(-48f, -6f);

        var titleTxt = CreateText(titleScroll.ContentRoot, "Title", "流  派", CombatUiFontProvider.FontSizeTitle, TextAnchor.MiddleCenter, ShuiMoPalette.InkBlack, UiFontRole.HeroTitle);
        titleTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        titleTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        titleTxt.rectTransform.anchoredPosition = new Vector2(-18f, 0f);
        titleTxt.rectTransform.sizeDelta = new Vector2(132f, 40f);

        var seal = SealBadge.Create(
            titleScroll.ContentRoot,
            "StyleTitleSeal",
            "道",
            SealShape.Square,
            new Vector2(32f, 32f),
            CombatUiFontProvider.FontSizeBody,
            solidFill: true,
            sealColor: ShuiMoPalette.Vermillion,
            fontRole: UiFontRole.Calligraphy);
        var sealRt = seal.GetComponent<RectTransform>();
        sealRt.anchorMin = new Vector2(0.5f, 0.5f);
        sealRt.anchorMax = new Vector2(0.5f, 0.5f);
        sealRt.anchoredPosition = new Vector2(56f, 0f);

        _goldText = CreateText(canvasGo.transform, "GoldCounter", "银两：0 金", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleRight, ShuiMoPalette.BurntSienna, UiFontRole.BodyBold);
        var goldRt = _goldText.rectTransform;
        goldRt.anchorMin = new Vector2(1f, 1f);
        goldRt.anchorMax = new Vector2(1f, 1f);
        goldRt.pivot = new Vector2(1f, 1f);
        goldRt.anchoredPosition = new Vector2(-24f, -18f);
        goldRt.sizeDelta = new Vector2(240f, 32f);

        // 3. 左侧装裱画框：五大流派横排/网格卷卡
        var listPanel = ScrollPanel.Create(
            canvasGo.transform,
            "StyleListScroll",
            ScrollPanelStyle.MountedPanel,
            new Vector2(584f, 432f));
        var listRt = listPanel.GetComponent<RectTransform>();
        listRt.anchorMin = new Vector2(0f, 0.5f);
        listRt.anchorMax = new Vector2(0f, 0.5f);
        listRt.pivot = new Vector2(0f, 0.5f);
        listRt.anchoredPosition = new Vector2(20f, -24f);

        BuildStyleCards(listPanel.ContentRoot);

        // 4. 右侧竖挂轴：选中流派详述与解封/主修按钮
        var detailScroll = ScrollPanel.Create(
            canvasGo.transform,
            "StyleDetailScroll",
            ScrollPanelStyle.VerticalScroll,
            new Vector2(320f, 444f));
        var detailRt = detailScroll.GetComponent<RectTransform>();
        detailRt.anchorMin = new Vector2(1f, 0.5f);
        detailRt.anchorMax = new Vector2(1f, 0.5f);
        detailRt.pivot = new Vector2(1f, 0.5f);
        detailRt.anchoredPosition = new Vector2(-18f, -24f);

        BuildDetailView(detailScroll.ContentRoot);

        RefreshAll();
        OnboardingHost.Instance.PushMenuScreen(OnboardingCatalog.StylesScreen, this);
    }

    private void BuildStyleCards(Transform parent)
    {
        _cardViews.Clear();
        var styles = StyleDatabase.AllStyles;
        var cardPaperTex = InkUiArtFactory.CreateAgedPaperPanelTexture(160, 148, borderThickness: 2.2f);
        var cardPaperSprite = Sprite.Create(cardPaperTex, new Rect(0, 0, cardPaperTex.width, cardPaperTex.height), new Vector2(0.5f, 0.5f), 100f);
        _ownedSprites.Add(cardPaperSprite);

        // 上排 3 个（刃、印、毒），下排 2 个（血、剑）居中，宽松留白不拥挤
        Vector2[] positions =
        {
            new Vector2(-162f, 84f),
            new Vector2(0f, 84f),
            new Vector2(162f, 84f),
            new Vector2(-84f, -86f),
            new Vector2(84f, -86f)
        };

        for (int i = 0; i < styles.Length && i < positions.Length; i++)
        {
            var data = styles[i];
            var cardGo = new GameObject($"StyleCard_{data.styleID}");
            cardGo.transform.SetParent(parent, false);
            var rt = cardGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = positions[i];
            rt.sizeDelta = new Vector2(148f, 152f);

            var bg = cardGo.AddComponent<Image>();
            bg.sprite = cardPaperSprite;
            bg.color = Color.white;

            var btn = cardGo.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.None;
            var captured = data.styleID;
            btn.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX("ui_click");
                SelectStyle(captured);
            });

            var glowGo = new GameObject("SelectGlow");
            glowGo.transform.SetParent(cardGo.transform, false);
            var glowRt = glowGo.AddComponent<RectTransform>();
            glowRt.anchorMin = new Vector2(0.5f, 0.5f);
            glowRt.anchorMax = new Vector2(0.5f, 0.5f);
            glowRt.anchoredPosition = new Vector2(0f, 22f);
            glowRt.sizeDelta = new Vector2(96f, 96f);
            var glowImg = glowGo.AddComponent<Image>();
            glowImg.sprite = InkUiKitAssets.SelectGlow;
            glowImg.preserveAspect = true;
            glowImg.raycastTarget = false;

            var seal = SealBadge.Create(
                cardGo.transform,
                "StyleSeal",
                data.styleName,
                SealShape.Square,
                new Vector2(60f, 60f),
                28,
                solidFill: true,
                sealColor: ShuiMoPalette.Vermillion,
                fontRole: UiFontRole.HeroTitle);
            var sealRt = seal.GetComponent<RectTransform>();
            sealRt.anchorMin = new Vector2(0.5f, 0.5f);
            sealRt.anchorMax = new Vector2(0.5f, 0.5f);
            sealRt.anchoredPosition = new Vector2(0f, 24f);

            // 未解锁斜贴封条（贴于印章右上角，不遮盖大字，严禁西式挂锁）
            var lockGo = new GameObject("LockSeal");
            lockGo.transform.SetParent(cardGo.transform, false);
            var lockRt = lockGo.AddComponent<RectTransform>();
            lockRt.anchorMin = new Vector2(0.5f, 0.5f);
            lockRt.anchorMax = new Vector2(0.5f, 0.5f);
            lockRt.anchoredPosition = new Vector2(38f, 48f);
            lockRt.sizeDelta = new Vector2(46f, 28f);
            var lockImg = lockGo.AddComponent<Image>();
            lockImg.sprite = InkUiKitAssets.LockSeal;
            lockImg.preserveAspect = true;
            lockImg.raycastTarget = false;
            var lockTxt = CreateText(lockGo.transform, "LockGlyph", "封", CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleCenter, ShuiMoPalette.Vermillion, UiFontRole.Calligraphy);
            Stretch(lockTxt.rectTransform);

            var nameTxt = CreateText(cardGo.transform, "StyleName", data.styleName + "流", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, ShuiMoPalette.InkBlack, UiFontRole.Calligraphy);
            nameTxt.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            nameTxt.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            nameTxt.rectTransform.anchoredPosition = new Vector2(0f, 44f);
            nameTxt.rectTransform.sizeDelta = new Vector2(132f, 26f);

            var statusTxt = CreateText(cardGo.transform, "StyleStatus", "已习得", CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleCenter, ShuiMoPalette.InkMedium, UiFontRole.Body);
            statusTxt.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            statusTxt.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            statusTxt.rectTransform.anchoredPosition = new Vector2(0f, 18f);
            statusTxt.rectTransform.sizeDelta = new Vector2(132f, 22f);

            _cardViews.Add(new StyleCardView
            {
                Data = data,
                Root = rt,
                CardBg = bg,
                SelectGlow = glowImg,
                Seal = seal,
                LockSealObj = lockGo,
                NameText = nameTxt,
                StatusText = statusTxt
            });
        }
    }

    private void BuildDetailView(Transform parent)
    {
        _detailSeal = SealBadge.Create(
            parent,
            "DetailSeal",
            "刃",
            SealShape.Square,
            new Vector2(52f, 52f),
            26,
            solidFill: true,
            sealColor: ShuiMoPalette.Vermillion,
            fontRole: UiFontRole.HeroTitle);
        var dSealRt = _detailSeal.GetComponent<RectTransform>();
        dSealRt.anchorMin = new Vector2(0.5f, 1f);
        dSealRt.anchorMax = new Vector2(0.5f, 1f);
        dSealRt.anchoredPosition = new Vector2(-56f, -38f);

        _detailNameText = CreateText(parent, "DetailStyleName", "刃流", 28, TextAnchor.MiddleLeft, ShuiMoPalette.InkBlack, UiFontRole.HeroTitle);
        var dnRt = _detailNameText.rectTransform;
        dnRt.anchorMin = new Vector2(0.5f, 1f);
        dnRt.anchorMax = new Vector2(0.5f, 1f);
        dnRt.anchoredPosition = new Vector2(36f, -36f);
        dnRt.sizeDelta = new Vector2(124f, 42f);

        var divGo = new GameObject("DetailDivider");
        divGo.transform.SetParent(parent, false);
        var divRt = divGo.AddComponent<RectTransform>();
        divRt.anchorMin = new Vector2(0.5f, 1f);
        divRt.anchorMax = new Vector2(0.5f, 1f);
        divRt.anchoredPosition = new Vector2(0f, -74f);
        divRt.sizeDelta = new Vector2(200f, 8f);
        var divImg = divGo.AddComponent<RawImage>();
        divImg.texture = _dividerTex;
        divImg.raycastTarget = false;

        _detailResourceText = CreateText(parent, "DetailResource", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleCenter, ShuiMoPalette.Vermillion, UiFontRole.BodyBold);
        var drRt = _detailResourceText.rectTransform;
        drRt.anchorMin = new Vector2(0.5f, 1f);
        drRt.anchorMax = new Vector2(0.5f, 1f);
        drRt.anchoredPosition = new Vector2(0f, -98f);
        drRt.sizeDelta = new Vector2(212f, 26f);

        _detailStatsText = CreateText(parent, "DetailStats", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleCenter, ShuiMoPalette.InkDeep, UiFontRole.Body);
        _detailStatsText.lineSpacing = 1.25f;
        var dsRt = _detailStatsText.rectTransform;
        dsRt.anchorMin = new Vector2(0.5f, 1f);
        dsRt.anchorMax = new Vector2(0.5f, 1f);
        dsRt.anchoredPosition = new Vector2(0f, -142f);
        dsRt.sizeDelta = new Vector2(212f, 52f);

        _detailDescText = CreateText(parent, "DetailDesc", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.UpperCenter, ShuiMoPalette.InkBlack, UiFontRole.Body);
        _detailDescText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _detailDescText.lineSpacing = 1.25f;
        var ddRt = _detailDescText.rectTransform;
        ddRt.anchorMin = new Vector2(0.5f, 1f);
        ddRt.anchorMax = new Vector2(0.5f, 1f);
        ddRt.anchoredPosition = new Vector2(0f, -214f);
        ddRt.sizeDelta = new Vector2(204f, 80f);

        _detailFeedbackText = CreateText(parent, "DetailFeedback", string.Empty, CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleCenter, ShuiMoPalette.Vermillion, UiFontRole.BodyBold);
        var dfRt = _detailFeedbackText.rectTransform;
        dfRt.anchorMin = new Vector2(0.5f, 0f);
        dfRt.anchorMax = new Vector2(0.5f, 0f);
        dfRt.anchoredPosition = new Vector2(0f, 74f);
        dfRt.sizeDelta = new Vector2(204f, 24f);

        _actionButton = InkButton.Create(
            parent,
            "BtnStyleAction",
            "设为主修",
            InkButtonStyle.PrimaryVermilion,
            new Vector2(180f, 44f),
            HandleActionClick,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.RicePaper);
        _actionInkButton = _actionButton.GetComponent<InkButton>();
        var actRt = _actionButton.GetComponent<RectTransform>();
        actRt.anchorMin = new Vector2(0.5f, 0f);
        actRt.anchorMax = new Vector2(0.5f, 0f);
        actRt.anchoredPosition = new Vector2(0f, 34f);
    }

    private void HandleActionClick()
    {
        AudioManager.Instance?.PlaySFX("ui_click");
        if (StyleUnlockStore.IsUnlocked(_selectedStyle))
        {
            StyleUnlockStore.Remember(_selectedStyle);
            if (_detailFeedbackText != null) _detailFeedbackText.text = "已设为主修流派";
        }
        else
        {
            bool ok = StyleUnlockStore.TryUnlock(_selectedStyle, out string reason);
            if (_detailFeedbackText != null) _detailFeedbackText.text = reason ?? string.Empty;
            if (ok)
            {
                StyleUnlockStore.Remember(_selectedStyle);
            }
        }

        RefreshAll();
    }

    public void RefreshAll()
    {
        var activeStartStyle = StyleUnlockStore.ResolveStartStyle();
        int currentGold = ResolveCurrentGold();
        if (_goldText != null)
        {
            _goldText.text = $"银两：{currentGold} 金";
        }

        for (int i = 0; i < _cardViews.Count; i++)
        {
            var view = _cardViews[i];
            bool unlocked = StyleUnlockStore.IsUnlocked(view.Data.styleID);
            bool isSelected = view.Data.styleID == _selectedStyle;
            bool isMain = view.Data.styleID == activeStartStyle;

            view.SelectGlow.enabled = isSelected && view.SelectGlow.sprite != null;
            view.LockSealObj.SetActive(!unlocked);
            view.Seal.Configure(
                view.Data.styleName,
                SealShape.Square,
                new Vector2(60f, 60f),
                28,
                solidFill: unlocked,
                sealColor: isMain
                    ? ShuiMoPalette.Vermillion
                    : unlocked
                        ? ShuiMoPalette.InkDeep
                        : ShuiMoPalette.InkLight,
                fontRole: UiFontRole.HeroTitle);

            view.NameText.color = isSelected ? ShuiMoPalette.Vermillion : (unlocked ? ShuiMoPalette.InkBlack : ShuiMoPalette.InkLight);
            if (!unlocked)
            {
                view.StatusText.text = $"{StyleUnlockStore.UnlockGoldCost} 金解封";
                view.StatusText.color = ShuiMoPalette.BurntSienna;
            }
            else if (isMain)
            {
                view.StatusText.text = "当前主修";
                view.StatusText.color = ShuiMoPalette.Vermillion;
            }
            else
            {
                view.StatusText.text = "已习得";
                view.StatusText.color = ShuiMoPalette.InkDeep;
            }
        }

        var selected = StyleDatabase.GetStyle(_selectedStyle);
        bool selUnlocked = StyleUnlockStore.IsUnlocked(_selectedStyle);
        bool selIsMain = _selectedStyle == activeStartStyle;

        if (_detailSeal != null)
        {
            _detailSeal.Configure(
                selected.styleName,
                SealShape.Square,
                new Vector2(52f, 52f),
                26,
                solidFill: selUnlocked,
                sealColor: selUnlocked ? ShuiMoPalette.Vermillion : ShuiMoPalette.InkLight,
                fontRole: UiFontRole.HeroTitle);
        }

        if (_detailNameText != null) _detailNameText.text = selected.styleName + "流";
        if (_detailResourceText != null) _detailResourceText.text = $"专精资源：{selected.specialResourceName}（上限 {selected.specialResourceMax}）";
        if (_detailStatsText != null)
        {
            _detailStatsText.text =
                $"攻伐 {Mathf.RoundToInt(selected.damageMult * 100)}%   身法 {Mathf.RoundToInt(selected.speedMult * 100)}%\n" +
                $"弹反 {Mathf.RoundToInt(selected.parryMult * 100)}%";
        }

        if (_detailDescText != null) _detailDescText.text = selected.description;

        if (_actionButton != null && _actionInkButton != null)
        {
            if (!selUnlocked)
            {
                bool canAfford = currentGold >= StyleUnlockStore.UnlockGoldCost;
                _actionInkButton.ConfigureStyle(
                    InkButtonStyle.PrimaryVermilion,
                    $"解封（{StyleUnlockStore.UnlockGoldCost}金）",
                    CombatUiFontProvider.FontSizeLabel,
                    ShuiMoPalette.RicePaper);
                _actionButton.interactable = canAfford || (OnlineSessionHost.Instance != null && OnlineSessionHost.Instance.IsOnlineReady);
            }
            else if (selIsMain)
            {
                _actionInkButton.ConfigureStyle(
                    InkButtonStyle.Secondary,
                    "当前主修",
                    CombatUiFontProvider.FontSizeLabel,
                    ShuiMoPalette.InkMedium);
                _actionButton.interactable = false;
            }
            else
            {
                _actionInkButton.ConfigureStyle(
                    InkButtonStyle.Primary,
                    "设为主修",
                    CombatUiFontProvider.FontSizeLabel,
                    ShuiMoPalette.RicePaper);
                _actionButton.interactable = true;
            }
        }
    }

    private static int ResolveCurrentGold()
    {
        var session = OnlineSessionHost.Instance;
        if (session != null && session.IsOnlineReady && session.Archive != null)
        {
            return (int)Math.Min(int.MaxValue, Math.Max(0L, session.Archive.Gold));
        }

        return StyleUnlockStore.OfflineGold;
    }

    private static Text CreateText(
        Transform parent,
        string name,
        string content,
        int fontSize,
        TextAnchor alignment,
        Color color,
        UiFontRole role)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        var txt = go.AddComponent<Text>();
        txt.text = content;
        txt.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        txt.alignment = alignment;
        txt.color = color;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.raycastTarget = false;
        CombatUiFontProvider.ApplyRole(txt, role);
        return txt;
    }

    private IEnumerator LoadFarBackdropAsync(Image farImg)
    {
        yield return DeferredGameAssets.Ensure(DeferredGameAssets.UiBackdrop);
        if (this == null || !isActiveAndEnabled || farImg == null) yield break;
        farImg.sprite = InkUiKitAssets.GetBackgroundLayer(1, "far");
        farImg.enabled = farImg.sprite != null;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
