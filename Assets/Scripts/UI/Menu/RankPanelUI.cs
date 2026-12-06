using System;
using System.Collections.Generic;
using Game.Gameplay.Onboarding;
using Game.Managers;
using Game.Online;
using Game.Protocol;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨风格排行榜弹窗（方案乙装裱画框，960x540 参考分辨率）：
/// - 背后使用 InkModal 暖宣半透明淡墨遮罩 + 200ms 墨晕淡入；
/// - 主体采用 ScrollPanel（panel-mounted）装裱画框，志莽行书“江湖榜”+朱砂“榜”印；
/// - 前 3 名以朱砂/赭石/花青 SealBadge 印章拉开层次，底部固定“我的排名”行；
/// - 离线时清晰显示“需要联网”（无任何硬编码测试榜单数据）。
/// </summary>
public class RankPanelUI : MonoBehaviour
{
    private const int DefaultRankType = 1;
    private const int DefaultRankCount = 20;

    [Header("引用（仅兼容旧调用）")]
    public RankManager rankManager;

    private ScrollPanel _panel;
    private GameObject _root;
    private RectTransform _contentRect;
    private Text _myRankText;
    private Text _loadingText;
    private InkModal _modal;
    private Texture2D _dividerTexture;
    private Texture2D _strongDividerTexture;
    private float _innerWidth;
    private readonly List<GameObject> _entryObjects = new List<GameObject>();
    private bool _closed;

    public static RankPanelUI Show(RankManager manager = null)
    {
        var existing = FindObjectOfType<RankPanelUI>();
        if (existing != null)
        {
            return existing;
        }

        var go = new GameObject("RankPanelUI_Runtime");
        var ui = go.AddComponent<RankPanelUI>();
        ui.rankManager = manager;
        ui.BuildUI();
        return ui;
    }

    public void Close()
    {
        _closed = true;
        OnlineSessionHost.Instance?.CancelActiveRankRequest();
        Destroy(gameObject);
    }

