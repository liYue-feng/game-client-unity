using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 篆刻印章形状（对应 UIKit seals/ 空白印底，文字一律由 Unity 字体渲染，严禁伪字）。
/// </summary>
public enum SealShape
{
    Square = 0,
    Round = 1,
    Oval = 2,
    Vertical = 3
}

/// <summary>
/// 可复用朱砂/墨色篆刻印章徽章组件（用于“墨剑”题印、“胜/败”结算印、等级印、“通”通关印、排行名次印等）。
/// 支持两种经典金石样式：
/// - 阴文实心朱砂印（solidFill = true）：朱砂印泥实心底 + 宣纸白字（如“1级”“墨剑”“胜”）；
/// - 阳文朱砂边框印（solidFill = false）：UIKit 空白篆刻框（seal-square/round/oval）+ 宣纸微底 + 朱砂文字（如“通”“落败”）。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public sealed class SealBadge : MonoBehaviour
{
    private Image _sealImage;
    private Image _paperFill;
    private Text _label;
    private Sprite _ownedSprite;

    public Text Label => _label;
    public Image SealImage => _sealImage;

    public static SealBadge Create(
        Transform parent,
        string name,
        string content,
        SealShape shape,
        Vector2 size,
        int fontSize = CombatUiFontProvider.FontSizeBody,
        bool solidFill = true,
        Color? sealColor = null,
        UiFontRole fontRole = UiFontRole.Calligraphy)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = size;

        var badge = go.AddComponent<SealBadge>();
        badge.Configure(content, shape, size, fontSize, solidFill, sealColor, fontRole);
        return badge;
    }

    public void Configure(
        string content,
        SealShape shape,
        Vector2 size,
        int fontSize = CombatUiFontProvider.FontSizeBody,
        bool solidFill = true,
        Color? sealColor = null,
        UiFontRole fontRole = UiFontRole.Calligraphy)
    {
        var rt = GetComponent<RectTransform>();
        rt.sizeDelta = size;
        Color stampColor = sealColor ?? (Color)ShuiMoPalette.Vermillion;

        ReleaseOwnedSprite();

        if (_sealImage == null)
        {
            _sealImage = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
        }

        _sealImage.raycastTarget = false;

        if (shape == SealShape.Vertical)
        {
            if (_paperFill != null)
            {
                _paperFill.enabled = false;
            }

            _ownedSprite = InkUiArtFactory.CreateVerticalSealFrameSprite(56, 128, stampColor);
            _sealImage.sprite = _ownedSprite;
            _sealImage.color = Color.white;
            _sealImage.preserveAspect = false;
        }
        else if (solidFill)
        {
            if (_paperFill != null)
            {
                _paperFill.enabled = false;
            }

            int px = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(size.x, size.y) * 1.6f), 64, 160);
            _ownedSprite = InkUiArtFactory.CreateSealSprite(px, stampColor);
            _sealImage.sprite = _ownedSprite;
            _sealImage.color = Color.white;
            _sealImage.preserveAspect = shape != SealShape.Oval;
        }
        else
        {
            Sprite frame = GetFrameSprite(shape);
            if (frame != null)
            {
                EnsurePaperUnderlay();
                _paperFill.enabled = true;
                _paperFill.color = new Color(
                    ShuiMoPalette.RicePaper.r,
                    ShuiMoPalette.RicePaper.g,
                    ShuiMoPalette.RicePaper.b,
                    0.82f);

                _sealImage.sprite = frame;
                // 若非默认朱砂，轻染色以支持焦墨/淡墨印章（如败局墨印）
                bool isVermilion = Mathf.Abs(stampColor.r - ShuiMoPalette.Vermillion.r) < 0.05f
                    && Mathf.Abs(stampColor.g - ShuiMoPalette.Vermillion.g) < 0.05f;
                _sealImage.color = isVermilion ? Color.white : stampColor;
                _sealImage.preserveAspect = true;
            }
            else
            {
                int px = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(size.x, size.y) * 1.6f), 64, 160);
                _ownedSprite = InkUiArtFactory.CreateSealSprite(px, stampColor);
                _sealImage.sprite = _ownedSprite;
                _sealImage.color = Color.white;
            }
        }

        EnsureLabel();
        _label.text = content;
        _label.fontSize = Mathf.Max(CombatUiFontProvider.MinReadableFontSize, fontSize);
        _label.color = (solidFill && shape != SealShape.Vertical) ? (Color)ShuiMoPalette.RicePaper : stampColor;
        _label.lineSpacing = shape == SealShape.Vertical ? 0.95f : 0.88f;
        CombatUiFontProvider.ApplyRole(_label, fontRole, FontStyle.Bold);
    }

    public void SetText(string content)
    {
        if (_label != null)
        {
            _label.text = content;
        }
    }

    private void EnsurePaperUnderlay()
    {
        if (_paperFill != null)
        {
            return;
        }

        var fillGo = new GameObject("PaperUnderlay");
        fillGo.transform.SetParent(transform, false);
        fillGo.transform.SetAsFirstSibling();
        var frt = fillGo.AddComponent<RectTransform>();
        frt.anchorMin = new Vector2(0.08f, 0.08f);
        frt.anchorMax = new Vector2(0.92f, 0.92f);
        frt.offsetMin = Vector2.zero;
        frt.offsetMax = Vector2.zero;
        _paperFill = fillGo.AddComponent<Image>();
        _paperFill.raycastTarget = false;
    }

    private void EnsureLabel()
    {
        if (_label != null)
        {
            return;
        }

        var textGo = new GameObject("SealText");
        textGo.transform.SetParent(transform, false);
        var trt = textGo.AddComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(2f, 2f);
        trt.offsetMax = new Vector2(-2f, -2f);

        _label = textGo.AddComponent<Text>();
        _label.alignment = TextAnchor.MiddleCenter;
        _label.horizontalOverflow = HorizontalWrapMode.Overflow;
        _label.verticalOverflow = VerticalWrapMode.Overflow;
        _label.raycastTarget = false;
    }

    private static Sprite GetFrameSprite(SealShape shape)
    {
        switch (shape)
        {
            case SealShape.Round:
                return InkUiKitAssets.SealRound;
            case SealShape.Oval:
                return InkUiKitAssets.SealOval;
            default:
                return InkUiKitAssets.SealSquare;
        }
    }

    private void ReleaseOwnedSprite()
    {
        if (_ownedSprite == null)
        {
            return;
        }

        if (_sealImage != null && _sealImage.sprite == _ownedSprite)
        {
            _sealImage.sprite = null;
        }

        if (_ownedSprite.texture != null)
        {
            Destroy(_ownedSprite.texture);
        }

        Destroy(_ownedSprite);
        _ownedSprite = null;
    }

    private void OnDestroy()
    {
        ReleaseOwnedSprite();
    }
}
