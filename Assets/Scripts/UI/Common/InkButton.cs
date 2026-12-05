using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨按钮统一视觉样式（严格遵守 docs/art-direction.md 第 6 节）：
/// - Primary：浓墨笔刷底 + 宣纸白字（主操作：开始战斗、再来一局、研习、继续游戏）
/// - Secondary：墨字 + 下方一笔淡墨飞白（次操作：返回、返回主菜单、设置、排行榜、退出）
/// - Seal：朱砂小印底 + 宣纸白字（克制点睛操作：成就领取、重连提示）
/// </summary>
public enum InkButtonStyle
{
    /// <summary>主按钮：浓墨毛笔笔刷底 + 宣纸白字</summary>
    Primary = 0,
    /// <summary>次按钮：墨字 + 下方一笔淡墨飞白（无矩形框）</summary>
    Secondary = 1,
    /// <summary>朱砂小印按钮：朱砂篆刻方印 + 宣纸白字</summary>
    Seal = 2,

    // ====== 向后兼容别名 ======
    PrimaryFrame = Primary,
    BrushUnderline = Secondary,
    BrushUnderlineSubtle = Secondary,
    VermillionAccent = Seal
}

/// <summary>
/// 可复用水墨风格按钮组件 — 配合 Unity Button 使用，自动生成毛笔笔触背景与思源宋体文字。
/// 供主菜单、弹窗、选关界面等统一套用：
/// - 按钮文字默认 20px（以 960x540 为参考，任何时候不低于 16px）
/// - 按下 180ms 墨晕加深过渡
/// - 禁用态自动降为淡墨 #8A857E
/// </summary>
[RequireComponent(typeof(Button), typeof(RectTransform))]
public class InkButton : MonoBehaviour
{
    [Tooltip("按钮显示文字")]
    public string buttonText = "";
    [Tooltip("文字大小（参考分辨率 960x540 下按钮建议 >= 20）")]
    public int fontSize = CombatUiFontProvider.FontSizeLabel;
    [Tooltip("文字颜色（未显式指定时按样式自动取宣纸色或焦墨色）")]
    public Color inkColor = new Color32(0xF2, 0xEC, 0xE0, 0xFF);
    [Tooltip("按钮水墨样式")]
    public InkButtonStyle buttonStyle = InkButtonStyle.Primary;
    [Tooltip("文字水平对齐方式")]
    public TextAnchor textAlignment = TextAnchor.MiddleCenter;
    [Tooltip("次按钮下划线墨色覆盖（可选，默认淡墨）")]
    public Color underlineColorOverride = Color.clear;

    private Text _label;
    private RawImage _bg;
    private Button _button;
    private Texture2D _ownedTexture;
    private InkButtonStyle _builtStyle;
    private Color _builtUnderlineColor;
    private bool _hasExplicitTextColor;
    private bool _lastInteractable = true;

    /// <summary>
    /// 快捷创建标准水墨按钮（供所有界面与外部模块直接复用）。
    /// </summary>
    public static Button Create(
        Transform parent,
        string name,
        string label,
        InkButtonStyle style,
        Vector2 size,
        Action onClick = null,
        int fontSize = CombatUiFontProvider.FontSizeLabel,
        Color? textColor = null,
        TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = size;

        var inkBtn = go.AddComponent<InkButton>();
        inkBtn.ConfigureStyle(style, label, fontSize, textColor, alignment);

        var button = go.GetComponent<Button>();
        if (onClick != null)
        {
            button.onClick.AddListener(() => onClick());
        }
        return button;
    }

    void Awake()
    {
        _button = GetComponent<Button>();
        if (!_hasExplicitTextColor)
        {
            inkColor = GetDefaultTextColor(buttonStyle);
        }
        SetupBackground();
        SetupLabel();
        SyncInteractableVisual(force: true);
    }

    void OnValidate()
    {
        fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        RefreshLabel();
    }

    void Start()
    {
        if (_builtStyle != buttonStyle || _builtUnderlineColor != underlineColorOverride)
        {
            RebuildBackgroundTexture();
        }

        RefreshLabel();
        SyncInteractableVisual(force: true);
    }

    void LateUpdate()
    {
        SyncInteractableVisual(force: false);
    }

    /// <summary>在运行时显式配置按钮样式并立即重建纹理与文本</summary>
    public void ConfigureStyle(
        InkButtonStyle style,
        string label,
        int size = CombatUiFontProvider.FontSizeLabel,
        Color? textColor = null,
        TextAnchor alignment = TextAnchor.MiddleCenter,
        Color? underlineColor = null)
    {
        buttonStyle = style;
        buttonText = label;
        fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, size);
        textAlignment = alignment;
        underlineColorOverride = underlineColor ?? Color.clear;

        if (textColor.HasValue)
        {
            inkColor = textColor.Value;
            _hasExplicitTextColor = true;
        }
        else
        {
            inkColor = GetDefaultTextColor(style);
            _hasExplicitTextColor = false;
        }

