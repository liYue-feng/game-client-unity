using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 水墨按钮统一视觉样式（严格遵守 docs/art-direction.md 第 6 节）：
/// - Primary：浓墨笔刷底（btn-ink-a）+ 宣纸白字
/// - PrimaryVermilion：朱砂毛笔笔刷底（btn-vermilion）+ 宣纸白字（最高优先级主 CTA：开始战斗、下一关、出战）
/// - Secondary：墨字 + 下方一笔淡墨飞白（btn-sub-a/b，无矩形框）
/// - Seal：朱砂方印底（seal-square）+ 宣纸白字（克制点睛操作：成就领取、重连、印章按钮）
/// - BackStroke：回锋返回笔触（back-stroke）+ 宣纸白字（替代西式返回箭头）
/// </summary>
public enum InkButtonStyle
{
    /// <summary>主按钮：浓墨毛笔笔刷底 + 宣纸白字</summary>
    Primary = 0,
    /// <summary>次按钮：墨字 + 下方一笔淡墨飞白（无矩形框）</summary>
    Secondary = 1,
    /// <summary>朱砂小印按钮：朱砂篆刻方印 + 宣纸白字</summary>
    Seal = 2,
    /// <summary>朱砂主按钮：朱砂毛笔重笔底 + 宣纸白字（最强视觉焦点）</summary>
    PrimaryVermilion = 3,
    /// <summary>返回笔触按钮：一笔回锋墨迹 + 宣纸字（严禁西式箭头）</summary>
    BackStroke = 4,
    /// <summary>主菜单次按钮：左侧小墨圈 + 浓墨笔刷底 + 宣纸白字（1:1 对齐概念稿 A-splash_1-menu）</summary>
    MenuSubInk = 5,

    // ====== 向后兼容别名 ======
    PrimaryFrame = Primary,
    BrushUnderline = Secondary,
    BrushUnderlineSubtle = Secondary,
    VermillionAccent = Seal
}

