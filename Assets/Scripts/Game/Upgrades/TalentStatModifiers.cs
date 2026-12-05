using UnityEngine;

/// <summary>
/// 天赋修正属性类型。签名与 agy 分支 TalentManager 上的只读接口一致。
/// 合并该分支时删除本文件，改用对方 TalentManager.cs 里的同名类型。
/// </summary>
public enum TalentStatType
{
    Attack = 0,
    MaxHp = 1,
    MoveSpeed = 2,
    ExpGain = 3,
    CritChance = 4,
    Lifesteal = 5,
    CooldownReduction = 6,
    StartingLevel = 7
}

/// <summary>
/// 单项属性的只读修正。推荐公式：(baseValue + Flat) * (1 + Multiplier)。
/// </summary>
public readonly struct StatModifierValue
{
    public static readonly StatModifierValue Zero = new StatModifierValue(0f, 0f);

    public float Flat { get; }
    public float Multiplier { get; }

    public StatModifierValue(float flat, float multiplier = 0f)
    {
        Flat = flat;
        Multiplier = multiplier;
    }

    public float Apply(float baseValue)
    {
        return (baseValue + Flat) * (1f + Multiplier);
    }

    public int ApplyToInt(int baseValue)
    {
        return Mathf.RoundToInt(Apply(baseValue));
    }
}

/// <summary>
/// 天赋战斗修正快照。冷却缩减的 Flat 限制在 0 到 0.5。
/// 暴击、吸血、冷却、经验的节点数值是百分点数，这里换成比例。
/// </summary>
public readonly struct TalentStatModifiers
{
    public const float MaxCooldownReduction = 0.5f;
    public static readonly TalentStatModifiers Zero = new TalentStatModifiers(
        StatModifierValue.Zero,
        StatModifierValue.Zero,
        StatModifierValue.Zero,
        StatModifierValue.Zero,
        StatModifierValue.Zero,
        StatModifierValue.Zero,
        StatModifierValue.Zero,
        0);

    public StatModifierValue Attack { get; }
    public StatModifierValue MaxHp { get; }
    public StatModifierValue MoveSpeed { get; }
    public StatModifierValue ExpGain { get; }
    public StatModifierValue CritChance { get; }
    public StatModifierValue Lifesteal { get; }
    public StatModifierValue CooldownReduction { get; }
    public int StartingLevelBonus { get; }

    public TalentStatModifiers(
        StatModifierValue attack,
        StatModifierValue maxHp,
        StatModifierValue moveSpeed,
        StatModifierValue expGain,
        StatModifierValue critChance,
        StatModifierValue lifesteal,
        StatModifierValue cooldownReduction,
        int startingLevelBonus)
    {
        Attack = attack;
        MaxHp = maxHp;
        MoveSpeed = moveSpeed;
        ExpGain = expGain;
        CritChance = critChance;
        Lifesteal = lifesteal;
        CooldownReduction = new StatModifierValue(
            Mathf.Clamp(cooldownReduction.Flat, 0f, MaxCooldownReduction),
            cooldownReduction.Multiplier);
        StartingLevelBonus = Mathf.Max(0, startingLevelBonus);
    }

    public int AttackBonus => Mathf.RoundToInt(Attack.Flat);
    public int MaxHpBonus => Mathf.RoundToInt(MaxHp.Flat);
    public float MoveSpeedBonus => MoveSpeed.Flat;
    public float ExpGainMultiplier => 1f + ExpGain.Multiplier;
    public float CritChanceBonus => CritChance.Flat;
    public float LifestealRate => Lifesteal.Flat;
    public float CooldownReductionRate => CooldownReduction.Flat;
    public float CooldownMultiplier => Mathf.Clamp(1f - CooldownReduction.Flat, 1f - MaxCooldownReduction, 1f);

    public StatModifierValue Get(TalentStatType statType)
    {
        switch (statType)
        {
            case TalentStatType.Attack:
                return Attack;
            case TalentStatType.MaxHp:
                return MaxHp;
            case TalentStatType.MoveSpeed:
                return MoveSpeed;
            case TalentStatType.ExpGain:
                return ExpGain;
            case TalentStatType.CritChance:
                return CritChance;
            case TalentStatType.Lifesteal:
                return Lifesteal;
            case TalentStatType.CooldownReduction:
                return CooldownReduction;
            case TalentStatType.StartingLevel:
                return new StatModifierValue(StartingLevelBonus, 0f);
            default:
                return StatModifierValue.Zero;
        }
    }
}
