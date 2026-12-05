using UnityEngine;

/// <summary>
/// docs/art-direction.md 第 2 节色板。新界面只用这些颜色。
/// </summary>
public static class InkArtColors
{
    public static readonly Color32 Sumi = new Color32(0x1A, 0x19, 0x17, 255);
    public static readonly Color32 Dense = new Color32(0x2E, 0x2B, 0x28, 255);
    public static readonly Color32 Mid = new Color32(0x4A, 0x46, 0x42, 255);
    public static readonly Color32 Pale = new Color32(0x8A, 0x85, 0x7E, 255);
    public static readonly Color32 Wash = new Color32(0xC9, 0xC3, 0xB8, 255);
    public static readonly Color32 Paper = new Color32(0xF2, 0xEC, 0xE0, 255);
    public static readonly Color32 Aged = new Color32(0xE6, 0xDD, 0xCB, 255);
    public static readonly Color32 Cinnabar = new Color32(0xB8, 0x32, 0x2A, 255);
    public static readonly Color32 Ochre = new Color32(0x9C, 0x6B, 0x3C, 255);
    public static readonly Color32 Cyan = new Color32(0x3D, 0x5A, 0x6C, 255);

    public static Color WithAlpha(Color32 color, byte alpha)
    {
        return new Color32(color.r, color.g, color.b, alpha);
    }
}
