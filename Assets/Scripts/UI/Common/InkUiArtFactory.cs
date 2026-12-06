using UnityEngine;

/// <summary>
/// 统一的水墨 UI 程序化笔触工坊（严格遵守 docs/art-direction.md 固定色板与 Bilinear 导入规范）。
/// 产出真实毛笔提按、枯笔飞白、宣纸纤维、旧纸不规则墨边、笔刷进度条与篆刻方印纹理，
/// 彻底消除高斯模糊晕带与机器噪点矩形框的模板感。
/// </summary>
public static class InkUiArtFactory
{
    private static readonly Color32 RicePaper32 = new Color32(0xF2, 0xEC, 0xE0, 0xFF);
    private static readonly Color32 AgedPaper32 = new Color32(0xE6, 0xDD, 0xCB, 0xFF);
    private static readonly Color32 InkBlack32 = new Color32(0x1A, 0x19, 0x17, 0xFF);
    private static readonly Color32 InkDeep32 = new Color32(0x2E, 0x2B, 0x28, 0xFF);
    private static readonly Color32 InkMedium32 = new Color32(0x4A, 0x46, 0x42, 0xFF);
    private static readonly Color32 InkLight32 = new Color32(0x8A, 0x85, 0x7E, 0xFF);
    private static readonly Color32 InkPale32 = new Color32(0xC9, 0xC3, 0xB8, 0xFF);
    private static readonly Color32 Vermillion32 = new Color32(0xB8, 0x32, 0x2A, 0xFF);

    /// <summary>
    /// 宣纸主背景平铺纹理（清雅柔和、细腻纸纤维，避免满屏杂乱噪点）。
    /// </summary>
    public static Texture2D CreateRicePaperTexture(int width = 256, int height = 256)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                // 无缝平铺频率（使用周期三角映射避免接缝）
                float u = (float)x / width * Mathf.PI * 2f;
                float v = (float)y / height * Mathf.PI * 2f;
                float n1 = Mathf.PerlinNoise(Mathf.Cos(u) * 1.4f + 4.2f, Mathf.Sin(v) * 1.4f + 4.2f);
                float n2 = Mathf.PerlinNoise(Mathf.Sin(u) * 3.1f + 9.7f, Mathf.Cos(v) * 0.9f + 2.3f);
                float delta = (n1 - 0.5f) * 7f + (n2 - 0.5f) * 4f;

