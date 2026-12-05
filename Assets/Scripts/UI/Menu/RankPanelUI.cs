using System;
using System.Collections.Generic;
using Game.Managers;
using Game.Online;
using Game.Protocol;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨风格排行榜弹窗（960x540 参考分辨率）：
/// - 背后使用 InkModal 半透明淡墨晕染遮罩 + 200ms 墨晕淡入；
/// - 面板高度紧凑、列表区域铺满面板中部，消除下半部分空白；
/// - 前 3 名以朱砂/赭石/花青印章和大号墨字拉开层次；
/// - 底部增加固定“我的排名”常驻行，返回按钮统一使用次按钮样式；
/// - 正式运行严格只展示服务器返回数据，离线时明确显示“需要联网”（无任何硬编码测试榜单数据）。
/// </summary>
public class RankPanelUI : MonoBehaviour
{
    private const int DefaultRankType = 1;
    private const int DefaultRankCount = 20;

    [Header("引用（仅兼容旧调用）")]
    public RankManager rankManager;

    private GameObject _root;
    private RectTransform _contentRect;
    private Text _myRankText;
    private Text _loadingText;
    private InkModal _modal;
    private Texture2D _dividerTexture;
    private Texture2D _strongDividerTexture;
    private Sprite _rank1Seal;
    private Sprite _rank2Seal;
    private Sprite _rank3Seal;
    private Sprite _headerSeal;
    private readonly List<GameObject> _entryObjects = new List<GameObject>();
    private bool _closed;

    /// <summary>显示排行榜（模态，复用已有实例）</summary>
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

    void BuildUI()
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
        _headerSeal = InkUiArtFactory.CreateSealSprite(64, ShuiMoPalette.Vermillion);
        _rank1Seal = InkUiArtFactory.CreateSealSprite(64, ShuiMoPalette.Vermillion);
        _rank2Seal = InkUiArtFactory.CreateSealSprite(64, ShuiMoPalette.BurntSienna);
        _rank3Seal = InkUiArtFactory.CreateSealSprite(64, ShuiMoPalette.FlowerBlue);

        // 旧纸不规则墨边主面板（紧凑饱满：624 x 464，竖屏自动安全缩窄）
        int panelW = InkUiLayout.ClampPanelWidth(624, canvasRect, 20f);
        const int panelH = 464;
        _root = CreatePanel(canvasGo.transform, "RankRoot", panelW, panelH);
        _root.transform.localPosition = Vector3.zero;

        // 统一淡墨晕染遮罩 + 200ms 墨晕淡入
        _modal = InkModal.Attach(canvasGo.transform, _root, InkModal.DefaultFadeDuration, clickBackdropToClose: false);

        // 标题 + 朱砂方印
        var title = CreateText(_root.transform, "Title", "江湖榜", CombatUiFontProvider.FontSizeTitle, TextAnchor.MiddleCenter, UiFontWeight.Bold);
        title.color = ShuiMoPalette.InkBlack;
        title.rectTransform.anchoredPosition = new Vector2(-20f, 196f);
        title.rectTransform.sizeDelta = new Vector2(144f, 44f);

        var sealGo = new GameObject("RankSeal");
        sealGo.transform.SetParent(_root.transform, false);
        var sealRt = sealGo.AddComponent<RectTransform>();
        sealRt.anchoredPosition = new Vector2(64f, 196f);
        sealRt.sizeDelta = new Vector2(36f, 36f);
        sealGo.AddComponent<Image>().sprite = _headerSeal;
        var sealTxt = CreateText(sealGo.transform, "SealGlyph", "榜", CombatUiFontProvider.FontSizeBody, TextAnchor.MiddleCenter, UiFontWeight.Bold);
        sealTxt.color = ShuiMoPalette.RicePaper;
        Stretch(sealTxt.rectTransform);

        // 表头行
        float innerW = panelW - 64f;
        var headerGo = new GameObject("HeaderRow");
        headerGo.transform.SetParent(_root.transform, false);
        var headerRt = headerGo.AddComponent<RectTransform>();
        headerRt.anchoredPosition = new Vector2(0f, 152f);
        headerRt.sizeDelta = new Vector2(innerW, 28f);
        CreateHeaderColumnText(headerGo.transform, "H_Rank", "名次", -innerW * 0.41f, 80f, TextAnchor.MiddleCenter);
        CreateHeaderColumnText(headerGo.transform, "H_Name", "侠客", -innerW * 0.12f, 200f, TextAnchor.MiddleLeft);
        CreateHeaderColumnText(headerGo.transform, "H_Level", "等级", innerW * 0.19f, 80f, TextAnchor.MiddleCenter);
        CreateHeaderColumnText(headerGo.transform, "H_Score", "最高分", innerW * 0.39f, 112f, TextAnchor.MiddleRight);

