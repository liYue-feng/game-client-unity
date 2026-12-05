using UnityEngine;

/// <summary>
/// 思源宋体子集。缺字体时退回内置字体，避免编辑器没导入完就打不开界面。
/// </summary>
public static class InkUiFont
{
    public const int Body = 16;
    public const int Label = 24;
    public const int Button = 32;
    public const int Title = 40;
    public const int Display = 48;

    public static Font BodyFont()
    {
        return Load("Fonts/SourceHanSerif/SourceHanSerifCN-Regular") ?? Builtin();
    }

    public static Font TitleFont()
    {
        return Load("Fonts/SourceHanSerif/SourceHanSerifCN-Bold") ?? BodyFont();
    }

    private static Font Load(string path)
    {
        return Resources.Load<Font>(path);
    }

    private static Font Builtin()
    {
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }
}
