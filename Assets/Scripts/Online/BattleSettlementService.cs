using System;
using Game.Gameplay;
using Game.Network;
using Game.Protocol;

namespace Game.Online
{
    public sealed class BattleSettlementService
    {
        private readonly NetworkClient _client;
        private IBattleSettlementContextProvider _contextProvider;

        public BattleSettlementService(
            NetworkClient client,
            IBattleSettlementContextProvider contextProvider = null)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _contextProvider = contextProvider ?? DefaultBattleSettlementContextProvider.Instance;
        }

        public void SetContextProvider(IBattleSettlementContextProvider contextProvider)
        {
            _contextProvider = contextProvider ?? DefaultBattleSettlementContextProvider.Instance;
        }

        public CombatResultReq CreateRequest(BattleRunOutcome outcome, CombatResultData data)
        {
            var context = _contextProvider != null
                ? _contextProvider.GetCurrentContext()
                : BattleSettlementContext.Default;
            return CreateRequest(outcome, data, context);
        }

        public CombatResultReq CreateRequest(
            BattleRunOutcome outcome,
            CombatResultData data,
            BattleSettlementContext context)
        {
            data = data ?? new CombatResultData();
            return new CombatResultReq
            {
                RunId = Guid.NewGuid().ToString("N"),
                DungeonLevel = LevelProgressRules.ReportedDungeonLevel(data.dungeonLevel > 0 ? data.dungeonLevel : context.DungeonLevel),
                Score = Math.Max(0, data.killCount) * 100L,
                Kills = Math.Max(0, data.killCount),
                SurvivalTime = Math.Max(0, data.survivalTime),
                StyleId = data.styleId > 0 ? data.styleId : Math.Max(1, context.StyleId),
                Outcome = outcome == BattleRunOutcome.Victory
                    ? BattleOutcome.Victory
                    : BattleOutcome.Defeat,
                PlayerLevel = Math.Max(1, data.playerLevel)
            };
        }

        public bool Send(
            CombatResultReq request,
            Action<CombatResultResp> onSuccess,
            Action<string> onFailure,
            out uint seq)
        {
            if (request == null)
            {
                seq = 0;
                return false;
            }

            return _client.Request<CombatResultReq, CombatResultResp>(
                MsgID.CombatResultReq,
                MsgID.CombatResultResp,
                request,
                onSuccess,
                onFailure,
                out seq);
        }
    }
}
