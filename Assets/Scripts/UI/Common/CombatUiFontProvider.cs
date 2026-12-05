using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI 字体字重选项：正文使用 Regular，标题/强调标签与按钮使用 Bold。
/// </summary>
public enum UiFontWeight
{
    Regular = 0,
    Bold = 1
}

/// <summary>
/// 统一中文字体提供方（思源宋体 CN 子集版，SIL OFL 1.1）。
/// 优先从 Resources 加载项目子集字体；若目标字重缺失则按 Bold -> Regular -> LegacyRuntime.ttf 回退，
/// 确保微信小游戏与离线测试环境下始终可安全渲染且不创建任何额外 GameObject。
/// </summary>
public static class CombatUiFontProvider
{
    public const string RegularResourcePath = "Fonts/SourceHanSerif/SourceHanSerifCN-Regular";
    public const string BoldResourcePath = "Fonts/SourceHanSerif/SourceHanSerifCN-Bold";
    public const string LegacyFallbackResourcePath = "LegacyRuntime.ttf";

    // UI 5 档固定字号（以 960x540 为参考分辨率，任何文字不得小于 16px，见 docs/art-direction.md 第 6 节）
    public const int MinReadableFontSize = 16;
    public const int FontSizeBody = 16;      // 正文说明、辅助信息、进度数字
    public const int FontSizeCaption = 16;   // 兼容别名（不小于 16px）
    public const int FontSizeLabel = 20;     // 条目标题、按钮文字、分类页签
    public const int FontSizeSubTitle = 24;  // 分支标题、主按钮大字、子标题
    public const int FontSizeTitle = 32;     // 页面/弹窗主标题
    public const int FontSizeHero = 64;      // 主菜单大题字“剑”

    private static bool _regularAttempted;
    private static bool _boldAttempted;
    private static Font _cachedRegular;
    private static Font _cachedBold;
    private static Font _cachedFallback;

    public static Font GetRegularFont() => GetFont(UiFontWeight.Regular);

    public static Font GetTitleFont() => GetFont(UiFontWeight.Bold);

    public static Font GetFont(UiFontWeight weight = UiFontWeight.Regular)
    {
        if (weight == UiFontWeight.Bold)
        {
            if (!_boldAttempted || _cachedBold == null)
            {
                _boldAttempted = true;
                _cachedBold = Resources.Load<Font>(BoldResourcePath);
            }

            if (_cachedBold != null)
            {
                return _cachedBold;
            }
        }

        if (!_regularAttempted || _cachedRegular == null)
        {
            _regularAttempted = true;
            _cachedRegular = Resources.Load<Font>(RegularResourcePath);
        }

        if (_cachedRegular != null)
        {
            return _cachedRegular;
        }

        if (_cachedFallback == null)
        {
            _cachedFallback = Resources.GetBuiltinResource<Font>(LegacyFallbackResourcePath);
        }

        return _cachedFallback;
    }

    /// <summary>
    /// 供测试与自定义资源加载器验证回退链的纯解析方法（不修改静态缓存）。
    /// </summary>
    public static Font ResolveFont(
        UiFontWeight weight,
        Func<string, Font> resourceLoader,
        Func<string, Font> builtinLoader)
    {
        if (resourceLoader != null)
        {
            if (weight == UiFontWeight.Bold)
            {
                var bold = resourceLoader(BoldResourcePath);
                if (bold != null)
                {
                    return bold;
                }
            }

            var regular = resourceLoader(RegularResourcePath);
            if (regular != null)
            {
                return regular;
            }
        }

        return builtinLoader?.Invoke(LegacyFallbackResourcePath);
    }

    /// <summary>
    /// 为 UGUI Text 应用统一字体。
    /// 若已加载真 Bold 字重，则保持 FontStyle.Normal 避免叠加伪粗体发虚；
    /// 若回退至 Regular 或内置默认字体，则保留 fallbackStyle 维持层次。
    /// </summary>
    public static Font Apply(
        Text text,
        UiFontWeight weight = UiFontWeight.Regular,
        FontStyle fallbackStyle = FontStyle.Normal)
    {
        var font = GetFont(weight);
        if (text == null)
        {
            return font;
        }

        text.font = font;
        bool usingTrueBold = weight == UiFontWeight.Bold && _cachedBold != null && ReferenceEquals(font, _cachedBold);
        if (usingTrueBold && fallbackStyle == FontStyle.Bold)
        {
            text.fontStyle = FontStyle.Normal;
        }
        else if (usingTrueBold && fallbackStyle == FontStyle.BoldAndItalic)
        {
            text.fontStyle = FontStyle.Italic;
        }
        else
        {
            text.fontStyle = fallbackStyle;
        }

        return font;
    }

    /// <summary>
    /// 按给定 FontStyle 自动选择对应字重并应用到 UGUI Text。
    /// </summary>
    public static Font ApplyWithStyle(Text text, FontStyle style)
    {
        bool wantsBold = style == FontStyle.Bold || style == FontStyle.BoldAndItalic;
        return Apply(text, wantsBold ? UiFontWeight.Bold : UiFontWeight.Regular, style);
    }

    /// <summary>
    /// 为世界空间 TextMesh（如伤害飘字）应用统一字体，并同步材质避免字形方块。
    /// </summary>
    public static Font Apply(TextMesh textMesh, UiFontWeight weight = UiFontWeight.Bold)
    {
        var font = GetFont(weight);
        if (textMesh == null || font == null)
        {
            return font;
        }

        textMesh.font = font;
        var renderer = textMesh.GetComponent<MeshRenderer>();
        if (renderer != null && font.material != null)
        {
            renderer.sharedMaterial = font.material;
        }

        return font;
    }

    public static void ClearCache()
    {
        _regularAttempted = false;
        _boldAttempted = false;
        _cachedRegular = null;
        _cachedBold = null;
        _cachedFallback = null;
    }
}
