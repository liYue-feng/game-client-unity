using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI 字体字重选项（兼容旧接口）：正文使用 Regular，标题/强调标签与按钮使用 Bold。
/// </summary>
public enum UiFontWeight
{
    Regular = 0,
    Bold = 1
}

/// <summary>
/// UI 3 字体层级角色（严格遵守 docs/art-direction.md 第 6 节）：
/// - HeroTitle：志莽行书 ZhiMangXing（主标题“剑”、大章节名、胜利/落败大字）
/// - Calligraphy：马善政楷书 MaShanZheng（按钮、关卡名、卷轴标题、印章字）
/// - Body：思源宋体 Regular（正文说明、数值、辅助信息、标点回退）
/// - BodyBold：思源宋体 Bold（强调正文、统计数值、缺字安全回退）
/// </summary>
public enum UiFontRole
{
    Body = 0,
    BodyBold = 1,
    Calligraphy = 2,
    HeroTitle = 3
}

/// <summary>
/// 统一中文字体提供方（3 字体体系，全部 SIL OFL 1.1）：
/// - 志莽行书 ZhiMangXing（子集）
/// - 马善政楷书 MaShanZheng（子集）
/// - 思源宋体 SourceHanSerifCN Regular / Bold（子集 + 标点回退）
/// </summary>
public static class CombatUiFontProvider
{
    public const string RegularResourcePath = "Fonts/SourceHanSerif/SourceHanSerifCN-Regular";
    public const string BoldResourcePath = "Fonts/SourceHanSerif/SourceHanSerifCN-Bold";
    public const string CalligraphyResourcePath = "Fonts/Calligraphy/MaShanZheng-Regular";
    public const string HeroTitleResourcePath = "Fonts/Calligraphy/ZhiMangXing-Regular";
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
    private static bool _calligraphyAttempted;
    private static bool _heroTitleAttempted;
    private static Font _cachedRegular;
    private static Font _cachedBold;
    private static Font _cachedCalligraphy;
    private static Font _cachedHeroTitle;
    private static Font _cachedFallback;

    public static Font GetRegularFont() => GetFont(UiFontRole.Body);

    public static Font GetTitleFont() => GetFont(UiFontRole.BodyBold);

    public static Font GetCalligraphyFont() => GetFont(UiFontRole.Calligraphy);

    public static Font GetHeroTitleFont() => GetFont(UiFontRole.HeroTitle);

    public static Font GetFont(UiFontWeight weight = UiFontWeight.Regular)
    {
        return GetFont(weight == UiFontWeight.Bold ? UiFontRole.BodyBold : UiFontRole.Body);
    }

    public static Font GetFont(UiFontRole role)
    {
        if (role == UiFontRole.HeroTitle)
        {
            if (!_heroTitleAttempted || _cachedHeroTitle == null)
            {
                _heroTitleAttempted = true;
                _cachedHeroTitle = Resources.Load<Font>(HeroTitleResourcePath);
            }

            if (_cachedHeroTitle != null)
            {
                return _cachedHeroTitle;
            }

            role = UiFontRole.Calligraphy;
        }

        if (role == UiFontRole.Calligraphy)
        {
            if (!_calligraphyAttempted || _cachedCalligraphy == null)
            {
                _calligraphyAttempted = true;
                _cachedCalligraphy = Resources.Load<Font>(CalligraphyResourcePath);
            }

            if (_cachedCalligraphy != null)
            {
                return _cachedCalligraphy;
            }

            role = UiFontRole.BodyBold;
        }

        if (role == UiFontRole.BodyBold)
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
        return ResolveFont(
            weight == UiFontWeight.Bold ? UiFontRole.BodyBold : UiFontRole.Body,
            resourceLoader,
            builtinLoader);
    }