    private void BuildUI()
    {
        var canvasGo = new GameObject("RankCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        InkUiLayout.EnsureCanvasScaler(canvasGo);
        canvasGo.AddComponent<GraphicRaycaster>();
        var canvasRect = canvasGo.GetComponent<RectTransform>();

        _dividerTexture = InkUiArtFactory.CreateInkDividerTexture(400, 8, ShuiMoPalette.InkPale, opacity: 0.85f);
        _strongDividerTexture = InkUiArtFactory.CreateInkDividerTexture(400, 10, ShuiMoPalette.InkDeep, opacity: 0.72f);

        // 装裱画框主面板（ScrollPanel.MountedPanel）
        int panelW = InkUiLayout.ClampPanelWidth(648, canvasRect, 20f);
        const int panelH = 472;
        _panel = ScrollPanel.Create(canvasGo.transform, "RankRoot", ScrollPanelStyle.MountedPanel, new Vector2(panelW, panelH));
        _root = _panel.gameObject;
        _root.transform.localPosition = Vector3.zero;
        Transform inner = _panel.ContentRoot;

        // 统一暖宣淡墨遮罩 + 200ms 墨晕淡入
        _modal = InkModal.Attach(canvasGo.transform, _root, InkModal.DefaultFadeDuration, clickBackdropToClose: false);

        _innerWidth = Mathf.Max(280f, panelW - 108f);

        // 标题 + 朱砂方印
        var title = CreateText(inner, "Title", "江湖榜", CombatUiFontProvider.FontSizeTitle, TextAnchor.MiddleCenter, UiFontRole.HeroTitle);
        title.color = ShuiMoPalette.InkBlack;
        title.rectTransform.anchoredPosition = new Vector2(-20f, 168f);
        title.rectTransform.sizeDelta = new Vector2(144f, 44f);

        var headerSeal = SealBadge.Create(
            inner,
            "RankSeal",
            "榜",
            SealShape.Square,
            new Vector2(34f, 34f),
            CombatUiFontProvider.FontSizeBody,
            solidFill: true,
            sealColor: ShuiMoPalette.Vermillion,
            fontRole: UiFontRole.Calligraphy);
        headerSeal.GetComponent<RectTransform>().anchoredPosition = new Vector2(62f, 168f);

        // 表头行
        var headerGo = new GameObject("HeaderRow");
        headerGo.transform.SetParent(inner, false);
        var headerRt = headerGo.AddComponent<RectTransform>();
        headerRt.anchoredPosition = new Vector2(0f, 130f);
        headerRt.sizeDelta = new Vector2(_innerWidth, 26f);
        CreateHeaderColumnText(headerGo.transform, "H_Rank", "名次", -_innerWidth * 0.41f, 72f, TextAnchor.MiddleCenter);
        CreateHeaderColumnText(headerGo.transform, "H_Name", "侠客", -_innerWidth * 0.12f, 192f, TextAnchor.MiddleLeft);
        CreateHeaderColumnText(headerGo.transform, "H_Level", "等级", _innerWidth * 0.19f, 72f, TextAnchor.MiddleCenter);
        CreateHeaderColumnText(headerGo.transform, "H_Score", "最高分", _innerWidth * 0.39f, 108f, TextAnchor.MiddleRight);

        CreateDivider(inner, "HeaderDivider", new Vector2(0f, 114f), new Vector2(_innerWidth, 8f), _strongDividerTexture);

        // 榜单滚动列表区
        var listGo = new GameObject("RankListViewport");
        listGo.transform.SetParent(inner, false);
        var listRt = listGo.AddComponent<RectTransform>();
        listRt.anchoredPosition = new Vector2(0f, -8f);
        listRt.sizeDelta = new Vector2(_innerWidth, 232f);
        var scroll = listGo.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.scrollSensitivity = 24f;
        listGo.AddComponent<RectMask2D>();

        var contentGo = new GameObject("Content");
        contentGo.transform.SetParent(listGo.transform, false);
        _contentRect = contentGo.AddComponent<RectTransform>();
        _contentRect.anchorMin = new Vector2(0f, 1f);
        _contentRect.anchorMax = new Vector2(1f, 1f);
        _contentRect.pivot = new Vector2(0.5f, 1f);
        _contentRect.anchoredPosition = Vector2.zero;
        _contentRect.sizeDelta = new Vector2(0f, 0f);
        scroll.viewport = listRt;
        scroll.content = _contentRect;

        // 空态/离线提示
        _loadingText = CreateText(inner, "EmptyState", "需要联网", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontRole.Body);
        _loadingText.color = ShuiMoPalette.InkLight;
        _loadingText.rectTransform.anchoredPosition = new Vector2(0f, 8f);
        _loadingText.rectTransform.sizeDelta = new Vector2(_innerWidth, 40f);

        // 固定“我的排名”行
        CreateDivider(inner, "MyRankTopDivider", new Vector2(0f, -128f), new Vector2(_innerWidth, 8f), _strongDividerTexture);

        var myRankBar = new GameObject("MyRankFixedRow");
        myRankBar.transform.SetParent(inner, false);
        var myBarRt = myRankBar.AddComponent<RectTransform>();
        myBarRt.anchoredPosition = new Vector2(-60f, -152f);
        myBarRt.sizeDelta = new Vector2(_innerWidth - 120f, 34f);
        var myBarBg = myRankBar.AddComponent<Image>();
        myBarBg.color = new Color(ShuiMoPalette.InkPale.r, ShuiMoPalette.InkPale.g, ShuiMoPalette.InkPale.b, 0.28f);
        myBarBg.raycastTarget = false;

        _myRankText = CreateText(myRankBar.transform, "MyRank", "我的排名：—", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontRole.BodyBold);
        _myRankText.color = ShuiMoPalette.Vermillion;
        Stretch(_myRankText.rectTransform);

        // 底部返回按钮
        var closeBtn = InkButton.Create(
            inner,
            "BtnCloseRank",
            "返回",
            InkButtonStyle.Secondary,
            new Vector2(144f, 40f),
            Close,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        var closeRt = closeBtn.GetComponent<RectTransform>();
        closeRt.anchoredPosition = new Vector2(_innerWidth * 0.5f - 56f, -152f);

        RequestRankData();
        OnboardingHost.Instance.PushMenuScreen(OnboardingCatalog.OtherScreen, this);
    }

    private void RequestRankData()
    {
        if (rankManager != null)
        {
            SetEmptyState("正在读取榜单...");
            rankManager.OnRankDataReceived += OnLegacyRankData;
            rankManager.FetchRankList();
            return;
        }

        var onlineSession = OnlineSessionHost.Instance;
        if (onlineSession == null || !onlineSession.IsOnlineReady)
        {
            SetEmptyState("需要联网");
            if (_myRankText != null)
            {
                _myRankText.text = "我的排名：需要联网";
            }
            return;
        }

        SetEmptyState("正在读取榜单...");
        onlineSession.FetchRank(
            DefaultRankType,
            0,
            DefaultRankCount,
            OnOnlineRankItemsReceived,
            OnOnlineRankFailed);
    }

    private void OnOnlineRankItemsReceived(IReadOnlyList<RankItem> items)
    {
        if (_closed || this == null)
        {
            return;
        }

        if (items == null || items.Count == 0)
        {
            ClearEntries();
            SetEmptyState("暂无排行数据");
            if (_myRankText != null)
            {
                _myRankText.text = "我的排名：暂未上榜";
            }
            return;
        }

        var entries = new RankEntry[items.Count];
        string myNickname = OnlineSessionHost.Instance?.Nickname;
        int myRank = 0;

        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            int rankNo = item.Rank > 0 ? item.Rank : i + 1;
            entries[i] = new RankEntry
            {
                playerName = string.IsNullOrWhiteSpace(item.Nickname) ? "无名剑客" : item.Nickname,
                level = Mathf.Max(1, item.Level),
                score = (int)Math.Min(int.MaxValue, Math.Max(0L, item.Score)),
                rank = rankNo
            };

            if (!string.IsNullOrWhiteSpace(myNickname) &&
                string.Equals(entries[i].playerName, myNickname, StringComparison.Ordinal))
            {
                myRank = rankNo;
            }
        }

        if (_myRankText != null)
        {
            _myRankText.text = myRank > 0 ? $"我的排名：第 {myRank} 名" : "我的排名：暂未上榜";
        }

        RenderEntries(entries, myNickname);
    }

    private void OnOnlineRankFailed(string reason)
    {
        if (_closed || this == null)
        {
            return;
        }

        ClearEntries();
        SetEmptyState(string.IsNullOrWhiteSpace(reason) ? "需要联网" : reason);
    }

    private void OnLegacyRankData(RankEntry[] entries)
    {
        if (_closed || this == null)
        {
            return;
        }

        if (entries == null || entries.Length == 0)
        {
            ClearEntries();
            SetEmptyState("暂无排行数据");
            return;
        }

        RenderEntries(entries, OnlineSessionHost.Instance?.Nickname);
    }

    public void DisplayRankEntries(RankEntry[] entries, string highlightNickname = null)
    {
        if (entries == null || entries.Length == 0)
        {
            ClearEntries();
            SetEmptyState("暂无排行数据");
            return;
        }

        RenderEntries(entries, highlightNickname);
    }

    private void RenderEntries(RankEntry[] entries, string highlightNickname)
    {
        ClearEntries();
        SetEmptyState(string.Empty);

        float cursorY = 0f;
        int count = Mathf.Min(entries.Length, 20);

        for (int i = 0; i < count; i++)
        {
            var entry = entries[i];
            int rankNo = entry.rank > 0 ? entry.rank : i + 1;
            bool isTop3 = rankNo >= 1 && rankNo <= 3;
            bool isSelf = !string.IsNullOrWhiteSpace(highlightNickname) &&
                          string.Equals(entry.playerName, highlightNickname, StringComparison.Ordinal);

            float rowHeight = rankNo == 1 ? 52f : isTop3 ? 46f : 40f;

            var rowGo = new GameObject($"Rank_{i}");
            rowGo.transform.SetParent(_contentRect, false);
            var rowRt = rowGo.AddComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0f, 1f);
            rowRt.anchorMax = new Vector2(1f, 1f);
            rowRt.pivot = new Vector2(0.5f, 1f);
            rowRt.anchoredPosition = new Vector2(0f, -cursorY);
            rowRt.sizeDelta = new Vector2(0f, rowHeight);
            _entryObjects.Add(rowGo);

            if (rankNo == 1 || isSelf)
            {
                var tint = rowGo.AddComponent<Image>();
                tint.color = rankNo == 1
                    ? new Color(ShuiMoPalette.Vermillion.r, ShuiMoPalette.Vermillion.g, ShuiMoPalette.Vermillion.b, 0.06f)
                    : new Color(ShuiMoPalette.InkPale.r, ShuiMoPalette.InkPale.g, ShuiMoPalette.InkPale.b, 0.22f);
                tint.raycastTarget = false;
            }

            Color accentColor = rankNo == 1
                ? ShuiMoPalette.Vermillion
                : rankNo == 2
                    ? ShuiMoPalette.BurntSienna
                    : rankNo == 3
                        ? ShuiMoPalette.FlowerBlue
                        : ShuiMoPalette.InkDeep;

            if (isTop3)
            {
                float sealSize = rankNo == 1 ? 34f : 30f;
                var badge = SealBadge.Create(
                    rowGo.transform,
                    "RankSealBadge",
                    rankNo.ToString(),
                    SealShape.Square,
                    new Vector2(sealSize, sealSize),
                    CombatUiFontProvider.FontSizeLabel,
                    solidFill: true,
                    sealColor: accentColor,
                    fontRole: UiFontRole.BodyBold);
                badge.GetComponent<RectTransform>().anchoredPosition = new Vector2(-_innerWidth * 0.41f, 0f);
                badge.Label.gameObject.name = "RankNo";
            }
            else
            {
                CreateColumnText(rowGo.transform, "RankNo", rankNo.ToString(), -_innerWidth * 0.41f, 72f, TextAnchor.MiddleCenter, ShuiMoPalette.InkMedium, CombatUiFontProvider.FontSizeLabel, UiFontRole.BodyBold);
            }

            int nameSize = rankNo == 1 ? CombatUiFontProvider.FontSizeSubTitle : CombatUiFontProvider.FontSizeLabel;
            Color nameColor = isSelf ? ShuiMoPalette.Vermillion : (isTop3 ? ShuiMoPalette.InkBlack : ShuiMoPalette.InkDeep);
            CreateColumnText(rowGo.transform, "PlayerName", entry.playerName, -_innerWidth * 0.12f, 192f, TextAnchor.MiddleLeft, nameColor, nameSize,
                isTop3 ? UiFontRole.Calligraphy : (isSelf ? UiFontRole.BodyBold : UiFontRole.Body));

            CreateColumnText(rowGo.transform, "PlayerLevel", $"{entry.level}级", _innerWidth * 0.19f, 72f, TextAnchor.MiddleCenter, ShuiMoPalette.InkMedium, CombatUiFontProvider.FontSizeBody, UiFontRole.Body);

            int scoreSize = rankNo == 1 ? CombatUiFontProvider.FontSizeSubTitle : CombatUiFontProvider.FontSizeLabel;
            CreateColumnText(rowGo.transform, "PlayerScore", $"{entry.score}", _innerWidth * 0.39f, 108f, TextAnchor.MiddleRight, accentColor, scoreSize, UiFontRole.BodyBold);

            if (i < count - 1)
            {
                var sepGo = new GameObject("RowDivider");
                sepGo.transform.SetParent(rowGo.transform, false);
                var sepRt = sepGo.AddComponent<RectTransform>();
                sepRt.anchorMin = new Vector2(0f, 0f);
                sepRt.anchorMax = new Vector2(1f, 0f);
                sepRt.pivot = new Vector2(0.5f, 0f);
                sepRt.offsetMin = new Vector2(8f, 0f);
                sepRt.offsetMax = new Vector2(-8f, 6f);
                var sepImg = sepGo.AddComponent<RawImage>();
                sepImg.texture = _dividerTexture;
                sepImg.raycastTarget = false;
            }

            cursorY += rowHeight;
        }

        _contentRect.sizeDelta = new Vector2(0f, cursorY);
    }

