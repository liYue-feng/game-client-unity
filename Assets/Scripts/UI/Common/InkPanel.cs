using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨风格面板背景 — 旧纸底色 + 手工提按不规则墨边（无圆角阴影和机器噪点）。
/// </summary>
public class InkPanel : MonoBehaviour
{
    public int panelWidth = 600;
    public int panelHeight = 400;
    public int borderSize = 4;

    private RawImage _bg;
    private Texture2D _ownedTexture;

    void Awake()
    {
        Configure(panelWidth, panelHeight);
    }

    public void Configure(int width, int height)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "Panel width must be positive.");
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "Panel height must be positive.");
        }

        panelWidth = width;
        panelHeight = height;

        var rect = GetComponent<RectTransform>();
        if (rect == null) { rect = gameObject.AddComponent<RectTransform>(); }
        rect.sizeDelta = new Vector2(panelWidth, panelHeight);

        if (_bg == null)
        {
            _bg = GetComponent<RawImage>();
            if (_bg == null)
            {
                _bg = gameObject.AddComponent<RawImage>();
            }
        }

        var oldOwnedTexture = _ownedTexture;
        _ownedTexture = InkUiArtFactory.CreateAgedPaperPanelTexture(
            panelWidth,
            panelHeight,
            ShuiMoPalette.AgedPaper,
            ShuiMoPalette.InkDeep,
            borderThickness: Mathf.Max(2.5f, borderSize * 0.75f));
        _bg.texture = _ownedTexture;
        if (oldOwnedTexture != null)
        {
            Destroy(oldOwnedTexture);
        }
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

        var ownedTexture = _ownedTexture;
        _ownedTexture = null;
        Destroy(ownedTexture);
        _bg = null;
    }
}
