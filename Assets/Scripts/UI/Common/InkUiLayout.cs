using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 水墨 UI 统一分辨率与响应式布局辅助（参考分辨率 960x540，兼容微信横屏与竖屏比例）。
/// - 横屏 960x540 下缩放因子为 1.0，逻辑画布 960x540；
/// - 竖屏 540x960 下（matchWidthOrHeight = 0.5）缩放因子同为 1.0，逻辑画布 540x960；
/// 保证在常见横竖屏下所有文字均保持 >= 16 物理参考像素且绝不被强行缩字。
/// </summary>
public static class InkUiLayout
{
    public const float ReferenceWidth = 960f;
    public const float ReferenceHeight = 540f;
    public const float DefaultMatchWidthOrHeight = 0.5f;

    /// <summary>
    /// 统一配置 CanvasScaler 为 960x540 参考分辨率与双向均衡缩放模式。
    /// </summary>
    public static CanvasScaler ConfigureCanvasScaler(CanvasScaler scaler)
    {
        if (scaler == null)
        {
            return null;
        }

        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = DefaultMatchWidthOrHeight;
        return scaler;
    }

    /// <summary>
    /// 确保目标物体挂载并配置统一规范的 CanvasScaler。
    /// </summary>
    public static CanvasScaler EnsureCanvasScaler(GameObject canvasObject)
    {
        if (canvasObject == null)
        {
            return null;
        }

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        if (scaler == null)
        {
            scaler = canvasObject.AddComponent<CanvasScaler>();
        }

        return ConfigureCanvasScaler(scaler);
    }

    /// <summary>
    /// 判断指定画布当前是否为竖屏布局（高度大于宽度）。
    /// </summary>
    public static bool IsPortrait(RectTransform canvasRect)
    {
        if (canvasRect == null)
        {
            return Screen.height > Screen.width;
        }

        var rect = canvasRect.rect;
        if (rect.width > 1f && rect.height > 1f)
        {
            return rect.height > rect.width;
        }

        return Screen.height > Screen.width;
    }

    /// <summary>
    /// 获取按当前画布宽度安全钳制后的面板宽度（按 8px 网格对齐）。
    /// </summary>
    public static int ClampPanelWidth(int desiredWidth, RectTransform canvasRect, float horizontalMargin = 24f)
    {
        float available = canvasRect != null && canvasRect.rect.width > 1f
            ? canvasRect.rect.width - horizontalMargin * 2f
            : ReferenceWidth - horizontalMargin * 2f;
        int clamped = Mathf.Clamp(desiredWidth, 240, Mathf.Max(240, Mathf.FloorToInt(available)));
        return (clamped / 8) * 8;
    }

    /// <summary>
    /// 获取按当前画布高度安全钳制后的面板高度（按 8px 网格对齐）。
    /// </summary>
    public static int ClampPanelHeight(int desiredHeight, RectTransform canvasRect, float verticalMargin = 24f)
    {
        float available = canvasRect != null && canvasRect.rect.height > 1f
            ? canvasRect.rect.height - verticalMargin * 2f
            : ReferenceHeight - verticalMargin * 2f;
        int clamped = Mathf.Clamp(desiredHeight, 200, Mathf.Max(200, Mathf.FloorToInt(available)));
        return (clamped / 8) * 8;
    }
}