                pixels[y * width + x] = new Color32(
                    ClampByte(RicePaper32.r + delta),
                    ClampByte(RicePaper32.g + delta * 0.95f),
                    ClampByte(RicePaper32.b + delta * 0.85f),
                    255);
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return tex;
    }

    /// <summary>
    /// 旧纸面板 + 手工提按不规则墨边（四角自然顿笔、边线有提按粗细与飞白缺口，无机器内阴影）。
    /// </summary>
    public static Texture2D CreateAgedPaperPanelTexture(
        int width,
        int height,
        Color? fillOverride = null,
        Color? borderOverride = null,
        float borderThickness = 3.2f)
    {
        width = Mathf.Max(32, width);
        height = Mathf.Max(32, height);
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];
        Color fill = fillOverride ?? (Color)AgedPaper32;
        Color border = borderOverride ?? (Color)InkDeep32;

        float margin = 5f;
        for (int y = 0; y < height; y++)
        {
            float ny = (float)y / (height - 1);
            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);

                // 四边轻微手工抖动，模拟宣纸裁边与毛笔勾勒
                float jitterLeft = (Mathf.PerlinNoise(1.3f, ny * 5.5f) - 0.5f) * 3.2f;
                float jitterRight = (Mathf.PerlinNoise(7.1f, ny * 5.5f) - 0.5f) * 3.2f;
                float jitterBottom = (Mathf.PerlinNoise(nx * 6.0f, 2.7f) - 0.5f) * 3.2f;
                float jitterTop = (Mathf.PerlinNoise(nx * 6.0f, 8.9f) - 0.5f) * 3.2f;

                float dLeft = x - (margin + jitterLeft);
                float dRight = (width - 1 - margin + jitterRight) - x;
                float dBottom = y - (margin + jitterBottom);
                float dTop = (height - 1 - margin + jitterTop) - y;
                float minDist = Mathf.Min(Mathf.Min(dLeft, dRight), Mathf.Min(dBottom, dTop));

                if (minDist < -1.5f)
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                // 外边缘柔和过渡
                float outerAlpha = Mathf.Clamp01((minDist + 1.5f) / 2.0f);

                // 毛笔边线粗细随行笔变化，四角略顿按
                float cornerBoost = (Mathf.Min(nx, 1f - nx) < 0.08f && Mathf.Min(ny, 1f - ny) < 0.14f) ? 1.15f : 0f;
                float strokeMod = 0.72f + Mathf.PerlinNoise(nx * 9.5f + 3.1f, ny * 9.5f + 1.7f) * 0.75f;
                float localBorder = borderThickness * strokeMod + cornerBoost;

                // 枯笔飞白微缺口
                float dryBrush = Mathf.PerlinNoise(nx * 24f + 5.2f, ny * 24f + 4.6f);

                // 纸面温和质感
                float grain = (Mathf.PerlinNoise(nx * 8f, ny * 8f) - 0.5f) * 0.025f;
                Color baseCol = new Color(
                    Mathf.Clamp01(fill.r + grain),
                    Mathf.Clamp01(fill.g + grain * 0.9f),
                    Mathf.Clamp01(fill.b + grain * 0.8f),
                    fill.a);

                if (minDist >= 0f && minDist < localBorder)
                {
                    float edgeT = 1f - (minDist / localBorder);
                    float inkStrength = Mathf.Clamp01(edgeT * 1.15f);
                    if (dryBrush < 0.22f && cornerBoost <= 0f)
                    {
                        inkStrength *= 0.35f;
                    }

                    Color c = Color.Lerp(baseCol, border, inkStrength * 0.92f);
                    c.a = outerAlpha * baseCol.a;
                    pixels[y * width + x] = c;
                }
                else
                {
                    baseCol.a *= outerAlpha;
                    pixels[y * width + x] = baseCol;
                }
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return tex;
    }

    /// <summary>
    /// 主按钮浓墨笔刷底纹理（起笔顿按、中段饱满浓墨、边缘手工飞白毛糙，配宣纸字 #F2ECE0 极具辨识度）。
    /// </summary>
    public static Texture2D CreatePrimaryInkButtonTexture(int width, int height)
    {
        return CreatePrimaryBrushButtonTexture(width, height, InkDeep32);
    }

    /// <summary>
    /// 可自定义主色的浓墨毛笔笔刷底纹理（非呆板矩形框，适合主按钮与强调按钮）。
    /// </summary>
    public static Texture2D CreatePrimaryBrushButtonTexture(int width, int height, Color? baseColorOverride = null)
    {
        width = Mathf.Clamp(width, 64, 512);
        height = Mathf.Clamp(height, 28, 160);
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];
        Color coreColor = baseColorOverride ?? (Color)InkDeep32;
        Color deepEdge = Color.Lerp(coreColor, InkBlack32, 0.45f);

        for (int y = 0; y < height; y++)
        {
            float ny = (float)y / (height - 1);
            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);

                // 上下缘自然毛笔起伏与轻微收锋
                float topEdge = 0.89f - Mathf.Pow(Mathf.Max(0f, nx - 0.78f) / 0.22f, 1.8f) * 0.14f
                    + (Mathf.PerlinNoise(nx * 9.2f + 1.4f, 2.1f) - 0.5f) * 0.11f;
                float botEdge = 0.11f + Mathf.Pow(Mathf.Max(0f, 0.14f - nx) / 0.14f, 1.5f) * 0.08f
                    + Mathf.Pow(Mathf.Max(0f, nx - 0.84f) / 0.16f, 1.6f) * 0.12f
                    + (Mathf.PerlinNoise(nx * 8.6f + 6.3f, 7.7f) - 0.5f) * 0.11f;
                float leftEdge = 0.03f + (Mathf.PerlinNoise(1.7f, ny * 11f) - 0.5f) * 0.045f;
                float rightEdge = 0.96f + (Mathf.PerlinNoise(8.3f, ny * 13f) - 0.5f) * 0.055f;

                float dL = (nx - leftEdge) / 0.035f;
                float dR = (rightEdge - nx) / 0.055f;
                float dT = (topEdge - ny) / 0.09f;
                float dB = (ny - botEdge) / 0.09f;
                float dMin = Mathf.Min(Mathf.Min(dL, dR), Mathf.Min(dT, dB));

                if (dMin <= 0f)
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float shapeAlpha = Mathf.Clamp01(dMin);
                // 横向笔毫纤维与飞白：文字阅读核心区保持饱满浓墨，枯笔飞白集中在左右笔锋与笔缘
                float bristle = Mathf.PerlinNoise(nx * 7.5f + 2.1f, ny * 34f + 5.2f);
                bool inTextCore = nx > 0.16f && nx < 0.84f && ny > 0.24f && ny < 0.76f;
                float rightDry = nx > 0.80f ? Mathf.Lerp(0.14f, 0.56f, (nx - 0.80f) / 0.20f) : 0.04f;
                float leftDry = nx < 0.14f ? Mathf.Lerp(0.32f, 0.08f, nx / 0.14f) : 0.04f;
                float edgeDry = dMin < 1.15f ? 0.28f : Mathf.Max(rightDry, leftDry);
                float dryMask = inTextCore
                    ? 1f
                    : (bristle > edgeDry ? 1f : Mathf.Clamp01(bristle / Mathf.Max(0.01f, edgeDry) * 0.45f));

                // 墨色浓淡微层次（中部沉厚、边缘微见焦墨）
                float inkWash = Mathf.PerlinNoise(nx * 4.5f + 3.7f, ny * 5.5f + 1.2f);
                Color col = Color.Lerp(coreColor, deepEdge, (1f - inkWash) * 0.55f);
                col.a = Mathf.Clamp01(shapeAlpha * dryMask * 0.96f);
                pixels[y * width + x] = col;
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return tex;
    }

    /// <summary>
    /// 弹窗背后半透明淡墨暖宣遮罩（均匀淡墨 34%~46% 轻压，保留底层场景辨识度，绝不使用黑边聚光灯椭圆）。
    /// </summary>
    public static Texture2D CreateInkWashBackdropTexture(int width = 256, int height = 144)
    {
        width = Mathf.Max(64, width);
        height = Mathf.Max(36, height);
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];

        // 暖色淡墨底色（带轻微宣纸温润感 R > G > B，不闷灰、不发冷）
        Color warmInkWash = Color.Lerp(InkMedium32, AgedPaper32, 0.24f);
        Color edgeInkWash = Color.Lerp(InkDeep32, InkMedium32, 0.35f);

        for (int y = 0; y < height; y++)
        {
            float ny = (float)y / (height - 1);
            float cy = (ny - 0.5f) * 2f;
            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);
                float cx = (nx - 0.5f) * 2f;

                // 极柔和的宣纸云气与轻微边缘收拢（避免圆环暗角/聚光灯感）
                float radial = Mathf.Clamp01(Mathf.Sqrt(cx * cx + cy * cy) / 1.42f);
                float cloud = Mathf.PerlinNoise(nx * 3.2f + 1.7f, ny * 3.2f + 4.3f);
                float grain = Mathf.PerlinNoise(nx * 16f + 7.2f, ny * 16f + 2.9f);

                float edgeFactor = radial * radial * 0.45f;
                float alpha = Mathf.Lerp(0.35f, 0.46f, edgeFactor) + (cloud - 0.5f) * 0.04f + (grain - 0.5f) * 0.02f;
                alpha = Mathf.Clamp(alpha, 0.30f, 0.50f);

                Color inkTint = Color.Lerp(warmInkWash, edgeInkWash, edgeFactor);
                float paperShift = (grain - 0.5f) * 0.025f;
                pixels[y * width + x] = new Color(
                    Mathf.Clamp01(inkTint.r + paperShift),
                    Mathf.Clamp01(inkTint.g + paperShift * 0.94f),
                    Mathf.Clamp01(inkTint.b + paperShift * 0.86f),
                    alpha);
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return tex;
    }

    /// <summary>
    /// 一笔横扫墨迹分隔线纹理（用于成就录行分隔、排行榜分隔与卷轴内部分隔，取代方框边框）。
    /// </summary>
    public static Texture2D CreateInkDividerTexture(int width = 256, int height = 12, Color? colorOverride = null, float opacity = 0.72f)
    {
        width = Mathf.Max(32, width);
        height = Mathf.Max(6, height);
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];
        Color stroke = colorOverride ?? (Color)InkLight32;

        for (int y = 0; y < height; y++)
        {
            float ny = (float)y / (height - 1);
            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);
                float center = 0.5f + Mathf.Sin(nx * Mathf.PI * 1.2f) * 0.06f
                    + (Mathf.PerlinNoise(nx * 6.5f, 3.1f) - 0.5f) * 0.08f;

                float halfW;
                if (nx < 0.04f)
                    halfW = Mathf.Lerp(0.05f, 0.28f, nx / 0.04f);
                else if (nx < 0.78f)
                    halfW = Mathf.Lerp(0.28f, 0.16f, (nx - 0.04f) / 0.74f);
                else
                    halfW = Mathf.Lerp(0.16f, 0.02f, (nx - 0.78f) / 0.22f);

                float dist = Mathf.Abs(ny - center);
                float alpha = 0f;
                if (nx > 0.005f && nx < 0.995f && dist < halfW * 1.4f)
                {
                    float core = Mathf.Clamp01(1f - dist / Mathf.Max(0.02f, halfW));
                    float fiber = Mathf.PerlinNoise(nx * 10f + 1.2f, ny * 26f + 6.4f);
                    float dryThresh = Mathf.Lerp(0.15f, 0.58f, Mathf.Clamp01((nx - 0.65f) / 0.35f));
                    float dryMask = fiber > dryThresh ? 1f : 0.35f;
                    alpha = Mathf.Pow(core, 0.75f) * dryMask * opacity;
                }

                pixels[y * width + x] = new Color(stroke.r, stroke.g, stroke.b, Mathf.Clamp01(alpha));
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return tex;
    }

    /// <summary>
    /// 天赋树水墨圆章/墨圈精灵：
    /// - 已研习/满级：浓墨实心墨印；
    /// - 可研习：旧纸内底 + 浓墨手绘圈 + 朱砂提示点睛；
    /// - 未解锁：淡墨细圈；
    /// - 选中态：外侧加一圈朱砂毛笔选框环。
    /// </summary>
    public static Sprite CreateTalentNodeCircleSprite(
        int size,
        Color fillColor,
        Color ringColor,
        bool filled,
        bool vermillionCue,
        bool selectedRing,
        Color? accentColor = null)
    {
        size = Mathf.Max(48, size);
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        Color cueCol = accentColor ?? (Color)Vermillion32;

        for (int y = 0; y < size; y++)
        {
            float cy = ((float)y / (size - 1) - 0.5f) * 2f;
            for (int x = 0; x < size; x++)
            {
                float cx = ((float)x / (size - 1) - 0.5f) * 2f;
                float r = Mathf.Sqrt(cx * cx + cy * cy);
                float angle = Mathf.Atan2(cy, cx); // -PI..PI

                // 手绘毛笔圆弧的轻微粗细提按与有机抖动
                float wobble = (Mathf.PerlinNoise(Mathf.Cos(angle) * 2.1f + 3.4f, Mathf.Sin(angle) * 2.1f + 5.7f) - 0.5f) * 0.08f;
                float strokeVar = 0.075f + Mathf.PerlinNoise(Mathf.Cos(angle) * 3.5f + 1.1f, Mathf.Sin(angle) * 3.5f + 8.2f) * 0.055f;
                float mainRadius = 0.72f + wobble;

                Color outCol = new Color(0f, 0f, 0f, 0f);

                // 1. 内部底色（实心浓墨或淡宣纸底）
                if (r < mainRadius)
                {
                    float innerSoft = Mathf.Clamp01((mainRadius - r) / 0.06f);
                    float grain = (Mathf.PerlinNoise(cx * 5f + 4.1f, cy * 5f + 2.3f) - 0.5f) * 0.05f;
                    float fillAlpha = filled ? 0.95f : fillColor.a;
                    outCol = new Color(
                        Mathf.Clamp01(fillColor.r + grain),
                        Mathf.Clamp01(fillColor.g + grain * 0.9f),
                        Mathf.Clamp01(fillColor.b + grain * 0.85f),
                        fillAlpha * innerSoft);
                }

                // 2. 主毛笔圆环
                float ringDist = Mathf.Abs(r - mainRadius);
                if (ringDist < strokeVar)
                {
                    float ringCore = Mathf.Clamp01(1f - ringDist / strokeVar);
                    float dry = Mathf.PerlinNoise(Mathf.Cos(angle) * 6f + 2.2f, Mathf.Sin(angle) * 6f + 7.4f);
                    float dryMask = dry > 0.16f ? 1f : 0.48f;
                    float rA = Mathf.Pow(ringCore, 0.65f) * dryMask * ringColor.a;
                    outCol = AlphaBlend(outCol, new Color(ringColor.r, ringColor.g, ringColor.b, rA));
                }

                // 3. 可研习态的朱砂点睛（右上角一枚朱砂小墨点）
                if (vermillionCue)
                {
                    float dx = cx - 0.56f;
                    float dy = cy - 0.56f;
                    float dotR = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dotR < 0.18f)
                    {
                        float dotA = Mathf.Clamp01((0.18f - dotR) / 0.05f) * 0.96f;
                        outCol = AlphaBlend(outCol, new Color(cueCol.r, cueCol.g, cueCol.b, dotA));
                    }
                }

                // 4. 选中态外围朱砂毛笔选框环
                if (selectedRing)
                {
                    float selRadius = 0.90f + wobble * 0.6f;
                    float selDist = Mathf.Abs(r - selRadius);
                    if (selDist < 0.055f)
                    {
                        float selA = Mathf.Clamp01(1f - selDist / 0.055f) * 0.92f;
                        outCol = AlphaBlend(outCol, new Color(Vermillion32.r / 255f, Vermillion32.g / 255f, Vermillion32.b / 255f, selA));
                    }
                }

                pixels[y * size + x] = outCol;
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>
    /// 毛笔前置连线精灵（白色通道乘以 Image.color，两端略收锋、中段提按起伏）。
    /// </summary>
    public static Sprite CreateInkBrushLineSprite(int length = 128, int thickness = 14)
    {
        length = Mathf.Max(32, length);
        thickness = Mathf.Max(6, thickness);
        var tex = new Texture2D(length, thickness, TextureFormat.RGBA32, false);
        var pixels = new Color32[length * thickness];

        for (int y = 0; y < thickness; y++)
        {
            float ny = (float)y / (thickness - 1);
            for (int x = 0; x < length; x++)
            {
                float nx = (float)x / (length - 1);
                float center = 0.5f + (Mathf.PerlinNoise(nx * 5f + 1.3f, 2.7f) - 0.5f) * 0.14f;
                float halfW = 0.24f + Mathf.Sin(nx * Mathf.PI) * 0.14f
                    + (Mathf.PerlinNoise(nx * 9f + 4.1f, 6.2f) - 0.5f) * 0.08f;
                float dist = Mathf.Abs(ny - center);
                float alpha = 0f;
                if (dist < halfW)
                {
                    float core = Mathf.Clamp01(1f - dist / Mathf.Max(0.02f, halfW));
                    float fiber = Mathf.PerlinNoise(nx * 8f + 3.2f, ny * 22f + 1.9f);
                    alpha = Mathf.Pow(core, 0.65f) * (fiber > 0.18f ? 1f : 0.52f);
                }
                pixels[y * length + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, length, thickness), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>
    /// 旧纸卷轴上下轴杆精灵（焦墨木轴 + 两端微赭石轴头）。
    /// </summary>
    public static Sprite CreateScrollRodSprite(int width = 256, int height = 14)
    {
        width = Mathf.Max(48, width);
        height = Mathf.Max(8, height);
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];
        Color capColor = new Color32(0x9C, 0x6B, 0x3C, 0xFF); // 赭石轴头

        for (int y = 0; y < height; y++)
        {
            float ny = (float)y / (height - 1);
            float dy = Mathf.Abs(ny - 0.5f) * 2f;
            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);
                bool isCap = nx < 0.06f || nx > 0.94f;
                float maxHalf = isCap ? 0.92f : 0.68f;
                float wobble = (Mathf.PerlinNoise(nx * 14f, ny * 8f) - 0.5f) * 0.08f;
                if (dy > maxHalf + wobble)
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float soft = Mathf.Clamp01((maxHalf + wobble - dy) / 0.18f);
                Color baseCol = isCap ? capColor : (Color)InkDeep32;
                float shade = 0.85f + (1f - dy) * 0.15f;
                pixels[y * width + x] = new Color(
                    Mathf.Clamp01(baseCol.r * shade),
                    Mathf.Clamp01(baseCol.g * shade),
                    Mathf.Clamp01(baseCol.b * shade),
                    soft * 0.96f);
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Color AlphaBlend(Color dst, Color src)
    {
        float outA = src.a + dst.a * (1f - src.a);
        if (outA <= 0.0001f)
        {
            return new Color(0f, 0f, 0f, 0f);
        }

        return new Color(
            (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA,
            (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA,
            (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA,
            outA);
    }

    /// <summary>
    /// 墨字下方一笔横扫笔触纹理（透明底 + 底部有起笔顿挫、中段行笔微弧、右侧飞白收锋的一笔墨迹）。
    /// </summary>
    public static Texture2D CreateBrushUnderlineTexture(
        int width,
        int height,
        Color strokeColor,
        float baseOpacity = 0.78f,
        bool subtlePaperTint = false)
    {
        width = Mathf.Max(32, width);
        height = Mathf.Max(24, height);
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            float ny = (float)y / (height - 1);
            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);

                // 可选极淡旧纸晕底（用于二级成长入口，与三级纯下划线拉开层次）
                Color col = new Color(0f, 0f, 0f, 0f);
                if (subtlePaperTint && nx > 0.03f && nx < 0.97f && ny > 0.14f && ny < 0.92f)
                {
                    float edgeX = Mathf.Clamp01(Mathf.Min(nx - 0.03f, 0.97f - nx) / 0.08f);
                    float edgeY = Mathf.Clamp01(Mathf.Min(ny - 0.14f, 0.92f - ny) / 0.14f);
                    float wash = Mathf.PerlinNoise(nx * 6f + 1.2f, ny * 5f + 2.4f);
                    col = new Color(
                        AgedPaper32.r / 255f,
                        AgedPaper32.g / 255f,
                        AgedPaper32.b / 255f,
                        edgeX * edgeY * (0.48f + wash * 0.24f));
                }

                // 底部横扫毛笔中心线（略带提按自然微弧）
                float centerY = 0.17f + Mathf.Sin(nx * Mathf.PI * 1.15f) * 0.025f
                    + (Mathf.PerlinNoise(nx * 5f, 3.3f) - 0.5f) * 0.02f;

                // 起笔较粗顿按，中段稳健，收笔渐细出锋
                float halfWidth;
                if (nx < 0.06f)
                {
                    halfWidth = Mathf.Lerp(0.01f, 0.085f, nx / 0.06f);
                }
                else if (nx < 0.72f)
                {
                    halfWidth = Mathf.Lerp(0.085f, 0.055f, (nx - 0.06f) / 0.66f);
                }
                else
                {
                    halfWidth = Mathf.Lerp(0.055f, 0.008f, (nx - 0.72f) / 0.28f);
                }

                float dist = Mathf.Abs(ny - centerY);
                if (nx >= 0.02f && nx <= 0.98f && dist < halfWidth * 1.45f)
                {
                    float core = Mathf.Clamp01(1f - dist / Mathf.Max(0.004f, halfWidth));
                    // 笔毫丝与右侧飞白
                    float bristle = Mathf.PerlinNoise(nx * 9f + 2.1f, ny * 46f + 7.4f);
                    float dryThreshold = Mathf.Lerp(0.18f, 0.56f, Mathf.Clamp01((nx - 0.58f) / 0.40f));
                    float dryMask = bristle > dryThreshold ? 1f : Mathf.Clamp01((bristle / Mathf.Max(0.01f, dryThreshold)) * 0.35f);
                    float strokeAlpha = Mathf.Pow(core, 0.7f) * dryMask * baseOpacity;

                    // Alpha 叠加在背景之上
                    float outA = strokeAlpha + col.a * (1f - strokeAlpha);
                    if (outA > 0.001f)
                    {
                        col = new Color(
                            (strokeColor.r * strokeAlpha + col.r * col.a * (1f - strokeAlpha)) / outA,
                            (strokeColor.g * strokeAlpha + col.g * col.a * (1f - strokeAlpha)) / outA,
                            (strokeColor.b * strokeAlpha + col.b * col.a * (1f - strokeAlpha)) / outA,
                            outA);
                    }
                }

                pixels[y * width + x] = col;
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return tex;
    }

    /// <summary>
    /// 真实一笔浓淡飞白墨迹（用于主菜单题字旁装饰，有起笔、行笔、收笔、飞白，绝非高斯模糊横带）。
    /// </summary>
    public static Texture2D CreateCalligraphyAccentStroke(int width, int height, bool vertical, Color inkColor, float maxAlpha = 0.32f)
    {
        width = Mathf.Max(24, width);
        height = Mathf.Max(24, height);
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            float ny = (float)y / (height - 1);
            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);
                // 沿笔触方向 t (0=起笔, 1=收笔)，垂直笔触方向 s (-1..1)
                float t = vertical ? (1f - ny) : nx;
                float sCoord = vertical ? nx : ny;

                // 笔触中心线自然弯折
                float center = 0.5f + Mathf.Sin(t * Mathf.PI * 1.4f) * 0.07f
                    + (Mathf.PerlinNoise(t * 4.2f + 1.5f, 2.8f) - 0.5f) * 0.08f;

                // 起笔重顿、行笔遒劲、收笔拉出枯笔飞白
                float halfW;
                if (t < 0.08f)
                {
                    halfW = Mathf.Lerp(0.05f, 0.34f, t / 0.08f);
                }
                else if (t < 0.65f)
                {
                    halfW = Mathf.Lerp(0.34f, 0.21f, (t - 0.08f) / 0.57f);
                }
                else
                {
                    halfW = Mathf.Lerp(0.21f, 0.03f, (t - 0.65f) / 0.35f);
                }

                float edgeNoise = (Mathf.PerlinNoise(t * 14f, sCoord * 12f) - 0.5f) * 0.08f;
                float dist = Mathf.Abs(sCoord - center);
                float alpha = 0f;

                if (t > 0.01f && t < 0.99f && dist < halfW + edgeNoise)
                {
                    float core = Mathf.Clamp01(1f - dist / Mathf.Max(0.02f, halfW + edgeNoise));
                    // 沿行笔方向的毛笔纤维纹（飞白）
                    float fiber = Mathf.PerlinNoise(t * 6.5f + 4.1f, sCoord * 38f + 9.2f);
                    float dryLimit = Mathf.Lerp(0.22f, 0.64f, Mathf.Clamp01((t - 0.45f) / 0.52f));
                    float bristleMask = fiber > dryLimit ? 1f : Mathf.Pow(fiber / Mathf.Max(0.01f, dryLimit), 2.2f);
                    // 浓淡层次变化
                    float washTone = 0.72f + Mathf.PerlinNoise(t * 3.5f, sCoord * 5f) * 0.28f;
                    alpha = Mathf.Pow(core, 0.65f) * bristleMask * washTone * maxAlpha;
                }

                pixels[y * width + x] = new Color(inkColor.r, inkColor.g, inkColor.b, Mathf.Clamp01(alpha));
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return tex;
    }

    /// <summary>
    /// 朱砂方印底纹（真实篆刻刀味斑驳边缘 + 细白内框，配合清晰可读思源宋体文字）。
    /// </summary>
    public static Sprite CreateSealSprite(int size = 96, Color? sealColorOverride = null)
    {
        size = Mathf.Max(32, size);
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        Color sealColor = sealColorOverride ?? (Color)Vermillion32;

        float margin = 3f;
        for (int y = 0; y < size; y++)
        {
            float ny = (float)y / (size - 1);
            for (int x = 0; x < size; x++)
            {
                float nx = (float)x / (size - 1);

                float edgeJitter = (Mathf.PerlinNoise(nx * 14f + 2.3f, ny * 14f + 5.7f) - 0.5f) * 2.4f;
                float dEdge = Mathf.Min(
                    Mathf.Min(x - margin, size - 1 - margin - x),
                    Mathf.Min(y - margin, size - 1 - margin - y)) + edgeJitter;

                if (dEdge < 0f)
                {
                    pixels[y * size + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                // 轻微印泥纹理（模拟石章盖在宣纸上的微渗与细小斑驳）
                float grain = Mathf.PerlinNoise(nx * 20f + 1.1f, ny * 20f + 7.9f);
                float alpha = Mathf.Clamp01(dEdge / 1.5f) * (grain < 0.14f ? 0.55f : 0.96f);

                // 内嵌细宣纸白线框（距边 5..7 像素）增强真实印章感
                bool isInnerGroove = dEdge >= 5f && dEdge <= 6.8f && grain > 0.25f;
                if (isInnerGroove)
                {
                    pixels[y * size + x] = new Color(
                        RicePaper32.r / 255f,
                        RicePaper32.g / 255f,
                        RicePaper32.b / 255f,
                        alpha * 0.82f);
                }
                else
                {
                    pixels[y * size + x] = new Color(sealColor.r, sealColor.g, sealColor.b, alpha);
                }
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>
    /// 战斗条槽底纹（浅清墨底衬 + 细淡墨手绘边，干净利落不糊黑）。
    /// </summary>
    public static Sprite CreateInkBarTrackSprite(int width, int height)
    {
        width = Mathf.Max(32, width);
        height = Mathf.Max(12, height);
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];
        Color trackFill = new Color(InkPale32.r / 255f, InkPale32.g / 255f, InkPale32.b / 255f, 0.72f);
        Color trackBorder = new Color(InkMedium32.r / 255f, InkMedium32.g / 255f, InkMedium32.b / 255f, 0.88f);

        for (int y = 0; y < height; y++)
        {
            float ny = (float)y / (height - 1);
            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);
                float wobble = (Mathf.PerlinNoise(nx * 10f, ny * 6f) - 0.5f) * 1.4f;
                float dEdge = Mathf.Min(Mathf.Min(x, width - 1 - x), Mathf.Min(y, height - 1 - y)) + wobble;
                if (dEdge < 0f)
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                }
                else if (dEdge < 2.1f)
                {
                    pixels[y * width + x] = trackBorder;
                }
                else
                {
                    float paperVar = (Mathf.PerlinNoise(nx * 12f, ny * 12f) - 0.5f) * 0.04f;
                    pixels[y * width + x] = new Color(
                        Mathf.Clamp01(trackFill.r + paperVar),
                        Mathf.Clamp01(trackFill.g + paperVar),
                        Mathf.Clamp01(trackFill.b + paperVar),
                        trackFill.a);
                }
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>墨边随纸笔刷的提按变化，笔腹保留连续纸色，隔绝不同章节的底图亮度。</summary>
    public static Sprite CreateHudPaperBrushSprite()
    {
        const int width = 384;
        const int height = 48;
        var pixels = new Color32[width * height];
        for (int x = 0; x < width; x++)
        {
            float u = (x + 0.5f) / width;
            float sweep = (Mathf.PerlinNoise(u * 7f, 4.8f) - 0.5f) * 0.12f;
            float tip = Mathf.Min(Mathf.SmoothStep(0f, 1f, u / 0.027f),
                Mathf.SmoothStep(0f, 1f, (1f - u) / 0.052f));
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                float fiber = Mathf.PerlinNoise(u * 24f + 3f, v * 21f);
                float rim = 0.96f * tip - Mathf.Abs((v - 0.5f) * 2f - sweep)
                    + (fiber - 0.5f) * 0.12f;
                float stroke = (1f - Mathf.SmoothStep(0f, 1f, rim / 0.135f)) * (0.50f + 0.30f * fiber);
                Color paper = Color.Lerp(RicePaper32, AgedPaper32, fiber * 0.26f);
                var pixel = Color.Lerp(paper, InkLight32, stroke);
                pixel.a = Mathf.SmoothStep(0f, 1f, rim / 0.064f);
                pixels[y * width + x] = pixel;
            }
        }
        return CreateHudSprite(width, height, pixels);
    }

    /// <summary>
    /// 战斗血条/气条/经验条的毛笔笔刷填充精灵（白色通道乘以 Image.color，自带起笔顿挫、笔毫纹理与右端飞白收锋）。
    /// </summary>
    public static Sprite CreateInkBrushBarFillSprite(int width, int height)
    {
        width = Mathf.Max(32, width);
        height = Mathf.Max(10, height);
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            float ny = (float)y / (height - 1);
            float distFromMid = Mathf.Abs(ny - 0.5f) * 2f; // 0 中轴, 1 边缘

            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);

                // 起笔微圆润，收笔略收窄出锋
                float widthProfile = 1f;
                if (nx < 0.035f)
                {
                    widthProfile = Mathf.Lerp(0.55f, 1f, nx / 0.035f);
                }
                else if (nx > 0.88f)
                {
                    widthProfile = Mathf.Lerp(1f, 0.45f, (nx - 0.88f) / 0.12f);
                }

                // 笔边缘轻微毛躁起伏
                float edgeRough = (Mathf.PerlinNoise(nx * 16f + 1.7f, ny * 6f + 3.1f) - 0.5f) * 0.22f;
                float effectiveHalf = Mathf.Clamp01(widthProfile * 0.88f + edgeRough);

                float alpha = 0f;
                if (distFromMid < effectiveHalf)
                {
                    float softEdge = Mathf.Clamp01((effectiveHalf - distFromMid) / 0.18f);
                    // 横向笔毫丝纹
                    float bristle = Mathf.PerlinNoise(nx * 5.5f + 0.8f, ny * 26f + 4.3f);
                    // 右端轻微枯笔飞白
                    float rightDry = nx > 0.82f ? Mathf.Lerp(0.18f, 0.52f, (nx - 0.82f) / 0.18f) : 0.14f;
                    float dryFactor = bristle > rightDry ? 1f : 0.48f;
                    // 墨色浓淡微起伏（中段略厚、边沿微透）
                    float tone = 0.84f + bristle * 0.16f;
                    alpha = softEdge * dryFactor;
                    pixels[y * width + x] = new Color(tone, tone, tone, Mathf.Clamp01(alpha));
                }
                else
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                }
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>宣纸晕染、干墨圈和墨头皆使用同一组水墨轮廓；运行时纹理由调用方负责释放。</summary>
    public static Sprite CreateControlInkSprite(int size, bool paper, bool knob = false)
    {
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            var u = (x + 0.5f) * 2f / size - 1f;
            var v = (y + 0.5f) * 2f / size - 1f;
            float angle = Mathf.Atan2(v, u);
            float grain = Mathf.PerlinNoise(u * 8f + 3.2f, v * 7f + 4.6f);
            float radius = Mathf.Sqrt(u * u + v * v);
            float edge = 0.86f + 0.036f * Mathf.Sin(angle * 3f + 0.7f)
                + 0.022f * Mathf.Sin(angle * 7f) + (grain - 0.5f) * 0.09f;
            Color color;
            if (paper)
            {
                color = Color.Lerp(RicePaper32, AgedPaper32, grain * 0.45f);
                color.a = Mathf.SmoothStep(0f, 1f, (edge + 0.075f - radius) / 0.23f);
            }
            else
            {
                float inner = edge - 0.13f - 0.036f * Mathf.Sin(angle * 2f - 0.4f);
                float opacity = Mathf.SmoothStep(0f, 1f, (edge - radius) / 0.075f);
                if (!knob) opacity *= Mathf.SmoothStep(0f, 1f, (radius - inner) / 0.048f);
                color = Color.Lerp(InkBlack32, InkDeep32, grain);
                // 上缘一小撮飞白，而不是镜面闪光；保留墨头笔腹为浓墨。
                if (knob && u < 0.07f && v > 0.20f)
                {
                    float dry = Mathf.Clamp01(1f - Mathf.Abs(radius - inner + 0.02f) * 15f);
                    color = Color.Lerp(color, InkPale32, dry * 0.56f * grain);
                }
                color.a = opacity;
            }
            pixels[y * size + x] = color;
        }
        return CreateHudSprite(size, size, pixels);
    }

    private static Sprite CreateHudSprite(int width, int height, Color32[] pixels)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect);
    }

    /// <summary>
    /// 水墨手绘双竖暂停图标（焦墨，有起落笔粗细变化，非扁平矢量条）。
    /// </summary>
    public static Sprite CreateInkPauseIconSprite(int size = 64)
    {
        size = Mathf.Max(24, size);
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            float ny = (float)y / (size - 1);
            for (int x = 0; x < size; x++)
            {
                float nx = (float)x / (size - 1);
                float alpha = 0f;

                if (ny >= 0.18f && ny <= 0.82f)
                {
                    float strokeT = (0.82f - ny) / 0.64f; // 0 顶部起笔 -> 1 底部收笔
                    float widthMod = strokeT < 0.15f
                        ? Mathf.Lerp(0.055f, 0.08f, strokeT / 0.15f)
                        : Mathf.Lerp(0.08f, 0.055f, (strokeT - 0.15f) / 0.85f);

                    float wobbleL = (Mathf.PerlinNoise(1.4f, strokeT * 5f) - 0.5f) * 0.02f;
                    float wobbleR = (Mathf.PerlinNoise(5.9f, strokeT * 5f) - 0.5f) * 0.02f;

                    float distLeft = Mathf.Abs(nx - (0.35f + wobbleL));
                    float distRight = Mathf.Abs(nx - (0.65f + wobbleR));
                    float minDist = Mathf.Min(distLeft, distRight);

                    if (minDist < widthMod)
                    {
                        float core = Mathf.Clamp01((widthMod - minDist) / 0.025f);
                        float bristle = Mathf.PerlinNoise(nx * 28f, ny * 10f);
                        alpha = core * (0.82f + bristle * 0.18f);
                    }
                }

                pixels[y * size + x] = new Color(
                    InkBlack32.r / 255f,
                    InkBlack32.g / 255f,
                    InkBlack32.b / 255f,
                    Mathf.Clamp01(alpha));
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>
    /// 淡朱砂水墨旭日精灵（主菜单远山天际点睛，柔和水墨晕染边缘，严格使用朱砂色板）。
    /// </summary>
    public static Sprite CreateInkSunSprite(int size = 128)
    {
        size = Mathf.Max(48, size);
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            float cy = ((float)y / (size - 1) - 0.5f) * 2f;
            for (int x = 0; x < size; x++)
            {
                float cx = ((float)x / (size - 1) - 0.5f) * 2f;
                float r = Mathf.Sqrt(cx * cx + cy * cy);
                float angle = Mathf.Atan2(cy, cx);
                float wobble = (Mathf.PerlinNoise(Mathf.Cos(angle) * 2.5f + 1.9f, Mathf.Sin(angle) * 2.5f + 4.3f) - 0.5f) * 0.06f;
                float radius = 0.78f + wobble;
                float grain = Mathf.PerlinNoise(cx * 5f + 3.1f, cy * 5f + 6.7f);

                float alpha = 0f;
                if (r < radius + 0.14f)
                {
                    float core = Mathf.Clamp01((radius + 0.10f - r) / 0.16f);
                    alpha = Mathf.Pow(core, 1.35f) * (0.72f + grain * 0.22f);
                }

                pixels[y * size + x] = new Color(
                    Vermillion32.r / 255f,
                    Vermillion32.g / 255f,
                    Vermillion32.b / 255f,
                    Mathf.Clamp01(alpha));
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>
    /// 竖向篆刻双线朱砂印框精灵（宣纸白底 + 刀味朱砂外框 + 细内框，1:1 还原概念稿主菜单右上竖印）。
    /// </summary>
    public static Sprite CreateVerticalSealFrameSprite(int width = 56, int height = 128, Color? sealColorOverride = null)
    {
        width = Mathf.Max(28, width);
        height = Mathf.Max(48, height);
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];
        Color sealColor = sealColorOverride ?? (Color)Vermillion32;
        Color paper = new Color(RicePaper32.r / 255f, RicePaper32.g / 255f, RicePaper32.b / 255f, 0.92f);

        float margin = 2.5f;
        for (int y = 0; y < height; y++)
        {
            float ny = (float)y / (height - 1);
            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);
                float jitter = (Mathf.PerlinNoise(nx * 12f + 1.7f, ny * 18f + 4.2f) - 0.5f) * 1.6f;
                float dEdge = Mathf.Min(
                    Mathf.Min(x - margin, width - 1 - margin - x),
                    Mathf.Min(y - margin, height - 1 - margin - y)) + jitter;

                if (dEdge < 0f)
                {
                    pixels[y * width + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                float grain = Mathf.PerlinNoise(nx * 18f + 3.3f, ny * 24f + 7.1f);
                float outerAlpha = Mathf.Clamp01(dEdge / 1.2f);
                bool isOuterStroke = dEdge <= 3.6f;
                bool isInnerStroke = dEdge >= 6.0f && dEdge <= 7.8f;

                if ((isOuterStroke || isInnerStroke) && grain > 0.12f)
                {
                    float a = outerAlpha * (grain < 0.22f ? 0.65f : 0.96f);
                    pixels[y * width + x] = new Color(sealColor.r, sealColor.g, sealColor.b, a);
                }
                else
                {
                    pixels[y * width + x] = new Color(paper.r, paper.g, paper.b, paper.a * outerAlpha);
                }
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>
    /// 竖向一笔墨线分隔纹理（用于胜利/落败结算中统计与奖励之间的分隔竖线）。
    /// </summary>
    public static Texture2D CreateVerticalInkDividerTexture(int width = 12, int height = 256, Color? colorOverride = null, float opacity = 0.85f)
    {
        width = Mathf.Max(6, width);
        height = Mathf.Max(32, height);
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];
        Color stroke = colorOverride ?? (Color)InkDeep32;

        for (int y = 0; y < height; y++)
        {
            float ny = (float)y / (height - 1);
            float t = 1f - ny;
            float center = 0.5f + Mathf.Sin(t * Mathf.PI * 1.1f) * 0.05f
                + (Mathf.PerlinNoise(2.4f, t * 6.5f) - 0.5f) * 0.07f;
            float halfW = t < 0.05f
                ? Mathf.Lerp(0.06f, 0.24f, t / 0.05f)
                : t < 0.85f
                    ? Mathf.Lerp(0.24f, 0.16f, (t - 0.05f) / 0.80f)
                    : Mathf.Lerp(0.16f, 0.03f, (t - 0.85f) / 0.15f);

            for (int x = 0; x < width; x++)
            {
                float nx = (float)x / (width - 1);
                float dist = Mathf.Abs(nx - center);
                float alpha = 0f;
                if (t > 0.005f && t < 0.995f && dist < halfW * 1.35f)
                {
                    float core = Mathf.Clamp01(1f - dist / Mathf.Max(0.02f, halfW));
                    float fiber = Mathf.PerlinNoise(nx * 24f + 1.9f, ny * 10f + 5.1f);
                    alpha = Mathf.Pow(core, 0.72f) * (fiber > 0.18f ? 1f : 0.45f) * opacity;
                }
                pixels[y * width + x] = new Color(stroke.r, stroke.g, stroke.b, Mathf.Clamp01(alpha));
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return tex;
    }

    /// <summary>
    /// 中国风水墨结算奖励小图（0=古铜钱，1=丹药壶，2=武学卷轴，3=玄墨晶石，严格使用固定色板）。
    /// </summary>
    public static Sprite CreateResultRewardIconSprite(int kind, int size = 72)
    {
        size = Mathf.Max(48, size);
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        Color ochre = new Color32(0x9C, 0x6B, 0x3C, 0xFF);
        Color ochreLight = Color.Lerp(ochre, AgedPaper32, 0.42f);
        Color ink = InkBlack32;
        Color inkMid = InkMedium32;
        Color inkPale = InkPale32;
        Color verm = Vermillion32;

        for (int y = 0; y < size; y++)
        {
            float cy = ((float)y / (size - 1) - 0.5f) * 2f;
            for (int x = 0; x < size; x++)
            {
                float cx = ((float)x / (size - 1) - 0.5f) * 2f;
                float r = Mathf.Sqrt(cx * cx + cy * cy);
                float grain = (Mathf.PerlinNoise(cx * 5f + 4.1f, cy * 5f + 2.7f) - 0.5f) * 0.08f;
                Color col = new Color(0f, 0f, 0f, 0f);

                if (kind == 0)
                {
                    // 古铜钱（方孔圆钱）
                    bool inHole = Mathf.Abs(cx) < 0.20f && Mathf.Abs(cy) < 0.20f;
                    bool onHoleEdge = Mathf.Abs(cx) < 0.27f && Mathf.Abs(cy) < 0.27f && !inHole;
                    if (r < 0.78f && !inHole)
                    {
                        if (r > 0.67f || onHoleEdge)
                        {
                            col = ink;
                        }
                        else if (r > 0.58f)
                        {
                            col = Color.Lerp(ochre, ink, 0.32f);
                        }
                        else
                        {
                            col = new Color(
                                Mathf.Clamp01(ochreLight.r + grain),
                                Mathf.Clamp01(ochreLight.g + grain * 0.9f),
                                Mathf.Clamp01(ochreLight.b + grain * 0.8f),
                                0.96f);
                        }
                    }
                }
                else if (kind == 1)
                {
                    // 丹药陶壶 + 朱砂红绳
                    float bodyR = Mathf.Sqrt((cx * cx) / (0.58f * 0.58f) + ((cy + 0.16f) * (cy + 0.16f)) / (0.52f * 0.52f));
                    bool inNeck = Mathf.Abs(cx) < 0.22f && cy >= 0.24f && cy <= 0.62f;
                    bool inRim = Mathf.Abs(cx) < 0.30f && cy >= 0.56f && cy <= 0.72f;
                    bool inCord = Mathf.Abs(cx) < 0.28f && cy >= 0.24f && cy <= 0.36f;
                    if (inCord)
                    {
                        col = verm;
                    }
                    else if (bodyR < 1f || inNeck || inRim)
                    {
                        bool edge = (bodyR > 0.86f && !inNeck) || (inRim && (Mathf.Abs(cx) > 0.22f || cy > 0.65f));
                        if (edge)
                        {
                            col = ink;
                        }
                        else
                        {
                            float shade = Mathf.Clamp01(0.55f - cx * 0.25f + grain);
                            col = Color.Lerp(inkMid, ochreLight, shade);
                            col.a = 0.96f;
                        }
                    }
                }
                else if (kind == 2)
                {
                    // 斜置武学卷轴 + 朱砂束带
                    float rx = cx * 0.78f + cy * 0.62f;
                    float ry = -cx * 0.62f + cy * 0.78f;
                    bool inBody = Mathf.Abs(rx) < 0.74f && Mathf.Abs(ry) < 0.28f;
                    bool inRibbon = Mathf.Abs(rx) < 0.11f && Mathf.Abs(ry) < 0.31f;
                    if (inRibbon)
                    {
                        col = verm;
                    }
                    else if (inBody)
                    {
                        bool border = Mathf.Abs(rx) > 0.64f || Mathf.Abs(ry) > 0.21f;
                        col = border ? ink : Color.Lerp(AgedPaper32, ochreLight, Mathf.Clamp01(0.35f + grain));
                        col.a = 0.96f;
                    }
                }
                else
                {
                    // 玄墨晶石（棱面墨石）
                    float d = Mathf.Abs(cx) * 1.15f + Mathf.Abs(cy) * 0.85f;
                    if (d < 0.76f)
                    {
                        if (d > 0.66f)
                        {
                            col = ink;
                        }
                        else
                        {
                            Color facet = cx < 0f
                                ? (cy > 0f ? inkPale : inkMid)
                                : (cy > 0f ? inkMid : InkDeep32);
                            col = new Color(
                                Mathf.Clamp01(facet.r + grain),
                                Mathf.Clamp01(facet.g + grain),
                                Mathf.Clamp01(facet.b + grain),
                                0.96f);
                        }
                    }
                }

                pixels[y * size + x] = col;
            }
        }

        tex.SetPixels32(pixels);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static byte ClampByte(float value)
    {
        return (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);
    }
}
