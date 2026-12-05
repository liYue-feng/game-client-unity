using System.Collections.Generic;
using Game.Gameplay;
using Game.Network;
using Game.Online;
using Game.Protocol;
using Game.Tests.EditMode.Network.TestDoubles;
using NUnit.Framework;

namespace Game.Tests.EditMode.Online
{
    public sealed class RankSessionAndSettlementContextTests
    {
        private NetworkClient _client;
        private FakeWebSocketTransport _transport;

        [SetUp]
        public void SetUp()
        {
            _client = new NetworkClient();
            _transport = new FakeWebSocketTransport();
            _client.SetTransport(_transport);
            _transport.RaiseOpened();
        }

        [TearDown]
        public void TearDown()
        {
            _client?.Dispose();
            NetworkClient.ResetStaticState();
        }

        [Test]
        public void RankSessionService_FetchRank_SendsGetRankReqAndReturnsParsedItems()
        {
            using var service = new RankSessionService(_client);
            IReadOnlyList<RankItem> received = null;
            string error = null;

            var sent = service.FetchRank(
                rankType: 1,
                start: 0,
                count: 20,
                onSuccess: items => received = items,
                onFailure: reason => error = reason);

            Assert.That(sent, Is.True);
            Assert.That(error, Is.Null);
            Assert.That(_transport.SentPayloads, Has.Count.EqualTo(1));
            Assert.That(Codec.TryDecode(_transport.SentPayloads[0], out var msgId, out var seq, out var body), Is.True);
            Assert.That(msgId, Is.EqualTo(MsgID.GetRankReq));
            var req = GetRankReq.Parser.ParseFrom(body);
            Assert.That(req.RankType, Is.EqualTo(1));
            Assert.That(req.Start, Is.EqualTo(0));
            Assert.That(req.Count, Is.EqualTo(20));

            var resp = new GetRankResp();
            resp.Ranks.Add(new RankItem { Uid = 101, Nickname = "青衫剑客", Level = 12, Score = 4800, Rank = 1 });
            resp.Ranks.Add(new RankItem { Uid = 102, Nickname = "墨客", Level = 9, Score = 3200, Rank = 2 });
            _client.ReceiveFrame(Codec.Encode(MsgID.GetRankResp, seq, resp));

            Assert.That(received, Is.Not.Null);
            Assert.That(received, Has.Count.EqualTo(2));
            Assert.That(received[0].Nickname, Is.EqualTo("青衫剑客"));
            Assert.That(received[0].Score, Is.EqualTo(4800));
            Assert.That(received[1].Rank, Is.EqualTo(2));
        }

        [Test]
        public void RankSessionService_CancelActiveRequest_IgnoresLateResponse()
        {
            using var service = new RankSessionService(_client);
            IReadOnlyList<RankItem> received = null;

            service.FetchRank(1, 0, 10, items => received = items, _ => { });
            Assert.That(Codec.TryDecode(_transport.SentPayloads[0], out _, out var seq, out _), Is.True);
            service.CancelActiveRequest();

            var resp = new GetRankResp();
            resp.Ranks.Add(new RankItem { Uid = 1, Nickname = "迟到", Score = 100, Rank = 1 });
            _client.ReceiveFrame(Codec.Encode(MsgID.GetRankResp, seq, resp));

            Assert.That(received, Is.Null);
        }

        [Test]
        public void BattleSettlementService_UsesContextProviderForDungeonLevelAndStyleId()
        {
            var provider = new FixedContextProvider(dungeonLevel: 3, styleId: 5);
            var service = new BattleSettlementService(_client, provider);

            var req = service.CreateRequest(BattleRunOutcome.Victory, new CombatResultData
            {
                killCount = 14,
                survivalTime = 95,
                playerLevel = 7
            });

            Assert.That(req.DungeonLevel, Is.EqualTo(3));
            Assert.That(req.StyleId, Is.EqualTo(5));
            Assert.That(req.Kills, Is.EqualTo(14));
            Assert.That(req.PlayerLevel, Is.EqualTo(7));
        }

        [Test]
        public void BattleSettlementCoordinator_MergesClientTalentAndStylesBeforeSavingAcceptedArchive()
        {
            using var archiveService = new ArchiveSessionService(_client);
            PlayerArchive persisted = null;
            using var coordinator = new BattleSettlementCoordinator(
                _client,
                archiveService,
                applyArchive: archive => persisted = archive?.Clone(),
                contextProvider: new FixedContextProvider(dungeonLevel: 2, styleId: 4),
                prepareArchiveForSave: serverArchive => OnlineProgressMerger.BuildClientArchiveUpdate(
                    serverArchive,
                    talentPoints: 11,
                    unlockedStyles: new[] { 1, 4 },
                    lastStyleId: 4));

            coordinator.SetSessionState(OnlineSessionState.Ready, 1);

            BattleSettlementResult settled = null;
            coordinator.Settle(BattleRunOutcome.Victory, new CombatResultData
            {
                killCount = 10,
                survivalTime = 60,
                playerLevel = 5
            }, result => settled = result);

            Assert.That(Codec.TryDecode(_transport.SentPayloads[0], out _, out var combatSeq, out var combatBody), Is.True);
            var combatReq = CombatResultReq.Parser.ParseFrom(combatBody);
            Assert.That(combatReq.DungeonLevel, Is.EqualTo(2));
            Assert.That(combatReq.StyleId, Is.EqualTo(4));

            var serverReturnedArchive = new PlayerArchive
            {
                Gold = 999,
                Exp = 500,
                BestScore = 1000,
                TalentPoints = 6,
                LastStyleId = 1
            };
            serverReturnedArchive.UnlockedStyles.Add(1);

            _client.ReceiveFrame(Codec.Encode(MsgID.CombatResultResp, combatSeq, new CombatResultResp
            {
                Success = true,
                RunId = combatReq.RunId,
                RewardGold = 50,
                RewardExp = 80,
                Archive = serverReturnedArchive
            }));

            Assert.That(Codec.TryDecode(_transport.SentPayloads[1], out var saveMsgId, out var saveSeq, out var saveBody), Is.True);
            Assert.That(saveMsgId, Is.EqualTo(MsgID.SaveArchiveReq));
            var saveReq = SaveArchiveReq.Parser.ParseFrom(saveBody);
            Assert.That(saveReq.Archive.Gold, Is.EqualTo(999), "服务端权威字段 Gold 必须保持不变。");
            Assert.That(saveReq.Archive.TalentPoints, Is.EqualTo(11), "客户端最新天赋点必须合入保存。");
            Assert.That(saveReq.Archive.UnlockedStyles, Is.EqualTo(new[] { 1, 4 }));
            Assert.That(saveReq.Archive.LastStyleId, Is.EqualTo(4));

            _client.ReceiveFrame(Codec.Encode(MsgID.SaveArchiveResp, saveSeq, new SaveArchiveResp { Success = true }));

            Assert.That(settled, Is.Not.Null);
            Assert.That(settled.State, Is.EqualTo(BattleSettlementState.Saved));
            Assert.That(persisted.TalentPoints, Is.EqualTo(11));
            Assert.That(persisted.Gold, Is.EqualTo(999));
        }

        private sealed class FixedContextProvider : IBattleSettlementContextProvider
        {
            private readonly BattleSettlementContext _context;

            public FixedContextProvider(int dungeonLevel, int styleId)
            {
                _context = new BattleSettlementContext(dungeonLevel, styleId);
            }

            public BattleSettlementContext GetCurrentContext() => _context;
        }
    }
}
