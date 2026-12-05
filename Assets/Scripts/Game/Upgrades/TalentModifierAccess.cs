using System;
using System.Reflection;

/// <summary>
/// 天赋修正来源。签名与 agy 的 GetActiveModifiers / GetActiveModifier 对齐。
/// 合并后把 Source 留空：反射会调用 TalentManager 上的同名静态方法。
/// </summary>
public interface ITalentModifierSource
{
    TalentStatModifiers GetActiveModifiers();
    StatModifierValue GetActiveModifier(TalentStatType statType);
}

/// <summary>没有天赋数据时的零修正。</summary>
public sealed class ZeroTalentModifierSource : ITalentModifierSource
{
    public static readonly ZeroTalentModifierSource Instance = new ZeroTalentModifierSource();

    public TalentStatModifiers GetActiveModifiers()
    {
        return TalentStatModifiers.Zero;
    }

    public StatModifierValue GetActiveModifier(TalentStatType statType)
    {
        return StatModifierValue.Zero;
    }
}

/// <summary>
/// 战斗属性读取天赋的唯一入口。Source 为空时反射 TalentManager 的静态方法，
/// 方法不存在就返回零修正，不会创建 TalentManager。
/// </summary>
public static class TalentModifierAccess
{
    public static ITalentModifierSource Source { get; set; }

    public static TalentStatModifiers GetActiveModifiers()
    {
        return Resolve().GetActiveModifiers();
    }

    public static StatModifierValue GetActiveModifier(TalentStatType statType)
    {
        return Resolve().GetActiveModifier(statType);
    }

    static ITalentModifierSource Resolve()
    {
        return Source ?? ReflectiveTalentModifierSource.Instance;
    }
}

sealed class ReflectiveTalentModifierSource : ITalentModifierSource
{
    public static readonly ReflectiveTalentModifierSource Instance = new ReflectiveTalentModifierSource();

    MethodInfo _all;
    MethodInfo _one;
    bool _bound;

    public TalentStatModifiers GetActiveModifiers()
    {
        Bind();
        if (_all == null)
        {
            return TalentStatModifiers.Zero;
        }

        var value = _all.Invoke(null, null);
        return value is TalentStatModifiers modifiers ? modifiers : TalentStatModifiers.Zero;
    }

    public StatModifierValue GetActiveModifier(TalentStatType statType)
    {
        Bind();
        if (_one == null)
        {
            return StatModifierValue.Zero;
        }

        var value = _one.Invoke(null, new object[] { statType });
        return value is StatModifierValue modifier ? modifier : StatModifierValue.Zero;
    }

    void Bind()
    {
        if (_bound)
        {
            return;
        }

        _bound = true;
        var type = typeof(TalentManager);
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
        _all = type.GetMethod("GetActiveModifiers", flags, null, Type.EmptyTypes, null);
        _one = type.GetMethod("GetActiveModifier", flags, null, new[] { typeof(TalentStatType) }, null);
    }
}