        // 表头下墨线
        CreateDivider(_root.transform, "HeaderDivider", new Vector2(0f, 134f), new Vector2(innerW, 8f), _strongDividerTexture);

        // 榜单滚动列表区（铺满面板中部：高 244px，信息多时流畅滚动，绝不缩字）
        var listGo = new GameObject("RankListViewport");
        listGo.transform.SetParent(_root.transform, false);
        var listRt = listGo.AddComponent<RectTransform>();
        listRt.anchoredPosition = new Vector2(0f, 6f);
        listRt.sizeDelta = new Vector2(innerW, 244f);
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

        // 空态/离线提示（保持对象名 EmptyState 兼容既有测试）
        _loadingText = CreateText(_root.transform, "EmptyState", "需要联网", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontWeight.Regular);
        _loadingText.color = ShuiMoPalette.InkLight;
        _loadingText.rectTransform.anchoredPosition = new Vector2(0f, 8f);
        _loadingText.rectTransform.sizeDelta = new Vector2(innerW, 40f);

        // 固定“我的排名”行（独立位于列表下方，以一笔浓墨隔开，始终常驻可见）
        CreateDivider(_root.transform, "MyRankTopDivider", new Vector2(0f, -124f), new Vector2(innerW, 10f), _strongDividerTexture);

        var myRankBar = new GameObject("MyRankFixedRow");
        myRankBar.transform.SetParent(_root.transform, false);
        var myBarRt = myRankBar.AddComponent<RectTransform>();
        myBarRt.anchoredPosition = new Vector2(0f, -148f);
        myBarRt.sizeDelta = new Vector2(innerW, 36f);
        var myBarBg = myRankBar.AddComponent<Image>();
        myBarBg.color = new Color(ShuiMoPalette.InkPale.r, ShuiMoPalette.InkPale.g, ShuiMoPalette.InkPale.b, 0.28f);
        myBarBg.raycastTarget = false;

        _myRankText = CreateText(myRankBar.transform, "MyRank", "我的排名：—", CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontWeight.Bold);
        _myRankText.color = ShuiMoPalette.Vermillion;
        Stretch(_myRankText.rectTransform);

        // 底部返回按钮（统一采用次按钮：墨字 + 下方一笔淡墨）
        var closeBtn = InkButton.Create(
            _root.transform,
            "BtnCloseRank",
            "返回",
            InkButtonStyle.Secondary,
            new Vector2(144f, 40f),
            Close,
            CombatUiFontProvider.FontSizeLabel,
            ShuiMoPalette.InkBlack);
        var closeRt = closeBtn.GetComponent<RectTransform>();
        closeRt.anchoredPosition = new Vector2(0f, -196f);

        RequestRankData();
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

    /// <summary>直接渲染榜单条目（供在线回调和视觉验收测试复用）</summary>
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

        float innerW = _root.GetComponent<RectTransform>().sizeDelta.x - 64f;
        float cursorY = 0f;
        int count = Mathf.Min(entries.Length, 20);

