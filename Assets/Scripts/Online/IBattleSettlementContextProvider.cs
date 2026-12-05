namespace Game.Online
{
    /// <summary>
    /// 战斗结算上下文（关卡号与战斗流派 ID）。
    /// 供短关卡制与流派系统接入，未配置时安全回退为默认 (1, 1)。
    /// </summary>
    public readonly struct BattleSettlementContext
    {
        public static readonly BattleSettlementContext Default = new BattleSettlementContext(1, 1);

        public BattleSettlementContext(int dungeonLevel, int styleId)
        {
            DungeonLevel = dungeonLevel > 0 ? dungeonLevel : 1;
            StyleId = styleId > 0 ? styleId : 1;
        }

        public int DungeonLevel { get; }
        public int StyleId { get; }
    }

    /// <summary>
    /// 战斗结算上下文提供方接口（供 devin 短关卡制与流派系统注入真实关卡号和流派 ID）。
    /// </summary>
    public interface IBattleSettlementContextProvider
    {
        BattleSettlementContext GetCurrentContext();
    }

    public sealed class DefaultBattleSettlementContextProvider : IBattleSettlementContextProvider
    {
        public static readonly DefaultBattleSettlementContextProvider Instance =
            new DefaultBattleSettlementContextProvider();

        public BattleSettlementContext GetCurrentContext() => BattleSettlementContext.Default;
    }
}
