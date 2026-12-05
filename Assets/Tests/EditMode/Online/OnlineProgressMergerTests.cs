using System.Collections.Generic;
using Game.Online;
using Game.Protocol;
using NUnit.Framework;

namespace Game.Tests.EditMode.Online
{
    public sealed class OnlineProgressMergerTests
    {
        [Test]
        public void Merge_FirstMigrationIntoFreshServerArchive_CarriesLocalTalentPointsAndStyles()
        {
            var server = PlayerProgressState.FromArchive(new PlayerArchive
            {
                SchemaVersion = 1,
                Gold = 0,
                TotalGames = 0,
                TalentPoints = 0,
                LastStyleId = 0
            });
            var local = new LocalProgressSnapshot(
                availableTalentPoints: 8,
                spentTalentPoints: 3,
                unlockedStyles: new[] { 1, 3 },
                lastStyleId: 3,
                hasMigrated: false);

            var result = OnlineProgressMerger.Merge(server, local);

            Assert.That(result.MergedTalentPoints, Is.EqualTo(8));
            Assert.That(result.MergedUnlockedStyles, Is.EqualTo(new[] { 1, 3 }));
            Assert.That(result.MergedLastStyleId, Is.EqualTo(3));
            Assert.That(result.ShouldSaveToServer, Is.True);
            Assert.That(result.ShouldMarkMigrated, Is.True);
        }

        [Test]
        public void Merge_FirstMigrationWithExistingServerProgress_TakesMaxWithoutDuplicatingPoints()
        {
            var serverArchive = new PlayerArchive
            {
                SchemaVersion = 1,
                Gold = 250,
                TotalGames = 4,
                TalentPoints = 6,
                LastStyleId = 2
            };
            serverArchive.UnlockedStyles.Add(new[] { 1, 2 });
            var server = PlayerProgressState.FromArchive(serverArchive);
            var local = new LocalProgressSnapshot(
                availableTalentPoints: 5,
                spentTalentPoints: 0,
                unlockedStyles: new[] { 1, 4 },
                lastStyleId: 1,
                hasMigrated: false);

            var result = OnlineProgressMerger.Merge(server, local);

            Assert.That(result.MergedTalentPoints, Is.EqualTo(6));
            Assert.That(result.MergedUnlockedStyles, Is.EqualTo(new[] { 1, 2, 4 }));
            Assert.That(result.MergedLastStyleId, Is.EqualTo(2));
            Assert.That(result.ShouldSaveToServer, Is.True);
            Assert.That(result.ShouldMarkMigrated, Is.True);
        }

        [Test]
        public void Merge_AfterMigration_ServerArchiveIsAuthoritative()
        {
            var serverArchive = new PlayerArchive
            {
                SchemaVersion = 1,
                Gold = 500,
                TotalGames = 10,
                TalentPoints = 2,
                LastStyleId = 5
            };
            serverArchive.UnlockedStyles.Add(new[] { 1, 5 });
            var server = PlayerProgressState.FromArchive(serverArchive);
            var local = new LocalProgressSnapshot(
                availableTalentPoints: 99,
                spentTalentPoints: 20,
                unlockedStyles: new[] { 1, 2, 3, 4, 5 },
                lastStyleId: 3,
                hasMigrated: true);

            var result = OnlineProgressMerger.Merge(server, local);

            Assert.That(result.MergedTalentPoints, Is.EqualTo(2));
            Assert.That(result.MergedUnlockedStyles, Is.EqualTo(new[] { 1, 5 }));
            Assert.That(result.MergedLastStyleId, Is.EqualTo(5));
            Assert.That(result.ShouldSaveToServer, Is.False);
            Assert.That(result.ShouldMarkMigrated, Is.False);
        }

        [Test]
        public void Merge_EmptyServerStylesAfterMigration_EnsuresDefaultStyleExists()
        {
            var server = PlayerProgressState.FromArchive(new PlayerArchive
            {
                TalentPoints = 4,
                LastStyleId = 0
            });
            var local = new LocalProgressSnapshot(
                availableTalentPoints: 10,
                spentTalentPoints: 0,
                unlockedStyles: new[] { 1, 2 },
                lastStyleId: 2,
                hasMigrated: true);

            var result = OnlineProgressMerger.Merge(server, local);

            Assert.That(result.MergedTalentPoints, Is.EqualTo(4));
            Assert.That(result.MergedUnlockedStyles, Is.EqualTo(new[] { OnlineProgressMerger.DefaultStyleId }));
            Assert.That(result.MergedLastStyleId, Is.EqualTo(OnlineProgressMerger.DefaultStyleId));
            Assert.That(result.ShouldSaveToServer, Is.True);
        }

        [Test]
        public void BuildClientArchiveUpdate_PreservesServerAuthoritativeFieldsAndUpdatesClientFields()
        {
            var serverArchive = new PlayerArchive
            {
                SchemaVersion = 2,
                Gold = 777,
                Exp = 1234,
                BestScore = 99999,
                TotalKills = 321,
                TotalGames = 15,
                HighestClearedDungeon = 3,
                TalentPoints = 1,
                LastStyleId = 1
            };
            serverArchive.UnlockedStyles.Add(1);

            var updated = OnlineProgressMerger.BuildClientArchiveUpdate(
                serverArchive,
                talentPoints: 12,
                unlockedStyles: new List<int> { 3, 1, 3, -1 },
                lastStyleId: 3);

            Assert.That(updated.SchemaVersion, Is.EqualTo(2));
            Assert.That(updated.Gold, Is.EqualTo(777));
            Assert.That(updated.Exp, Is.EqualTo(1234));
            Assert.That(updated.BestScore, Is.EqualTo(99999));
            Assert.That(updated.TotalKills, Is.EqualTo(321));
            Assert.That(updated.TotalGames, Is.EqualTo(15));
            Assert.That(updated.HighestClearedDungeon, Is.EqualTo(3));
            Assert.That(updated.TalentPoints, Is.EqualTo(12));
            Assert.That(updated.UnlockedStyles, Is.EqualTo(new[] { 1, 3 }));
            Assert.That(updated.LastStyleId, Is.EqualTo(3));
        }

        [Test]
        public void BuildClientArchiveUpdate_FirstSaveUsesSchemaVersionOne()
        {
            var updated = OnlineProgressMerger.BuildClientArchiveUpdate(new PlayerArchive(), 5, new[] { 1 }, 1);
            Assert.That(updated.SchemaVersion, Is.EqualTo(1));
            Assert.That(updated.TalentPoints, Is.EqualTo(5));
            Assert.That(updated.UnlockedStyles, Is.EqualTo(new[] { 1 }));
        }
    }
}
