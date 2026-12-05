using System;
using System.Collections.Generic;
using Game.Managers;
using Game.Online;
using Game.Protocol;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨风格排行榜面板：
/// - 在线模式接入 OnlineSessionHost，通过 GetRank 请求服务器权威榜单；
/// - 离线或未就绪时显示“需要联网”，不创建遗留 RankManager；
/// - 保留可选 RankManager 参数兼容旧调用路径。
/// </summary>
public class RankPanelUI : MonoBehaviour
{
    private const int DefaultRankType = 1;
    private const int DefaultRankCount = 20;

    [Header("引用（仅兼容旧调用）")]
    public RankManager rankManager;

    private Font _font;
    private GameObject _root;
    private Text _myRankText;
    private Text _loadingText;
    private Texture2D _maskTexture;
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
        _font = CombatUiFontProvider.GetRegularFont();

        var canvasGo = new GameObject("RankCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // 墨色遮罩
        var maskGo = new GameObject("Mask");
        maskGo.transform.SetParent(canvasGo.transform, false);
        var mask = maskGo.AddComponent<RawImage>();
        _maskTexture = MakeSolidTex(4, 4, new Color32(0x1A, 0x19, 0x17, 0xB8));
        mask.texture = _maskTexture;
        var mr = maskGo.GetComponent<RectTransform>();
        mr.anchorMin = Vector2.zero;
        mr.anchorMax = Vector2.one;
        mr.sizeDelta = Vector2.zero;

        // 旧纸不规则墨边主面板（8px 网格：800 x 800）
        _root = CreatePanel(canvasGo.transform, "RankRoot", 800, 800);
        _root.transform.localPosition = Vector3.zero;

        // 标题
        var title = CreateText(
            _root.transform,
            "Title",
            "江湖榜",
            CombatUiFontProvider.FontSizeTitle,
            TextAnchor.MiddleCenter,
            UiFontWeight.Bold);
        title.color = ShuiMoPalette.InkBlack;
        title.rectTransform.anchoredPosition = new Vector2(0f, 328f);
        title.rectTransform.sizeDelta = new Vector2(400f, 80f);

        // 玩家排名
        _myRankText = CreateText(
            _root.transform,
            "MyRank",
            "我的排名：—",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter);
        _myRankText.color = ShuiMoPalette.Vermillion;
        _myRankText.rectTransform.anchoredPosition = new Vector2(0f, 256f);
        _myRankText.rectTransform.sizeDelta = new Vector2(560f, 44f);

        // 表头行（按四列坐标与数据行严格垂直对齐）
        var headerGo = new GameObject("HeaderRow");
        headerGo.transform.SetParent(_root.transform, false);
        var headerRt = headerGo.AddComponent<RectTransform>();
        headerRt.anchoredPosition = new Vector2(0f, 208f);
        headerRt.sizeDelta = new Vector2(672f, 36f);
        CreateHeaderColumnText(headerGo.transform, "H_Rank", "名次", -280f, 112f, TextAnchor.MiddleLeft);
        CreateHeaderColumnText(headerGo.transform, "H_Name", "侠客", -72f, 272f, TextAnchor.MiddleLeft);
        CreateHeaderColumnText(headerGo.transform, "H_Level", "等级", 128f, 96f, TextAnchor.MiddleCenter);
        CreateHeaderColumnText(headerGo.transform, "H_Score", "最高分", 256f, 144f, TextAnchor.MiddleRight);

        // 状态/空态文案（保持名称 EmptyState 以兼容测试）
        _loadingText = CreateText(
            _root.transform,
            "EmptyState",
            "需要联网",
            CombatUiFontProvider.FontSizeBody,
            TextAnchor.MiddleCenter);
        _loadingText.color = ShuiMoPalette.InkLight;
        _loadingText.rectTransform.anchoredPosition = new Vector2(0f, 0f);
        _loadingText.rectTransform.sizeDelta = new Vector2(560f, 48f);

        // 关闭按钮
        CreateBtn(_root.transform, "BtnCloseRank", "返回", Close, new Vector2(0f, -336f));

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
                _myRankText.text = "我的排名：离线未连接";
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

        const float startY = 168f;
        const float rowHeight = 48f;
        int count = Mathf.Min(entries.Length, 10);

        for (int i = 0; i < count; i++)
        {
            var entry = entries[i];
            int rankNo = entry.rank > 0 ? entry.rank : i + 1;
            bool isSelf = !string.IsNullOrWhiteSpace(highlightNickname) &&
                          string.Equals(entry.playerName, highlightNickname, StringComparison.Ordinal);

            var rowGo = new GameObject($"Rank_{i}");
            rowGo.transform.SetParent(_root.transform, false);
            var rowRt = rowGo.AddComponent<RectTransform>();
            rowRt.anchoredPosition = new Vector2(0f, startY - i * rowHeight);
            rowRt.sizeDelta = new Vector2(672f, 40f);
            _entryObjects.Add(rowGo);

            Color textColor;
            if (isSelf || rankNo == 1)
            {
                textColor = ShuiMoPalette.Vermillion;
            }
            else if (rankNo == 2)
            {
                textColor = ShuiMoPalette.BurntSienna;
            }
            else if (rankNo == 3)
            {
                textColor = ShuiMoPalette.FlowerBlue;
            }
            else
            {
                textColor = ShuiMoPalette.InkDeep;
            }

            CreateColumnText(rowGo.transform, "RankNo", $"第{rankNo}名", -280f, 112f, TextAnchor.MiddleLeft, textColor, UiFontWeight.Bold);
            CreateColumnText(rowGo.transform, "PlayerName", entry.playerName, -72f, 272f, TextAnchor.MiddleLeft, textColor,
                isSelf ? UiFontWeight.Bold : UiFontWeight.Regular);
            CreateColumnText(rowGo.transform, "PlayerLevel", $"{entry.level}级", 128f, 96f, TextAnchor.MiddleCenter, ShuiMoPalette.InkMedium, UiFontWeight.Regular);
            CreateColumnText(rowGo.transform, "PlayerScore", $"{entry.score}分", 256f, 144f, TextAnchor.MiddleRight, textColor, UiFontWeight.Bold);
        }
    }

