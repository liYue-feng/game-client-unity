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
    /// 主按钮毛笔框纹理（不规则手绘墨框 + 旧纸微暖底，主操作醒目突出）。
    /// </summary>
    public static Texture2D CreatePrimaryInkButtonTexture(int width, int height)
    {
        return CreateAgedPaperPanelTexture(width, height, AgedPaper32, InkBlack32, borderThickness: 4.2f);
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

    /// <summary>
    /// 毛笔手绘双竖暂停图标（焦墨，有起落笔粗细变化，非扁平矢量条）。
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

    private static byte ClampByte(float value)
    {
        return (byte)Mathf.Clamp(Mathf.RoundToInt(value), 0, 255);
    }
}