    private void CreateHeaderColumnText(Transform parent, string name, string content, float xPos, float width, TextAnchor alignment)
    {
        var txt = CreateText(parent, name, content, CombatUiFontProvider.FontSizeBody, alignment, UiFontRole.BodyBold);
        txt.color = ShuiMoPalette.InkMedium;
        txt.rectTransform.anchoredPosition = new Vector2(xPos, 0f);
        txt.rectTransform.sizeDelta = new Vector2(width, 26f);
    }

    private void CreateColumnText(Transform parent, string name, string content, float xPos, float width, TextAnchor alignment, Color color, int fontSize, UiFontRole role)
    {
        var txt = CreateText(parent, name, content, fontSize, alignment, role);
        txt.color = color;
        txt.rectTransform.anchoredPosition = new Vector2(xPos, 0f);
        txt.rectTransform.sizeDelta = new Vector2(width, 34f);
    }

    private static void CreateDivider(Transform parent, string name, Vector2 pos, Vector2 size, Texture2D tex)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.AddComponent<RawImage>();
        img.texture = tex;
        img.raycastTarget = false;
    }

    private void ClearEntries()
    {
        for (int i = 0; i < _entryObjects.Count; i++)
        {
            if (_entryObjects[i] != null)
            {
                Destroy(_entryObjects[i]);
            }
        }
        _entryObjects.Clear();
    }

    private void SetEmptyState(string message)
    {
        if (_loadingText != null)
        {
            _loadingText.text = message ?? string.Empty;
        }
    }

    private static Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor alignment, UiFontRole role = UiFontRole.Body)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        var t = go.AddComponent<Text>();
        t.text = content;
        t.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        t.alignment = alignment;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        CombatUiFontProvider.ApplyRole(t, role);
        return t;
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
        _closed = true;
        OnboardingHost.ExistingInstance?.PopMenuScreen(this);
        if (rankManager != null)
        {
            rankManager.OnRankDataReceived -= OnLegacyRankData;
        }

        if (_dividerTexture != null) { Destroy(_dividerTexture); _dividerTexture = null; }
        if (_strongDividerTexture != null) { Destroy(_strongDividerTexture); _strongDividerTexture = null; }
    }
}
