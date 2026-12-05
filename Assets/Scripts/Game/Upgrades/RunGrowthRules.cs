using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 局内成长的统一数值。稀有度、减速、冷却和拾取范围都从这里读，避免各系统各写一套。
/// </summary>
public static class RunGrowthRules
{
    public const float BaseAttractRange = 3f;
    public const float MaxSlowPercent = 0.6f;
    public const float BossControlResistance = 0.5f;
    public const float MaxCooldownReduction = 0.6f;
    public const float FrostSlowPerLevel = 0.2f;

    public static float RarityWeight(ItemData.Rarity rarity)
    {
        switch (rarity)
        {
            case ItemData.Rarity.Epic: return 1f;
            case ItemData.Rarity.Rare: return 4f;
            default: return 12f;
        }
    }

    /// <summary>roll01 为 0 到 1。权重越大越容易被抽中。</summary>
    public static ItemData PickWeighted(IReadOnlyList<ItemData> pool, float roll01)
    {
        if (pool == null || pool.Count == 0)
        {
            return null;
        }

        float total = 0f;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] == null) continue;
            total += RarityWeight(pool[i].rarity);
        }

        if (total <= 0f)
        {
            return pool[0];
        }

        float cursor = Mathf.Clamp01(roll01) * total;
        float accumulated = 0f;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] == null) continue;
            accumulated += RarityWeight(pool[i].rarity);
            if (cursor <= accumulated)
            {
                return pool[i];
            }
        }

        return pool[pool.Count - 1];
    }

    public static float ClampSlow(float rawSlow)
    {
        return Mathf.Clamp(rawSlow, 0f, MaxSlowPercent);
    }

    public static float MovementScale(float rawSlow, bool boss)
    {
        float slow = ClampSlow(rawSlow);
        if (boss)
        {
            slow *= 1f - BossControlResistance;
        }

        return 1f - slow;
    }

    public static float CooldownFraction(float cooldownPercent)
    {
        return Mathf.Clamp(cooldownPercent / 100f, 0f, MaxCooldownReduction);
    }

    public static float AttackInterval(float baseInterval, float cooldownPercent)
    {
        return Mathf.Max(0.1f, baseInterval * (1f - CooldownFraction(cooldownPercent)));
    }

    public static float AttractRange(float pickupBonusPercent)
    {
        return BaseAttractRange * (1f + Mathf.Max(0f, pickupBonusPercent) / 100f);
    }
}
