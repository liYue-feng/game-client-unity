/// <summary>
/// 战斗测试可替换天赋来源；正式运行直接调用 TalentManager。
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
/// 读取天赋时不创建 TalentManager。
/// </summary>
public static class TalentModifierAccess
{
    public static ITalentModifierSource Source { get; set; }

    public static TalentStatModifiers GetActiveModifiers()
    {
        return Source?.GetActiveModifiers() ?? TalentManager.GetActiveModifiers();
    }

    public static StatModifierValue GetActiveModifier(TalentStatType statType)
    {
        return Source?.GetActiveModifier(statType) ?? TalentManager.GetActiveModifier(statType);
    }
}
