using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 卷轴与宣纸面板装裱样式（对应 UIKit panels/ 与 frames/）。
/// </summary>
public enum ScrollPanelStyle
{
    /// <summary>横卷轴（scroll-h）：左右木轴 + 绫锦镶边 + 宣纸面，适用于选关长卷、横向列表</summary>
    HorizontalScroll = 0,
    /// <summary>竖挂轴（scroll-v）：上下木轴 + 宣纸面，适用于天赋详情、暂停、设置</summary>
    VerticalScroll = 1,
    /// <summary>装裱画框面板（panel-mounted）：古雅绫边画心，适用于排行榜、成就录、弹窗</summary>
    MountedPanel = 2,
    /// <summary>手撕毛边旧宣纸（panel-torn）：泼墨角落 + 撕纸毛边，适用于战斗结算主卡片</summary>
    TornPaper = 3,
    /// <summary>横向小卷轴标题框（frame-wave）：适用于波次提示、章节标题、页面题眉</summary>
    WaveFrame = 4,
    /// <summary>墨笔云纹题字框（frame-title）：适用于大标题/胜负结算框</summary>
    TitleCartouche = 5
}

/// <summary>
/// 可复用卷轴装裱面板组件（供选关、天赋树、成就录、排行榜、设置、暂停、结算等界面统一复用）。
/// 自动加载 UIKit 装裱底图并按比例创建安全内容区 ContentRoot（避开木轴、绫锦边框与撕纸毛边）；
/// 若在测试环境中 UIKit 资产未导入，自动回退至程序化旧宣纸面板纹理。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public sealed class ScrollPanel : MonoBehaviour
{
    public ScrollPanelStyle panelStyle = ScrollPanelStyle.MountedPanel;

    private Image _backgroundImage;
    private RectTransform _contentRoot;
    private Sprite _ownedFallbackSprite;

    public Image BackgroundImage => _backgroundImage;
    public RectTransform ContentRoot => _contentRoot;

    /// <summary>
    /// 创建标准卷轴装裱面板并返回组件实例（子元素请挂在返回的 ContentRoot 下以自动避开木轴与装裱边）。
    /// </summary>
    public static ScrollPanel Create(
        Transform parent,
        string name,
        ScrollPanelStyle style,
        Vector2 size,
        Vector2? anchoredPosition = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = size;
        if (anchoredPosition.HasValue)
        {
            rt.anchoredPosition = anchoredPosition.Value;
        }

        var panel = go.AddComponent<ScrollPanel>();
        panel.Configure(style, size);
        return panel;
    }

    public void Configure(ScrollPanelStyle style, Vector2 size)
    {
        panelStyle = style;
        var rt = GetComponent<RectTransform>();
        rt.sizeDelta = size;

        EnsureChildren();
        ApplyVisual(size);
        ApplyContentPadding(size);
    }

    public void SetSize(Vector2 size)
    {
        var rt = GetComponent<RectTransform>();
        rt.sizeDelta = size;
        ApplyContentPadding(size);
    }

    private void EnsureChildren()
    {
        if (_backgroundImage == null)
        {
            _backgroundImage = GetComponent<Image>();
            if (_backgroundImage == null)
            {
                _backgroundImage = gameObject.AddComponent<Image>();
            }
        }

        if (_contentRoot == null)
        {
            var existing = transform.Find("ContentRoot") as RectTransform;
            if (existing != null)
            {
                _contentRoot = existing;
            }
            else
            {
                var contentGo = new GameObject("ContentRoot");
                contentGo.transform.SetParent(transform, false);
                _contentRoot = contentGo.AddComponent<RectTransform>();
                _contentRoot.anchorMin = Vector2.zero;
                _contentRoot.anchorMax = Vector2.one;
            }
        }
    }

    private void ApplyVisual(Vector2 size)
    {
        ReleaseOwnedFallback();
        Sprite kitSprite = GetKitSprite(panelStyle);

        if (kitSprite != null)
        {
            _backgroundImage.sprite = kitSprite;
            _backgroundImage.color = Color.white;
            _backgroundImage.preserveAspect = false;
        }
        else
        {
            int w = Mathf.Clamp(Mathf.RoundToInt(size.x), 64, 640);
            int h = Mathf.Clamp(Mathf.RoundToInt(size.y), 48, 540);
            var tex = InkUiArtFactory.CreateAgedPaperPanelTexture(w, h);
            _ownedFallbackSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            _backgroundImage.sprite = _ownedFallbackSprite;
            _backgroundImage.color = Color.white;
            _backgroundImage.preserveAspect = false;
        }
    }

    private void ApplyContentPadding(Vector2 size)
    {
        if (_contentRoot == null)
        {
            return;
        }

        // 按各装裱材质的木轴/绫边/撕纸毛边比例安全内缩，避免内容压到边框
        float left;
        float right;
        float top;
        float bottom;

        switch (panelStyle)
        {
            case ScrollPanelStyle.HorizontalScroll:
                left = Mathf.Clamp(size.x * 0.088f, 36f, 88f);
                right = left;
                top = Mathf.Clamp(size.y * 0.13f, 24f, 52f);
                bottom = top;
                break;

            case ScrollPanelStyle.VerticalScroll:
                left = Mathf.Clamp(size.x * 0.145f, 36f, 54f);
                right = left;
                top = Mathf.Clamp(size.y * 0.115f, 34f, 64f);
                bottom = top;
                break;

            case ScrollPanelStyle.TornPaper:
                left = Mathf.Clamp(size.x * 0.06f, 24f, 44f);
                right = left;
                top = Mathf.Clamp(size.y * 0.06f, 20f, 36f);
                bottom = top;
                break;

            case ScrollPanelStyle.WaveFrame:
                left = Mathf.Clamp(size.x * 0.11f, 24f, 48f);
                right = left;
                top = Mathf.Clamp(size.y * 0.18f, 8f, 18f);
                bottom = top;
                break;

            case ScrollPanelStyle.TitleCartouche:
                left = Mathf.Clamp(size.x * 0.14f, 24f, 56f);
                right = left;
                top = Mathf.Clamp(size.y * 0.14f, 8f, 20f);
                bottom = top;
                break;

            default: // MountedPanel
                left = Mathf.Clamp(size.x * 0.075f, 24f, 52f);
                right = left;
                top = Mathf.Clamp(size.y * 0.085f, 24f, 44f);
                bottom = top;
                break;
        }

        _contentRoot.anchorMin = Vector2.zero;
        _contentRoot.anchorMax = Vector2.one;
        _contentRoot.offsetMin = new Vector2(left, bottom);
        _contentRoot.offsetMax = new Vector2(-right, -top);
    }

    private static Sprite GetKitSprite(ScrollPanelStyle style)
    {
        switch (style)
        {
            case ScrollPanelStyle.HorizontalScroll:
                return InkUiKitAssets.ScrollHorizontal;
            case ScrollPanelStyle.VerticalScroll:
                return InkUiKitAssets.ScrollVertical;
            case ScrollPanelStyle.TornPaper:
                return InkUiKitAssets.PanelTorn;
            case ScrollPanelStyle.WaveFrame:
                return InkUiKitAssets.FrameWave;
            case ScrollPanelStyle.TitleCartouche:
                return InkUiKitAssets.FrameTitle;
            default:
                return InkUiKitAssets.PanelMounted;
        }
    }

    private void ReleaseOwnedFallback()
    {
        if (_ownedFallbackSprite == null)
        {
            return;
        }

        if (_backgroundImage != null && _backgroundImage.sprite == _ownedFallbackSprite)
        {
            _backgroundImage.sprite = null;
        }

        if (_ownedFallbackSprite.texture != null)
        {
            Destroy(_ownedFallbackSprite.texture);
        }

        Destroy(_ownedFallbackSprite);
        _ownedFallbackSprite = null;
    }

    private void OnDestroy()
    {
        ReleaseOwnedFallback();
    }
}