/// <summary>
/// 可复用水墨风格按钮组件 — 配合 Unity Button 使用，优先加载 UIKit 真实毛笔笔刷素材，
/// 辅以马善政楷书（缺字自动回退思源宋体）、按下 180ms 墨晕叠加与淡墨禁用态。
/// </summary>
[RequireComponent(typeof(Button), typeof(RectTransform))]
public class InkButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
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
    [Tooltip("按钮字体角色（默认马善政楷书，缺字自动回退思源宋体）")]
    public UiFontRole fontRole = UiFontRole.Calligraphy;

    private Text _label;
    private Image _hitTarget;
    private Image _visualBg;
    private Image _pressBloomImage;
    private Image _leftCircleImage;
    private Sprite _ownedCircleSprite;
    private Button _button;
    private Sprite _ownedFallbackSprite;
    private InkButtonStyle _builtStyle;
    private Color _builtUnderlineColor;
    private bool _hasExplicitTextColor;
    private bool _lastInteractable = true;
    private float _pressBloomAlpha;
    private float _pressBloomTarget;

    public Text Label => _label;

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
        TextAnchor alignment = TextAnchor.MiddleCenter,
        UiFontRole fontRole = UiFontRole.Calligraphy)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = size;

        var inkBtn = go.AddComponent<InkButton>();
        inkBtn.fontRole = fontRole;
        inkBtn.ConfigureStyle(style, label, fontSize, textColor, alignment);

        var button = go.GetComponent<Button>();
        if (onClick != null)
        {
            button.onClick.AddListener(() => onClick());
        }

        return button;
    }

    private void Awake()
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

    private void OnValidate()
    {
        fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        RefreshLabel();
    }

    private void Start()
    {
        if (_builtStyle != buttonStyle || _builtUnderlineColor != underlineColorOverride)
        {
            RebuildBackgroundVisual();
        }

        RefreshLabel();
        SyncInteractableVisual(force: true);
    }

    private void LateUpdate()
    {
        SyncInteractableVisual(force: false);
        UpdatePressBloom();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (_button == null || _button.interactable)
        {
            _pressBloomTarget = 1f;
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _pressBloomTarget = 0f;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        _pressBloomTarget = 0f;
    }

    /// <summary>在运行时显式配置按钮样式并立即重建笔触与文本</summary>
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

        if (_hitTarget == null)
        {
            SetupBackground();
        }
        else
        {
            RebuildBackgroundVisual();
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
            case InkButtonStyle.PrimaryVermilion:
            case InkButtonStyle.Seal:
            case InkButtonStyle.BackStroke:
            case InkButtonStyle.MenuSubInk:
                return ShuiMoPalette.RicePaper;
            default:
                return ShuiMoPalette.InkBlack;
        }
    }

    private void RefreshLabel()
    {
        if (_label == null)
        {
            return;
        }

        _label.text = buttonText;
        _label.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        _label.alignment = textAlignment;
        CombatUiFontProvider.ApplyRole(_label, fontRole, FontStyle.Bold);

        var lrt = _label.rectTransform;
        if (buttonStyle == InkButtonStyle.Secondary)
        {
            lrt.offsetMin = new Vector2(8f, 6f);
            lrt.offsetMax = new Vector2(-8f, -2f);
        }
        else if (buttonStyle == InkButtonStyle.BackStroke)
        {
            lrt.offsetMin = new Vector2(2f, 2f);
            lrt.offsetMax = new Vector2(-6f, -2f);
        }
        else if (buttonStyle == InkButtonStyle.MenuSubInk)
        {
            lrt.offsetMin = new Vector2(28f, 2f);
            lrt.offsetMax = new Vector2(-8f, -2f);
        }
        else
        {
            lrt.offsetMin = new Vector2(8f, 2f);
            lrt.offsetMax = new Vector2(-8f, -2f);
        }

        if (_label != null)
        {
            var shadow = _label.GetComponent<Shadow>();
            if (buttonStyle == InkButtonStyle.BackStroke)
            {
                if (shadow == null)
                {
                    shadow = _label.gameObject.AddComponent<Shadow>();
                }
                shadow.effectColor = new Color(0.08f, 0.07f, 0.06f, 0.72f);
                shadow.effectDistance = new Vector2(1f, -1f);
                shadow.enabled = true;
            }
            else if (shadow != null)
            {
                shadow.enabled = false;
            }
        }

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
        if (!interactable)
        {
            _pressBloomTarget = 0f;
            _pressBloomAlpha = 0f;
            if (_pressBloomImage != null)
            {
                _pressBloomImage.color = new Color(1f, 1f, 1f, 0f);
            }
        }

        if (_label != null)
        {
            if (interactable)
            {
                _label.color = inkColor;
            }
            else
            {
                _label.color = buttonStyle == InkButtonStyle.Secondary
                    ? ShuiMoPalette.InkLight
                    : ShuiMoPalette.InkPale;
            }
        }
    }

    private void UpdatePressBloom()
    {
        if (_pressBloomImage == null)
        {
            return;
        }

        if (Mathf.Approximately(_pressBloomAlpha, _pressBloomTarget))
        {
            return;
        }

        // 180ms 墨晕平滑过渡（unscaledDeltaTime 兼容暂停态，无过冲）
        float step = Time.unscaledDeltaTime / 0.18f;
        _pressBloomAlpha = Mathf.MoveTowards(_pressBloomAlpha, _pressBloomTarget, step);
        float maxBloom = buttonStyle == InkButtonStyle.Secondary ? 0.24f : 0.30f;
        _pressBloomImage.color = new Color(1f, 1f, 1f, _pressBloomAlpha * maxBloom);
    }

    private void SetupBackground()
    {
        var rt = GetComponent<RectTransform>();
        if (rt.sizeDelta == Vector2.zero)
        {
            rt.sizeDelta = new Vector2(184f, 48f);
        }

        // 根物体挂透明热区 Image（保证点击区域完整覆盖整个按钮，笔刷图片可按自身比例排布）
        _hitTarget = GetComponent<Image>();
        if (_hitTarget == null)
        {
            _hitTarget = gameObject.AddComponent<Image>();
        }

        _hitTarget.color = new Color(1f, 1f, 1f, 0.001f);
        _hitTarget.raycastTarget = true;

        var pressGo = transform.Find("PressBloom")?.gameObject;
        if (pressGo == null)
        {
            pressGo = new GameObject("PressBloom");
            pressGo.transform.SetParent(transform, false);
            pressGo.transform.SetAsFirstSibling();
            var prt = pressGo.AddComponent<RectTransform>();
            prt.anchorMin = Vector2.zero;
            prt.anchorMax = Vector2.one;
            prt.offsetMin = new Vector2(-10f, -6f);
            prt.offsetMax = new Vector2(10f, 6f);
            _pressBloomImage = pressGo.AddComponent<Image>();
            _pressBloomImage.raycastTarget = false;
        }
        else
        {
            _pressBloomImage = pressGo.GetComponent<Image>() ?? pressGo.AddComponent<Image>();
        }

        _pressBloomImage.sprite = InkUiKitAssets.BtnPress;
        _pressBloomImage.color = new Color(1f, 1f, 1f, 0f);
        _pressBloomImage.enabled = _pressBloomImage.sprite != null;

        var bgGo = transform.Find("BrushVisual")?.gameObject;
        if (bgGo == null)
        {
            bgGo = new GameObject("BrushVisual");
            bgGo.transform.SetParent(transform, false);
            bgGo.transform.SetSiblingIndex(1);
            bgGo.AddComponent<RectTransform>();
            _visualBg = bgGo.AddComponent<Image>();
            _visualBg.raycastTarget = false;
        }
        else
        {
            _visualBg = bgGo.GetComponent<Image>() ?? bgGo.AddComponent<Image>();
        }

        RebuildBackgroundVisual();

        if (_button == null)
        {
            _button = GetComponent<Button>();
        }

        if (_button != null)
        {
            _button.targetGraphic = _visualBg;
            var colors = _button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color32(0xF6, 0xF2, 0xEA, 0xFF);
            colors.pressedColor = new Color32(0xC2, 0xBB, 0xAE, 0xFF);
            colors.disabledColor = new Color32(0x8A, 0x85, 0x7E, 0xA8);
            colors.fadeDuration = 0.18f;
            _button.colors = colors;
        }
    }

    private void RebuildBackgroundVisual()
    {
        if (_visualBg == null)
        {
            return;
        }

        var rt = GetComponent<RectTransform>();
        var visualRt = _visualBg.rectTransform;
        ReleaseOwnedFallbackSprite();
        SetLeftCircleVisible(false);

        Sprite kitSprite = null;
        Color tint = Color.white;

        switch (buttonStyle)
        {
            case InkButtonStyle.PrimaryVermilion:
                kitSprite = InkUiKitAssets.BtnVermilion;
                StretchVisual(visualRt, Vector2.zero, Vector2.zero);
                _visualBg.preserveAspect = false;
                break;

            case InkButtonStyle.MenuSubInk:
                kitSprite = (Mathf.Abs(gameObject.name.GetHashCode()) % 2 == 0)
                    ? (InkUiKitAssets.BtnInkA ?? InkUiKitAssets.BtnInkB)
                    : (InkUiKitAssets.BtnInkB ?? InkUiKitAssets.BtnInkA);
                // 右侧浓墨笔刷条 + 左侧手绘小墨圈（严格对齐概念稿 A-splash_1-menu）
                visualRt.anchorMin = new Vector2(0.13f, -0.06f);
                visualRt.anchorMax = new Vector2(1.02f, 1.06f);
                visualRt.pivot = new Vector2(0.5f, 0.5f);
                visualRt.offsetMin = Vector2.zero;
                visualRt.offsetMax = Vector2.zero;
                _visualBg.preserveAspect = false;
                SetLeftCircleVisible(true);
                break;

            case InkButtonStyle.Secondary:
                kitSprite = (Mathf.Abs(gameObject.name.GetHashCode()) % 2 == 0)
                    ? InkUiKitAssets.BtnSubA
                    : InkUiKitAssets.BtnSubB;
                // 淡墨飞白笔触置于文字下方，轻盈通透无方框感
                visualRt.anchorMin = new Vector2(0.04f, 0f);
                visualRt.anchorMax = new Vector2(0.96f, 0f);
                visualRt.pivot = new Vector2(0.5f, 0f);
                visualRt.anchoredPosition = new Vector2(0f, 0f);
                visualRt.sizeDelta = new Vector2(0f, 12f);
                _visualBg.preserveAspect = false;
                tint = underlineColorOverride.a > 0.01f
                    ? new Color(underlineColorOverride.r, underlineColorOverride.g, underlineColorOverride.b, 0.85f)
                    : new Color(0.54f, 0.52f, 0.49f, 0.78f);
                break;

            case InkButtonStyle.Seal:
                // 实心朱砂篆刻印章：高可读宣纸白字，兼顾方印质感
                kitSprite = null;
                StretchVisual(visualRt, Vector2.zero, Vector2.zero);
                _visualBg.preserveAspect = false;
                break;

            case InkButtonStyle.BackStroke:
                kitSprite = InkUiKitAssets.BackStroke;
                StretchVisual(visualRt, Vector2.zero, Vector2.zero);
                _visualBg.preserveAspect = false;
                break;

            default:
                kitSprite = InkUiKitAssets.BtnInkA ?? InkUiKitAssets.BtnInkB;
                StretchVisual(visualRt, Vector2.zero, Vector2.zero);
                _visualBg.preserveAspect = false;
                break;
        }

        if (kitSprite != null)
        {
            _visualBg.sprite = kitSprite;
            _visualBg.color = tint;
        }
        else
        {
            int texWidth = Mathf.Clamp(Mathf.RoundToInt(rt.sizeDelta.x * 1.5f), 64, 420);
            int texHeight = Mathf.Clamp(Mathf.RoundToInt(rt.sizeDelta.y * 1.5f), 32, 160);
            if (buttonStyle == InkButtonStyle.Seal)
            {
                int sealSize = Mathf.Clamp(Mathf.Max(texWidth, texHeight), 64, 128);
                _ownedFallbackSprite = InkUiArtFactory.CreateSealSprite(sealSize, ShuiMoPalette.Vermillion);
                _visualBg.sprite = _ownedFallbackSprite;
                _visualBg.color = Color.white;
            }
            else if (buttonStyle == InkButtonStyle.Secondary)
            {
                StretchVisual(visualRt, Vector2.zero, Vector2.zero);
                Color strokeCol = underlineColorOverride.a > 0.01f ? underlineColorOverride : ShuiMoPalette.InkLight;
                var tex = InkUiArtFactory.CreateBrushUnderlineTexture(texWidth, texHeight, strokeCol, 0.78f, false);
                _ownedFallbackSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                _visualBg.sprite = _ownedFallbackSprite;
                _visualBg.color = Color.white;
            }
            else
            {
                Color baseCol = buttonStyle == InkButtonStyle.PrimaryVermilion
                    ? (Color)ShuiMoPalette.Vermillion
                    : (Color)ShuiMoPalette.InkDeep;
                var tex = InkUiArtFactory.CreatePrimaryBrushButtonTexture(texWidth, texHeight, baseCol);
                _ownedFallbackSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                _visualBg.sprite = _ownedFallbackSprite;
                _visualBg.color = Color.white;
            }
        }

        _builtStyle = buttonStyle;
        _builtUnderlineColor = underlineColorOverride;
    }

    private static void StretchVisual(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    private void SetupLabel()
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

        labelObj.transform.SetAsLastSibling();
        _label.text = buttonText;
        _label.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        _label.alignment = textAlignment;
        _label.color = inkColor;
        _label.verticalOverflow = VerticalWrapMode.Overflow;
        _label.horizontalOverflow = HorizontalWrapMode.Overflow;
        CombatUiFontProvider.ApplyRole(_label, fontRole, FontStyle.Bold);
        _label.raycastTarget = false;

        var lrt = labelObj.GetComponent<RectTransform>();
        if (lrt == null)
        {
            lrt = labelObj.AddComponent<RectTransform>();
        }

        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        RefreshLabel();
    }

    private void SetLeftCircleVisible(bool visible)
    {
        if (!visible)
        {
            if (_leftCircleImage != null)
            {
                _leftCircleImage.enabled = false;
            }
            return;
        }

        if (_leftCircleImage == null)
        {
            var circleGo = new GameObject("LeftInkCircle");
            circleGo.transform.SetParent(transform, false);
            circleGo.transform.SetSiblingIndex(2);
            var crt = circleGo.AddComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 0.08f);
            crt.anchorMax = new Vector2(0.17f, 0.92f);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;
            _leftCircleImage = circleGo.AddComponent<Image>();
            _leftCircleImage.preserveAspect = true;
            _leftCircleImage.raycastTarget = false;
            _ownedCircleSprite = InkUiArtFactory.CreateTalentNodeCircleSprite(
                64,
                new Color(ShuiMoPalette.RicePaper.r, ShuiMoPalette.RicePaper.g, ShuiMoPalette.RicePaper.b, 0.85f),
                ShuiMoPalette.InkBlack,
                filled: false,
                vermillionCue: false,
                selectedRing: false);
            _leftCircleImage.sprite = _ownedCircleSprite;
            _leftCircleImage.color = Color.white;
        }

        _leftCircleImage.enabled = true;
    }

    private void ReleaseOwnedFallbackSprite()
    {
        if (_ownedFallbackSprite == null)
        {
            return;
        }

        if (_visualBg != null && _visualBg.sprite == _ownedFallbackSprite)
        {
            _visualBg.sprite = null;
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
        ReleaseOwnedFallbackSprite();
        if (_ownedCircleSprite != null)
        {
            if (_leftCircleImage != null && _leftCircleImage.sprite == _ownedCircleSprite)
            {
                _leftCircleImage.sprite = null;
            }
            if (_ownedCircleSprite.texture != null) Destroy(_ownedCircleSprite.texture);
            Destroy(_ownedCircleSprite);
            _ownedCircleSprite = null;
        }
        _visualBg = null;
        _pressBloomImage = null;
        _leftCircleImage = null;
        _hitTarget = null;
    }
}
