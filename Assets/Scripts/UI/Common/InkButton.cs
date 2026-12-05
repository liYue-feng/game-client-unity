using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨按钮视觉样式档位：主次分明，摆脱同尺寸模板矩形。
/// </summary>
public enum InkButtonStyle
{
    /// <summary>主操作：不规则浓墨手绘框 + 旧纸微底</summary>
    PrimaryFrame = 0,
    /// <summary>次级成长入口：淡旧纸晕底 + 下方一笔浓墨飞白</summary>
    BrushUnderline = 1,
    /// <summary>辅助入口：纯墨字 + 下方一笔淡墨飞白（无矩形框）</summary>
    BrushUnderlineSubtle = 2,
    /// <summary>朱砂强调框（用于领奖/关键操作，克制小面积使用）</summary>
    VermillionAccent = 3
}

/// <summary>
/// 水墨风格按钮 — 配合 Unity Button 使用，自动创建毛笔笔触背景和思源宋体文字。
/// 遵守 docs/art-direction.md 第 6 节：常态墨字或墨框、按下墨晕加深、禁用淡墨、180ms 过渡。
/// </summary>
[RequireComponent(typeof(Button), typeof(RectTransform))]
public class InkButton : MonoBehaviour
{
    [Tooltip("按钮显示文字")]
    public string buttonText = "";
    [Tooltip("文字大小")]
    public int fontSize = CombatUiFontProvider.FontSizeBody;
    [Tooltip("墨水颜色")]
    public Color inkColor = new Color32(0x1A, 0x19, 0x17, 0xFF);
    [Tooltip("按钮水墨样式")]
    public InkButtonStyle buttonStyle = InkButtonStyle.PrimaryFrame;
    [Tooltip("文字水平对齐方式")]
    public TextAnchor textAlignment = TextAnchor.MiddleCenter;

    private Text _label;
    private RawImage _bg;
    private Texture2D _ownedTexture;
    private InkButtonStyle _builtStyle;

    void Awake()
    {
        SetupBackground();
        SetupLabel();
    }

    void OnValidate()
    {
        RefreshLabel();
    }

    void Start()
    {
        if (_builtStyle != buttonStyle)
        {
            RebuildBackgroundTexture();
        }

        RefreshLabel();
    }

    /// <summary>在运行时显式配置按钮样式并立即重建纹理与文本</summary>
    public void ConfigureStyle(
        InkButtonStyle style,
        string label,
        int size,
        Color? textColor = null,
        TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        buttonStyle = style;
        buttonText = label;
        fontSize = size;
        textAlignment = alignment;
        if (textColor.HasValue)
        {
            inkColor = textColor.Value;
        }

        RebuildBackgroundTexture();
        RefreshLabel();
    }

    private void RefreshLabel()
    {
        if (_label == null)
            return;

        _label.text = buttonText;
        _label.fontSize = fontSize;
        _label.color = inkColor;
        _label.alignment = textAlignment;
        CombatUiFontProvider.Apply(
            _label,
            buttonStyle == InkButtonStyle.BrushUnderlineSubtle ? UiFontWeight.Regular : UiFontWeight.Bold);
    }

    void SetupBackground()
    {
        var existingBg = GetComponent<RawImage>();
        _bg = existingBg == null ? gameObject.AddComponent<RawImage>() : existingBg;

        var rt = GetComponent<RectTransform>();
        if (rt.sizeDelta == Vector2.zero)
            rt.sizeDelta = new Vector2(240, 64);

        RebuildBackgroundTexture();

        var button = GetComponent<Button>();
        if (button != null)
        {
            button.targetGraphic = _bg;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color32(0xF2, 0xEC, 0xE0, 0xFF);
            colors.pressedColor = new Color32(0xC9, 0xC3, 0xB8, 0xFF); // 按下墨晕加深
            colors.disabledColor = new Color32(0x8A, 0x85, 0x7E, 0xB8); // 禁用态降为淡墨 #8A857E
            colors.fadeDuration = 0.18f; // 180ms 墨晕过渡（150-250ms 规范区间）
            button.colors = colors;
        }
    }

    private void RebuildBackgroundTexture()
    {
        if (_bg == null)
        {
            return;
        }

        var rt = GetComponent<RectTransform>();
        int texWidth = Mathf.Clamp(Mathf.RoundToInt(rt.sizeDelta.x), 64, 420);
        int texHeight = Mathf.Clamp(Mathf.RoundToInt(rt.sizeDelta.y), 32, 160);

        var old = _ownedTexture;
        switch (buttonStyle)
        {
            case InkButtonStyle.BrushUnderline:
                _ownedTexture = InkUiArtFactory.CreateBrushUnderlineTexture(
                    texWidth, texHeight, ShuiMoPalette.InkDeep, baseOpacity: 0.85f, subtlePaperTint: true);
                break;
            case InkButtonStyle.BrushUnderlineSubtle:
                _ownedTexture = InkUiArtFactory.CreateBrushUnderlineTexture(
                    texWidth, texHeight, ShuiMoPalette.InkLight, baseOpacity: 0.72f, subtlePaperTint: false);
                break;
            case InkButtonStyle.VermillionAccent:
                _ownedTexture = InkUiArtFactory.CreateAgedPaperPanelTexture(
                    texWidth, texHeight, ShuiMoPalette.AgedPaper, ShuiMoPalette.Vermillion, borderThickness: 3.6f);
                break;
            default:
                _ownedTexture = InkUiArtFactory.CreatePrimaryInkButtonTexture(texWidth, texHeight);
                break;
        }

        _builtStyle = buttonStyle;
        _bg.texture = _ownedTexture;
        if (old != null)
        {
            Destroy(old);
        }
    }

    void SetupLabel()
    {
        var labelObj = new GameObject("Label");
        labelObj.transform.SetParent(transform, false);

        _label = labelObj.AddComponent<Text>();
        _label.text = buttonText;
        _label.fontSize = fontSize;
        _label.alignment = textAlignment;
        _label.color = inkColor;
        _label.verticalOverflow = VerticalWrapMode.Overflow;
        _label.horizontalOverflow = HorizontalWrapMode.Overflow;
        CombatUiFontProvider.Apply(_label, UiFontWeight.Bold);
        _label.raycastTarget = false;

        var lrt = labelObj.GetComponent<RectTransform>();
        if (lrt == null)
            lrt = labelObj.AddComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(12f, 2f);
        lrt.offsetMax = new Vector2(-12f, -2f);
    }

    void OnDestroy()
    {
        if (_ownedTexture == null)
        {
            _bg = null;
            return;
        }

        if (_bg != null && _bg.texture == _ownedTexture)
        {
            _bg.texture = null;
        }

        var owned = _ownedTexture;
        _ownedTexture = null;
        Destroy(owned);
        _bg = null;
    }
}
