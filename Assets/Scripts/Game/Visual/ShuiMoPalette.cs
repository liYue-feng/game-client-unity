using UnityEngine;

/// <summary>
/// 水墨调色板：shuimo-ui 设计系统的色卡。
/// 所有颜色以中国传统水墨画颜料命名。
///
/// 参考：shuimo-ui (janghood/shuimo-ui)
/// </summary>
public static class ShuiMoPalette
{
    // ====== 墨色系 (Ink Scale，严格对齐 docs/art-direction.md 第 2 节固定色板) ======
    /// <summary>焦墨 #1A1917 — 最深轮廓、角色剪影与主文字</summary>
    public static readonly Color InkBlack      = new Color32(0x1A, 0x19, 0x17, 0xFF);
    /// <summary>浓墨 #2E2B28 — 主体暗部</summary>
    public static readonly Color InkDeep       = new Color32(0x2E, 0x2B, 0x28, 0xFF);
    /// <summary>重墨 #4A4642 — 中间调</summary>
    public static readonly Color InkMedium     = new Color32(0x4A, 0x46, 0x42, 0xFF);
    /// <summary>淡墨 #8A857E — 远景、次要元素与禁用态</summary>
    public static readonly Color InkLight      = new Color32(0x8A, 0x85, 0x7E, 0xFF);
    /// <summary>清墨 #C9C3B8 — 晕染、最远景</summary>
    public static readonly Color InkPale       = new Color32(0xC9, 0xC3, 0xB8, 0xFF);

    // ====== 宣纸色 (Paper) ======
    /// <summary>宣纸 #F2ECE0 — 主背景</summary>
    public static readonly Color RicePaper     = new Color32(0xF2, 0xEC, 0xE0, 0xFF);
    /// <summary>旧纸 #E6DDCB — 面板、卡片</summary>
    public static readonly Color AgedPaper     = new Color32(0xE6, 0xDD, 0xCB, 0xFF);

    // ====== 传统颜料 (Traditional Pigments) ======
    /// <summary>朱砂 #B8322A — 点睛（面积不超过画面 5%）</summary>
    public static readonly Color Vermillion    = new Color32(0xB8, 0x32, 0x2A, 0xFF);
    /// <summary>花青 #3D5A6C — 少量冷色（水、冰、夜）</summary>
    public static readonly Color FlowerBlue    = new Color32(0x3D, 0x5A, 0x6C, 0xFF);
    /// <summary>藤黄 — 暖色点缀（向赭石调和，避免高饱和）</summary>
    public static readonly Color Gamboge       = new Color32(0x9C, 0x6B, 0x3C, 0xFF);
    /// <summary>赭石 #9C6B3C — 少量暖色（木、土、金币）</summary>
    public static readonly Color BurntSienna   = new Color32(0x9C, 0x6B, 0x3C, 0xFF);
    /// <summary>靛蓝 — 花青调和深色</summary>
    public static readonly Color Indigo        = new Color32(0x3D, 0x5A, 0x6C, 0xFF);
    /// <summary>墨紫 — 浓墨与朱砂低饱和调和</summary>
    public static readonly Color InkPurple     = new Color32(0x4A, 0x38, 0x3C, 0xFF);
    /// <summary>石青墨绿 — 花青与淡墨调和，禁用荧光绿</summary>
    public static readonly Color JadeGreen     = new Color32(0x46, 0x63, 0x58, 0xFF);

    // ====== 别名（兼容旧代码） ======
    public static Color CinnabarRed => Vermillion;
    public static Color ThickInk => InkDeep;

    // ====== 工具方法 ======
    /// <summary>颜色线性插值</summary>
    public static Color Interpolate(Color a, Color b, float t)
    {
        return Color.Lerp(a, b, Mathf.Clamp01(t));
    }

    // ====== 水墨晕染 (Wash Gradients) ======
    /// <summary>浓墨到淡墨的渐变 — 用于笔触效果</summary>
    public static Color InkGradient(float t)
    {
        return Color.Lerp(InkBlack, InkPale, Mathf.Clamp01(t));
    }

    /// <summary>朱砂晕染 — 从饱和度高的红到淡红</summary>
    public static Color VermillionWash(float t)
    {
        return Color.Lerp(Vermillion, new Color(0.90f, 0.70f, 0.65f, 0.3f), Mathf.Clamp01(t));
    }
}