    /// <summary>
    /// 按 3 字体层级角色解析字体回退链（HeroTitle -> Calligraphy -> BodyBold -> Body -> LegacyRuntime）。
    /// </summary>
    public static Font ResolveFont(
        UiFontRole role,
        Func<string, Font> resourceLoader,
        Func<string, Font> builtinLoader)
    {
        if (resourceLoader != null)
        {
            if (role == UiFontRole.HeroTitle)
            {
                var hero = resourceLoader(HeroTitleResourcePath);
                if (hero != null)
                {
                    return hero;
                }
            }

            if (role == UiFontRole.HeroTitle || role == UiFontRole.Calligraphy)
            {
                var calligraphy = resourceLoader(CalligraphyResourcePath);
                if (calligraphy != null)
                {
                    return calligraphy;
                }
            }

            if (role != UiFontRole.Body)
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
    /// 检查给定字体是否完整覆盖目标文本中的所有非空白字符（用于书法字体的缺字标点回退保护）。
    /// </summary>
    public static bool HasAllCharacters(Font font, string content)
    {
        if (font == null)
        {
            return false;
        }

        if (string.IsNullOrEmpty(content))
        {
            return true;
        }

        for (int i = 0; i < content.Length; i++)
        {
            char ch = content[i];
            if (char.IsWhiteSpace(ch))
            {
                continue;
            }

            if (!font.HasCharacter(ch))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 判断字体名是否属于项目允许的 3 字体体系（志莽行书 / 马善政楷书 / 思源宋体 Regular &amp; Bold）。
    /// </summary>
    public static bool IsAllowedProjectFontName(string fontName)
    {
        return string.Equals(fontName, "SourceHanSerifCN-Regular", StringComparison.Ordinal)
            || string.Equals(fontName, "SourceHanSerifCN-Bold", StringComparison.Ordinal)
            || string.Equals(fontName, "MaShanZheng-Regular", StringComparison.Ordinal)
            || string.Equals(fontName, "ZhiMangXing-Regular", StringComparison.Ordinal);
    }

    /// <summary>
    /// 为 UGUI Text 应用统一字体（思源宋体 Regular/Bold）。
    /// </summary>
    public static Font Apply(
        Text text,
        UiFontWeight weight = UiFontWeight.Regular,
        FontStyle fallbackStyle = FontStyle.Normal)
    {
        return ApplyRole(
            text,
            weight == UiFontWeight.Bold ? UiFontRole.BodyBold : UiFontRole.Body,
            fallbackStyle);
    }

    /// <summary>
    /// 为 UGUI Text 应用指定角色字体；当书法字体缺少文本中的标点或符号（如“·”）时，自动回退至思源宋体避免出现“□”缺字方块。
    /// </summary>
    public static Font ApplyRole(
        Text text,
        UiFontRole role,
        FontStyle fallbackStyle = FontStyle.Normal)
    {
        var font = GetFont(role);
        if (text == null)
        {
            return font;
        }

        bool isCalligraphy = role == UiFontRole.HeroTitle || role == UiFontRole.Calligraphy;
        if (isCalligraphy && !string.IsNullOrEmpty(text.text) && !HasAllCharacters(font, text.text))
        {
            var fallbackFont = GetFont(UiFontRole.BodyBold);
            if (fallbackFont != null && HasAllCharacters(fallbackFont, text.text))
            {
                font = fallbackFont;
                role = UiFontRole.BodyBold;
            }
            else
            {
                var regularFont = GetFont(UiFontRole.Body);
                if (regularFont != null)
                {
                    font = regularFont;
                    role = UiFontRole.Body;
                }
            }
        }

        text.font = font;
        bool usingNonItalicCustom =
            (role == UiFontRole.BodyBold && _cachedBold != null && ReferenceEquals(font, _cachedBold)) ||
            (role == UiFontRole.Calligraphy && _cachedCalligraphy != null && ReferenceEquals(font, _cachedCalligraphy)) ||
            (role == UiFontRole.HeroTitle && _cachedHeroTitle != null && ReferenceEquals(font, _cachedHeroTitle));

        if (usingNonItalicCustom && fallbackStyle == FontStyle.Bold)
        {
            text.fontStyle = FontStyle.Normal;
        }
        else if (usingNonItalicCustom && fallbackStyle == FontStyle.BoldAndItalic)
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
    /// 创建带标点自动分段回退的书法单行标题（如“第一章 · 墨林”中汉字用马善政/志莽行书，“·”自动用思源宋体，零缺字方块）。
    /// </summary>
    public static RectTransform CreateSegmentedCalligraphyLine(
        Transform parent,
        string name,
        string content,
        UiFontRole primaryRole,
        int fontSize,
        Color color,
        float spacing = 2f)
    {
        var container = new GameObject(name);
        container.transform.SetParent(parent, false);
        var rt = container.AddComponent<RectTransform>();
        var layout = container.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        layout.spacing = spacing;

        var fitter = container.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        SetSegmentedCalligraphyContent(container.transform, content, primaryRole, fontSize, color);
        return rt;
    }

    /// <summary>
    /// 更新分段书法标题的文字内容（在切换章节标题等场景下复用）。
    /// </summary>
    public static void SetSegmentedCalligraphyContent(
        Transform container,
        string content,
        UiFontRole primaryRole,
        int fontSize,
        Color color)
    {
        if (container == null)
        {
            return;
        }

        for (int i = container.childCount - 1; i >= 0; i--)
        {
            var child = container.GetChild(i).gameObject;
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(child);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(child);
            }
        }

        var primaryFont = GetFont(primaryRole);
        var fallbackRole = primaryRole == UiFontRole.Body ? UiFontRole.Body : UiFontRole.BodyBold;
        int safeFontSize = Mathf.Max(MinReadableFontSize, fontSize);

        var runs = SplitIntoFontRuns(content ?? string.Empty, primaryFont);
        for (int i = 0; i < runs.Count; i++)
        {
            var run = runs[i];
            var segGo = new GameObject($"Seg_{i}");
            segGo.transform.SetParent(container, false);
            var text = segGo.AddComponent<Text>();
            text.text = run.Text;
            text.fontSize = safeFontSize;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            ApplyRole(text, run.UsePrimary ? primaryRole : fallbackRole);
        }
    }

    private struct FontRun
    {
        public string Text;
        public bool UsePrimary;
    }

    private static List<FontRun> SplitIntoFontRuns(string content, Font primaryFont)
    {
        var result = new List<FontRun>();
        if (string.IsNullOrEmpty(content))
        {
            return result;
        }

        var buffer = new StringBuilder();
        bool? currentUsePrimary = null;

        for (int i = 0; i < content.Length; i++)
        {
            char ch = content[i];
            bool supported = char.IsWhiteSpace(ch)
                ? (currentUsePrimary ?? true)
                : (primaryFont != null && primaryFont.HasCharacter(ch));

            if (currentUsePrimary.HasValue && currentUsePrimary.Value != supported)
            {
                result.Add(new FontRun { Text = buffer.ToString(), UsePrimary = currentUsePrimary.Value });
                buffer.Length = 0;
            }

            currentUsePrimary = supported;
            buffer.Append(ch);
        }

        if (buffer.Length > 0 && currentUsePrimary.HasValue)
        {
            result.Add(new FontRun { Text = buffer.ToString(), UsePrimary = currentUsePrimary.Value });
        }

        return result;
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
        _calligraphyAttempted = false;
        _heroTitleAttempted = false;
        _cachedRegular = null;
        _cachedBold = null;
        _cachedCalligraphy = null;
        _cachedHeroTitle = null;
        _cachedFallback = null;
    }
}
