using Game.Gameplay;
using Game.Network;
using Game.Online;
using NUnit.Framework;

namespace Game.Tests.EditMode.Online
{
    public sealed class BattleSettlementLevelTests
    {
        [Test]
        public void CreateRequestReportsTheRealDungeonLevelInsideTheServerRange()
        {
            using (var client = new NetworkClient())
            {
                var service = new BattleSettlementService(client);

                var fourth = service.CreateRequest(
                    BattleRunOutcome.Victory,
                    new CombatResultData { dungeonLevel = 4, killCount = 2 });
                var unset = service.CreateRequest(BattleRunOutcome.Defeat, new CombatResultData());
                var above = service.CreateRequest(
                    BattleRunOutcome.Victory,
                    new CombatResultData { dungeonLevel = 140, killCount = 1 });
                var below = service.CreateRequest(
                    BattleRunOutcome.Victory,
                    new CombatResultData { dungeonLevel = 0, killCount = 1 });

                Assert.That(fourth.DungeonLevel, Is.EqualTo(4));
                Assert.That(unset.DungeonLevel, Is.EqualTo(1));
                Assert.That(above.DungeonLevel, Is.EqualTo(100));
                Assert.That(below.DungeonLevel, Is.EqualTo(1));
            }
        }
    }
}
