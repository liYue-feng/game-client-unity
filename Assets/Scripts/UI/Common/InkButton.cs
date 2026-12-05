using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨风格按钮 — 配合 Unity Button 使用，自动创建水墨纹理背景和书法文字。
/// 用法: go.AddComponent<InkButton>().buttonText = "开始游戏";
///       go.GetComponent<Button>().onClick.AddListener(() => ...);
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

    private Text _label;
    private RawImage _bg;
    private Texture2D _ownedTexture;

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
        RefreshLabel();
    }

    private void RefreshLabel()
    {
        if (_label == null)
            return;

        _label.text = buttonText;
        _label.fontSize = fontSize;
        _label.color = inkColor;
    }

    void SetupBackground()
    {
        var existingBg = GetComponent<RawImage>();
        if (existingBg == null)
            _bg = gameObject.AddComponent<RawImage>();
        else
            _bg = existingBg;

        var rt = GetComponent<RectTransform>();
        if (rt.sizeDelta == Vector2.zero)
            rt.sizeDelta = new Vector2(240, 60);

        int texWidth = Mathf.Max(1, Mathf.RoundToInt(rt.sizeDelta.x));
        int texHeight = Mathf.Max(1, Mathf.RoundToInt(rt.sizeDelta.y));
        _ownedTexture = CreateInkButtonTex(texWidth, texHeight);
        _bg.texture = _ownedTexture;

        var button = GetComponent<Button>();
        if (button != null)
        {
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color32(0xF2, 0xEC, 0xE0, 0xFF);
            colors.pressedColor = new Color32(0xC9, 0xC3, 0xB8, 0xFF); // 按下墨晕加深
            colors.disabledColor = new Color32(0x8A, 0x85, 0x7E, 0xCC); // 禁用态降为淡墨 #8A857E
            colors.fadeDuration = 0.18f; // 180ms 墨晕过渡（150-250ms 规范区间）
            button.colors = colors;
        }
    }

    void SetupLabel()
    {
        var labelObj = new GameObject("Label");
        labelObj.transform.SetParent(transform, false);

        _label = labelObj.AddComponent<Text>();
        _label.text = buttonText;
        _label.fontSize = fontSize;
        _label.alignment = TextAnchor.MiddleCenter;
        _label.color = inkColor;
        CombatUiFontProvider.Apply(_label, UiFontWeight.Bold);
        _label.raycastTarget = false;

        var lrt = labelObj.GetComponent<RectTransform>();
        if (lrt == null)
            lrt = labelObj.AddComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = Vector2.zero;
        lrt.offsetMax = Vector2.zero;
    }

    Texture2D CreateInkButtonTex(int w, int h)
    {
        var tex = new Texture2D(w, h);
        var colors = new Color32[w * h];
        var paperColor = new Color32(0xE6, 0xDD, 0xCB, 255); // 旧纸 #E6DDCB
        var inkBorder = new Color32(0x1A, 0x19, 0x17, 230);  // 焦墨 #1A1917
        var inkHover = new Color32(0x4A, 0x46, 0x42, 255);   // 重墨 #4A4642
        int borderW = 4;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int idx = y * w + x;
                int borderDist = Mathf.Min(
                    Mathf.Min(x, w - 1 - x),
                    Mathf.Min(y, h - 1 - y)
                );

                if (borderDist < borderW)
                {
                    float noise = Mathf.PerlinNoise(x * 0.3f, y * 0.3f);
                    float t = noise > 0.35f ? 1f : 0.4f;
                    colors[idx] = Color32.Lerp(paperColor, inkBorder, t);
                }
                else if (borderDist < borderW + 12)
                {
                    float fade = 1f - (borderDist - borderW) / 12f;
                    colors[idx] = Color32.Lerp(paperColor, inkHover, fade);
                }
                else
                {
                    float noise = Mathf.PerlinNoise(x * 0.06f, y * 0.06f);
                    byte grain = (byte)(noise * 15);
                    colors[idx] = new Color32(
                        (byte)(paperColor.r - grain),
                        (byte)(paperColor.g - grain),
                        (byte)(paperColor.b - grain),
                        255);
                }
            }
        }
        tex.SetPixels32(colors);
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply();
        return tex;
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
