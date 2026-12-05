using UnityEngine;

/// <summary>
/// 战斗角色贴图的像素和 PPU。普通帧 64、精英和 Boss 帧 96 各乘 4，
/// PPU 同样乘 4 到 256，世界尺寸保持 1 和 1.5。
/// 过滤固定为 Bilinear。物品和地块若仍是旧像素，按实际边长换算 PPU，避免被缩小。
/// 同值在 tools/art/combat_art_metrics.py，两边要一起改。
/// </summary>
public static class CombatArtMetrics
{
    public const int Scale = 4;
    public const int LegacyNormalCell = 64;
    public const int LegacyLargeCell = 96;
    public const int NormalCell = LegacyNormalCell * Scale;
    public const int LargeCell = LegacyLargeCell * Scale;
    public const float PixelsPerUnit = LegacyNormalCell * Scale;
    public const FilterMode SpriteFilter = FilterMode.Bilinear;

    /// <summary>
    /// 目标边长对应 256 PPU。图还是旧像素时按比例降回 64，世界尺寸不变。
    /// </summary>
    public static float PixelsPerUnitForCell(int cellPixels, bool large)
    {
        int target = large ? LargeCell : NormalCell;
        if (cellPixels <= 0)
        {
            return PixelsPerUnit;
        }

        return PixelsPerUnit * cellPixels / target;
    }
}
