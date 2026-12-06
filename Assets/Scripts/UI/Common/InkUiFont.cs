using UnityEngine;

/// <summary>
/// 毛笔楷书子集。缺字体时退回内置字体，避免编辑器没导入完就打不开界面。
/// </summary>
public static class InkUiFont
{
    public const int Body = CombatUiFontProvider.FontSizeBody;
    public const int Label = 24;
    public const int Button = 32;
    public const int Title = 40;
    public const int Display = 48;

    public static Font BodyFont()
    {
        return CombatUiFontProvider.GetRegularFont();
    }

    public static Font TitleFont()
    {
        return CombatUiFontProvider.GetTitleFont();
    }
}