    private void CreateHeaderColumnText(
        Transform parent,
        string name,
        string content,
        float xPos,
        float width,
        TextAnchor alignment)
    {
        var txt = CreateText(parent, name, content, CombatUiFontProvider.FontSizeCaption, alignment, UiFontWeight.Bold);
        txt.color = ShuiMoPalette.InkMedium;
        txt.rectTransform.anchoredPosition = new Vector2(xPos, 0f);
        txt.rectTransform.sizeDelta = new Vector2(width, 32f);
    }

    private void CreateColumnText(
        Transform parent,
        string name,
        string content,
        float xPos,
        float width,
        TextAnchor alignment,
        Color color,
        UiFontWeight weight)
    {
        var txt = CreateText(parent, name, content, CombatUiFontProvider.FontSizeBody, alignment, weight);
        txt.color = color;
        txt.rectTransform.anchoredPosition = new Vector2(xPos, 0f);
        txt.rectTransform.sizeDelta = new Vector2(width, 40f);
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

    private static Texture2D MakeSolidTex(int w, int h, Color32 color)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var pixels = new Color32[w * h];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = color;
        }
        tex.SetPixels32(pixels);
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return tex;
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

    private Text CreateText(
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
        t.fontSize = fontSize;
        t.alignment = alignment;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        CombatUiFontProvider.Apply(t, weight);
        return t;
    }

    private void CreateBtn(Transform parent, string name, string label, Action callback, Vector2 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(224f, 56f);
        var ib = go.AddComponent<InkButton>();
        ib.ConfigureStyle(InkButtonStyle.PrimaryFrame, label, CombatUiFontProvider.FontSizeBody);
        go.GetComponent<Button>().onClick.AddListener(() => callback());
    }

    void OnDestroy()
    {
        _closed = true;
        if (rankManager != null)
        {
            rankManager.OnRankDataReceived -= OnLegacyRankData;
        }

        if (_maskTexture != null)
        {
            Destroy(_maskTexture);
            _maskTexture = null;
        }
    }
}
