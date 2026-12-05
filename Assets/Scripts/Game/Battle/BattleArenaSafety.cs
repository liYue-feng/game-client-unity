using UnityEngine;

/// <summary>
/// 战场出界规则。墙负责挡住正常击退，这里的阈值是穿模后的兜底。
/// </summary>
public static class BattleArenaSafety
{
    public const float DeathY = -1.5f;
    public const float OutOfBoundsX = 16f;
    public const float SoftEdgeX = 14.5f;
    public const float FallHealthFraction = 0.1f;
    public const int FallHealthMinimum = 8;
    public const float WaveHealFraction = 0.2f;
    public const float InkPotDropChance = 0.08f;
    public const float InkPotHealFraction = 0.25f;

    public static bool IsOutside(Vector3 position)
    {
        return position.y < DeathY || Mathf.Abs(position.x) > OutOfBoundsX;
    }

    public static int FallHealthCost(int maxHp)
    {
        return Mathf.Max(FallHealthMinimum, Mathf.RoundToInt(maxHp * FallHealthFraction));
    }

    public static int WaveHealAmount(int maxHp)
    {
        return Mathf.Max(0, Mathf.RoundToInt(maxHp * WaveHealFraction));
    }
}