        if (_bg == null)
        {
            SetupBackground();
        }
        else
        {
            RebuildBackgroundTexture();
        }

        if (_label == null)
        {
            SetupLabel();
        }
        else
        {
            RefreshLabel();
        }

        SyncInteractableVisual(force: true);
    }

    public static Color GetDefaultTextColor(InkButtonStyle style)
    {
        switch (style)
        {
            case InkButtonStyle.Primary:
            case InkButtonStyle.Seal:
                return ShuiMoPalette.RicePaper;
            default:
                return ShuiMoPalette.InkBlack;
        }
    }

    private void RefreshLabel()
    {
        if (_label == null)
            return;

        _label.text = buttonText;
        _label.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        _label.alignment = textAlignment;
        CombatUiFontProvider.Apply(_label, UiFontWeight.Bold);
        SyncInteractableVisual(force: true);
    }

    private void SyncInteractableVisual(bool force)
    {
        if (_button == null)
        {
            _button = GetComponent<Button>();
        }

        bool interactable = _button == null || _button.interactable;
        if (!force && interactable == _lastInteractable)
        {
            return;
        }

        _lastInteractable = interactable;
        if (_label != null)
        {
            if (interactable)
            {
                _label.color = inkColor;
            }
            else
            {
                // 禁用态降为淡墨（浓墨底上用清墨，浅底上用淡墨）
                _label.color = buttonStyle == InkButtonStyle.Secondary
                    ? ShuiMoPalette.InkLight
                    : ShuiMoPalette.InkPale;
            }
        }
    }

    void SetupBackground()
    {
        var existingBg = GetComponent<RawImage>();
        _bg = existingBg == null ? gameObject.AddComponent<RawImage>() : existingBg;

        var rt = GetComponent<RectTransform>();
        if (rt.sizeDelta == Vector2.zero)
            rt.sizeDelta = new Vector2(184f, 48f);

        RebuildBackgroundTexture();

        if (_button == null)
            _button = GetComponent<Button>();

        if (_button != null)
        {
            _button.targetGraphic = _bg;
            var colors = _button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color32(0xF6, 0xF2, 0xEA, 0xFF);
            colors.pressedColor = new Color32(0xBD, 0xB6, 0xAA, 0xFF); // 按下墨晕加深
            colors.disabledColor = new Color32(0x8A, 0x85, 0x7E, 0xA8); // 禁用态降为淡墨 #8A857E
            colors.fadeDuration = 0.18f; // 180ms 墨晕过渡（150-250ms 规范区间）
            _button.colors = colors;
        }
    }

    private void RebuildBackgroundTexture()
    {
        if (_bg == null)
        {
            return;
        }

        var rt = GetComponent<RectTransform>();
        int texWidth = Mathf.Clamp(Mathf.RoundToInt(rt.sizeDelta.x * 1.5f), 64, 420);
        int texHeight = Mathf.Clamp(Mathf.RoundToInt(rt.sizeDelta.y * 1.5f), 32, 160);

        var old = _ownedTexture;
        switch (buttonStyle)
        {
            case InkButtonStyle.Secondary:
            {
                Color strokeCol = underlineColorOverride.a > 0.01f
                    ? underlineColorOverride
                    : ShuiMoPalette.InkLight;
                _ownedTexture = InkUiArtFactory.CreateBrushUnderlineTexture(
                    texWidth, texHeight, strokeCol, baseOpacity: 0.78f, subtlePaperTint: false);
                break;
            }
            case InkButtonStyle.Seal:
            {
                int sealSize = Mathf.Clamp(Mathf.Max(texWidth, texHeight), 64, 128);
                var sealSprite = InkUiArtFactory.CreateSealSprite(sealSize, ShuiMoPalette.Vermillion);
                _ownedTexture = sealSprite.texture;
                Destroy(sealSprite);
                break;
            }
            default:
                _ownedTexture = InkUiArtFactory.CreatePrimaryBrushButtonTexture(
                    texWidth, texHeight, ShuiMoPalette.InkDeep);
                break;
        }

        _builtStyle = buttonStyle;
        _builtUnderlineColor = underlineColorOverride;
        _bg.texture = _ownedTexture;
        if (old != null)
        {
            Destroy(old);
        }
    }

    void SetupLabel()
    {
        var existingLabel = transform.Find("Label");
        GameObject labelObj;
        if (existingLabel != null)
        {
            labelObj = existingLabel.gameObject;
            _label = labelObj.GetComponent<Text>() ?? labelObj.AddComponent<Text>();
        }
        else
        {
            labelObj = new GameObject("Label");
            labelObj.transform.SetParent(transform, false);
            _label = labelObj.AddComponent<Text>();
        }

        _label.text = buttonText;
        _label.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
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
        lrt.offsetMin = new Vector2(8f, 2f);
        lrt.offsetMax = new Vector2(-8f, -2f);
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
