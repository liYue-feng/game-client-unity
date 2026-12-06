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
/// 用不透底的宣纸笔腹托住墨色，避免战场深浅改变条的局部对比。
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

        _ownedTrackSprite = InkUiArtFactory.CreateHudPaperBrushSprite();
        _trackImage.sprite = _ownedTrackSprite;
        _trackImage.color = Color.white;
        _trackImage.raycastTarget = false;

        // 2. 填充区
        var fillAreaGo = transform.Find("Fill Area")?.gameObject;
        if (fillAreaGo == null)
        {
            fillAreaGo = new GameObject("Fill Area");
            fillAreaGo.transform.SetParent(transform, false);
            fillAreaGo.AddComponent<RectTransform>();
        }
        var areaRt = (RectTransform)fillAreaGo.transform;
        // 留纸边让进度刚出现时也清楚；数值归零时仍显示完整纸槽。
        areaRt.anchorMin = new Vector2(0.033f, 0.32f);
        areaRt.anchorMax = new Vector2(0.94f, 0.68f);
        areaRt.offsetMin = Vector2.zero;
        areaRt.offsetMax = Vector2.zero;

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

        _ownedFillSprite = InkUiArtFactory.CreateInkBrushBarFillSprite(256, 24);
        _fillImage.sprite = _ownedFillSprite;
        _fillImage.color = GetFillColor(variant);
        _fillImage.raycastTarget = false;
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

    private static Color GetFillColor(BrushBarVariant variant)
    {
        switch (variant)
        {
            case BrushBarVariant.Qi:
                return ShuiMoPalette.InkDeep;
            case BrushBarVariant.Exp:
                // 藤黄调赭石，保留暖色但不在宣纸上失去对比。
                return new Color32(0x9E, 0x68, 0x2F, 0xFF);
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
