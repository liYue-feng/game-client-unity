using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 毛笔进度条配色变体（对应 UIKit bars/ 真实毛笔笔刷纹理）。
/// </summary>
public enum BrushBarVariant
{
    Hp = 0,
    Qi = 1,
    Exp = 2,
    Boss = 3
}

/// <summary>
/// 可复用毛笔笔刷进度条组件（内含标准非交互 Slider，兼容 PlayerHPBar / StaminaBar / ExpBar / BossHPBar / 成就进度条）。
/// 优先使用 UIKit 的 bar-track + bar-hp/bar-qi/bar-exp 笔刷素材；若未导入则平滑回退至程序化毛笔笔刷精灵。
/// </summary>
[RequireComponent(typeof(RectTransform), typeof(Slider))]
public sealed class BrushBar : MonoBehaviour
{
    private Slider _slider;
    private Image _trackImage;
    private Image _fillImage;
    private Sprite _ownedTrackSprite;
    private Sprite _ownedFillSprite;

    public Slider Slider => _slider;
    public Image FillImage => _fillImage;
    public Image TrackImage => _trackImage;

    public static BrushBar Create(
        Transform parent,
        string name,
        BrushBarVariant variant,
        Vector2 size,
        Vector2 anchorMinMaxPivot,
        Vector2 anchoredPosition)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMinMaxPivot;
        rt.anchorMax = anchorMinMaxPivot;
        rt.pivot = anchorMinMaxPivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = anchoredPosition;

        var bar = go.AddComponent<BrushBar>();
        bar.Configure(variant, size);
        return bar;
    }

    public void Configure(BrushBarVariant variant, Vector2 size)
    {
        var rt = GetComponent<RectTransform>();
        rt.sizeDelta = size;

        _slider = GetComponent<Slider>() ?? gameObject.AddComponent<Slider>();
        _slider.interactable = false;
        _slider.transition = Selectable.Transition.None;

        ReleaseOwnedSprites();

        // 1. 笔刷槽底
        var bgGo = transform.Find("Background")?.gameObject;
        if (bgGo == null)
        {
            bgGo = new GameObject("Background");
            bgGo.transform.SetParent(transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            _trackImage = bgGo.AddComponent<Image>();
            _trackImage.raycastTarget = false;
        }
        else
        {
            _trackImage = bgGo.GetComponent<Image>() ?? bgGo.AddComponent<Image>();
        }

        Sprite kitTrack = InkUiKitAssets.BarTrack;
        if (kitTrack != null)
        {
            _trackImage.sprite = kitTrack;
            _trackImage.color = new Color(0.55f, 0.52f, 0.48f, 0.55f);
        }
        else
        {
            _ownedTrackSprite = InkUiArtFactory.CreateInkBarTrackSprite(
                Mathf.Max(32, Mathf.RoundToInt(size.x)),
                Mathf.Max(12, Mathf.RoundToInt(size.y)));
            _trackImage.sprite = _ownedTrackSprite;
            _trackImage.color = Color.white;
        }

        // 2. 填充区
        var fillAreaGo = transform.Find("Fill Area")?.gameObject;
        if (fillAreaGo == null)
        {
            fillAreaGo = new GameObject("Fill Area");
            fillAreaGo.transform.SetParent(transform, false);
            var areaRt = fillAreaGo.AddComponent<RectTransform>();
            areaRt.anchorMin = Vector2.zero;
            areaRt.anchorMax = Vector2.one;
            areaRt.offsetMin = new Vector2(2f, 1f);
            areaRt.offsetMax = new Vector2(-2f, -1f);
        }

        var fillGo = fillAreaGo.transform.Find("Fill")?.gameObject;
        if (fillGo == null)
        {
            fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(fillAreaGo.transform, false);
            var fillRt = fillGo.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.sizeDelta = Vector2.zero;
            _fillImage = fillGo.AddComponent<Image>();
            _fillImage.raycastTarget = false;
        }
        else
        {
            _fillImage = fillGo.GetComponent<Image>() ?? fillGo.AddComponent<Image>();
        }

        Sprite kitFill = GetFillSprite(variant);
        if (kitFill != null)
        {
            _fillImage.sprite = kitFill;
            _fillImage.color = Color.white;
        }
        else
        {
            _ownedFillSprite = InkUiArtFactory.CreateInkBrushBarFillSprite(
                Mathf.Max(32, Mathf.RoundToInt(size.x) - 4),
                Mathf.Max(10, Mathf.RoundToInt(size.y) - 2));
            _fillImage.sprite = _ownedFillSprite;
            _fillImage.color = GetFallbackFillColor(variant);
        }

        _slider.fillRect = _fillImage.rectTransform;
    }

    public void SetNormalizedValue(float normalized)
    {
        if (_slider != null)
        {
            _slider.minValue = 0f;
            _slider.maxValue = 1f;
            _slider.value = Mathf.Clamp01(normalized);
        }
    }

    private static Sprite GetFillSprite(BrushBarVariant variant)
    {
        switch (variant)
        {
            case BrushBarVariant.Qi:
                return InkUiKitAssets.BarQi;
            case BrushBarVariant.Exp:
                return InkUiKitAssets.BarExp;
            default:
                return InkUiKitAssets.BarHp;
        }
    }

    private static Color GetFallbackFillColor(BrushBarVariant variant)
    {
        switch (variant)
        {
            case BrushBarVariant.Qi:
                return ShuiMoPalette.InkDeep;
            case BrushBarVariant.Exp:
                return ShuiMoPalette.BurntSienna;
            default:
                return ShuiMoPalette.Vermillion;
        }
    }

    private void ReleaseOwnedSprites()
    {
        if (_ownedTrackSprite != null)
        {
            if (_trackImage != null && _trackImage.sprite == _ownedTrackSprite)
            {
                _trackImage.sprite = null;
            }
            if (_ownedTrackSprite.texture != null) Destroy(_ownedTrackSprite.texture);
            Destroy(_ownedTrackSprite);
            _ownedTrackSprite = null;
        }

        if (_ownedFillSprite != null)
        {
            if (_fillImage != null && _fillImage.sprite == _ownedFillSprite)
            {
                _fillImage.sprite = null;
            }
            if (_ownedFillSprite.texture != null) Destroy(_ownedFillSprite.texture);
            Destroy(_ownedFillSprite);
            _ownedFillSprite = null;
        }
    }

    private void OnDestroy()
    {
        ReleaseOwnedSprites();
    }
}