        for (int i = 0; i < count; i++)
        {
            var entry = entries[i];
            int rankNo = entry.rank > 0 ? entry.rank : i + 1;
            bool isTop3 = rankNo >= 1 && rankNo <= 3;
            bool isSelf = !string.IsNullOrWhiteSpace(highlightNickname) &&
                          string.Equals(entry.playerName, highlightNickname, StringComparison.Ordinal);

            float rowHeight = rankNo == 1 ? 56f : isTop3 ? 48f : 42f;

            var rowGo = new GameObject($"Rank_{i}");
            rowGo.transform.SetParent(_contentRect, false);
            var rowRt = rowGo.AddComponent<RectTransform>();
            rowRt.anchorMin = new Vector2(0f, 1f);
            rowRt.anchorMax = new Vector2(1f, 1f);
            rowRt.pivot = new Vector2(0.5f, 1f);
            rowRt.anchoredPosition = new Vector2(0f, -cursorY);
            rowRt.sizeDelta = new Vector2(0f, rowHeight);
            _entryObjects.Add(rowGo);

            // 前 1 名或本人行加极淡宣纸/墨晕强调底，拉开层次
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

            // 名次列：前 3 名采用朱砂/赭石/花青印章，其余为大号重墨数字
            if (isTop3)
            {
                float sealSize = rankNo == 1 ? 36f : 32f;
                var badgeGo = new GameObject("RankSealBadge");
                badgeGo.transform.SetParent(rowGo.transform, false);
                var badgeRt = badgeGo.AddComponent<RectTransform>();
                badgeRt.anchoredPosition = new Vector2(-innerW * 0.41f, 0f);
                badgeRt.sizeDelta = new Vector2(sealSize, sealSize);
                var badgeImg = badgeGo.AddComponent<Image>();
                badgeImg.sprite = rankNo == 1 ? _rank1Seal : rankNo == 2 ? _rank2Seal : _rank3Seal;

                var numTxt = CreateText(badgeGo.transform, "RankNo", rankNo.ToString(), CombatUiFontProvider.FontSizeLabel, TextAnchor.MiddleCenter, UiFontWeight.Bold);
                numTxt.color = ShuiMoPalette.RicePaper;
                Stretch(numTxt.rectTransform);
            }
            else
            {
                CreateColumnText(rowGo.transform, "RankNo", rankNo.ToString(), -innerW * 0.41f, 80f, TextAnchor.MiddleCenter, ShuiMoPalette.InkMedium, CombatUiFontProvider.FontSizeLabel, UiFontWeight.Bold);
            }

            // 侠客名（第 1 名 24px 大号墨字，其余 20px）
            int nameSize = rankNo == 1 ? CombatUiFontProvider.FontSizeSubTitle : CombatUiFontProvider.FontSizeLabel;
            Color nameColor = isSelf ? ShuiMoPalette.Vermillion : (isTop3 ? ShuiMoPalette.InkBlack : ShuiMoPalette.InkDeep);
            CreateColumnText(rowGo.transform, "PlayerName", entry.playerName, -innerW * 0.12f, 200f, TextAnchor.MiddleLeft, nameColor, nameSize,
                (isTop3 || isSelf) ? UiFontWeight.Bold : UiFontWeight.Regular);

            // 等级（16px）
            CreateColumnText(rowGo.transform, "PlayerLevel", $"{entry.level}级", innerW * 0.19f, 80f, TextAnchor.MiddleCenter, ShuiMoPalette.InkMedium, CombatUiFontProvider.FontSizeBody, UiFontWeight.Regular);

            // 最高分（第 1 名 24px 朱砂，其余 20px）
            int scoreSize = rankNo == 1 ? CombatUiFontProvider.FontSizeSubTitle : CombatUiFontProvider.FontSizeLabel;
            CreateColumnText(rowGo.transform, "PlayerScore", $"{entry.score}", innerW * 0.39f, 112f, TextAnchor.MiddleRight, accentColor, scoreSize, UiFontWeight.Bold);

            // 行底一笔淡墨分隔线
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

    private void CreateHeaderColumnText(
        Transform parent,
        string name,
        string content,
        float xPos,
        float width,
        TextAnchor alignment)
    {
        var txt = CreateText(parent, name, content, CombatUiFontProvider.FontSizeBody, alignment, UiFontWeight.Bold);
        txt.color = ShuiMoPalette.InkMedium;
        txt.rectTransform.anchoredPosition = new Vector2(xPos, 0f);
        txt.rectTransform.sizeDelta = new Vector2(width, 28f);
    }

    private void CreateColumnText(
        Transform parent,
        string name,
        string content,
        float xPos,
        float width,
        TextAnchor alignment,
        Color color,
        int fontSize,
        UiFontWeight weight)
    {
        var txt = CreateText(parent, name, content, fontSize, alignment, weight);
        txt.color = color;
        txt.rectTransform.anchoredPosition = new Vector2(xPos, 0f);
        txt.rectTransform.sizeDelta = new Vector2(width, 36f);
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

    private GameObject CreatePanel(Transform parent, string name, int w, int h)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>().sizeDelta = new Vector2(w, h);
        var panel = go.AddComponent<InkPanel>();
        panel.Configure(w, h);
        return go;
    }

    private static Text CreateText(
        Transform parent,
        string name,
        string content,
        int fontSize,
        TextAnchor alignment,
        UiFontWeight weight = UiFontWeight.Regular)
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
        CombatUiFontProvider.Apply(t, weight);
        return t;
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
        _closed = true;
        if (rankManager != null)
        {
            rankManager.OnRankDataReceived -= OnLegacyRankData;
        }

        if (_dividerTexture != null) { Destroy(_dividerTexture); _dividerTexture = null; }
        if (_strongDividerTexture != null) { Destroy(_strongDividerTexture); _strongDividerTexture = null; }
        DestroySprite(ref _headerSeal);
        DestroySprite(ref _rank1Seal);
        DestroySprite(ref _rank2Seal);
        DestroySprite(ref _rank3Seal);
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
