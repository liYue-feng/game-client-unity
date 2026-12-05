using System.IO;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed class Chapter2EnemyBalanceTests
    {
        [Test]
        public void PaletteMatchesArtDirectionHexes()
        {
            var docPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "docs", "art-direction.md"));
            var doc = File.ReadAllText(docPath);

            AssertColor(doc, "焦墨", "#1A1917", Chapter2ArtPalette.ScorchedInk);
            AssertColor(doc, "浓墨", "#2E2B28", Chapter2ArtPalette.ThickInk);
            AssertColor(doc, "重墨", "#4A4642", Chapter2ArtPalette.HeavyInk);
            AssertColor(doc, "淡墨", "#8A857E", Chapter2ArtPalette.LightInk);
            AssertColor(doc, "清墨", "#C9C3B8", Chapter2ArtPalette.ClearInk);
            AssertColor(doc, "宣纸", "#F2ECE0", Chapter2ArtPalette.RicePaper);
            AssertColor(doc, "旧纸", "#E6DDCB", Chapter2ArtPalette.AgedPaper);
            AssertColor(doc, "朱砂", "#B8322A", Chapter2ArtPalette.Cinnabar);
            AssertColor(doc, "赭石", "#9C6B3C", Chapter2ArtPalette.Ochre);
            AssertColor(doc, "花青", "#3D5A6C", Chapter2ArtPalette.Cyanine);
            Assert.That(Chapter2ArtPalette.Allowed, Has.Length.EqualTo(10));
        }

        [Test]
        public void ChapterTwoStatsStayAboveTheChapterOneBossBaseline()
        {
            Assert.That(Chapter2EnemyBalance.PaperDollMaxHp, Is.EqualTo(1));
            Assert.That(Chapter2EnemyBalance.PaperDollMoveSpeed, Is.GreaterThan(4f));
            Assert.That(Chapter2EnemyBalance.InkBurstLingerSeconds, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(Chapter2EnemyBalance.InkBurstTelegraphSeconds, Is.GreaterThan(0.3f));

            Assert.That(Chapter2EnemyBalance.InkMonkMoveSpeed, Is.LessThan(2f));
            Assert.That(Chapter2EnemyBalance.InkMonkTelegraphSeconds, Is.GreaterThan(0.8f));
            Assert.That(Chapter2EnemyBalance.GuardBreakSeconds, Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(Chapter2EnemyBalance.GuardBreakDamageMultiplier, Is.GreaterThan(1f));

            Assert.That(Chapter2EnemyBalance.BellSoulMaxHp, Is.GreaterThan(300));
            Assert.That(Chapter2EnemyBalance.BellChargeDamage, Is.GreaterThan(30));
            Assert.That(Chapter2EnemyBalance.BellSoulContactDamage, Is.GreaterThan(25));
            Assert.That(Chapter2EnemyBalance.SwarmPerSide, Is.InRange(3, 5));
        }

        [Test]
        public void BellSoulPhaseTwoStartsOnlyBelowHalfHealth()
        {
            const int maxHp = 440;
            Assert.That(Chapter2EnemyBalance.ResolveBellSoulPhase(maxHp, maxHp), Is.EqualTo(1));
            Assert.That(Chapter2EnemyBalance.ResolveBellSoulPhase(220, maxHp), Is.EqualTo(1));
            Assert.That(Chapter2EnemyBalance.ResolveBellSoulPhase(219, maxHp), Is.EqualTo(2));
            Assert.That(Chapter2EnemyBalance.ResolveBellSoulPhase(0, maxHp), Is.EqualTo(2));
            Assert.That(Chapter2EnemyBalance.ResolveBellSoulPhase(10, 0), Is.EqualTo(1));
        }

        [Test]
        public void InkMonkGuardBlocksFrontLightsAndOpensOnHeavyOrBackHits()
        {
            Assert.That(Chapter2InkMonkGuard.IsFrontHit(1, -1f), Is.True);
            Assert.That(Chapter2InkMonkGuard.IsFrontHit(1, 0f), Is.True);
            Assert.That(Chapter2InkMonkGuard.IsFrontHit(1, 1f), Is.False);
            Assert.That(Chapter2InkMonkGuard.IsFrontHit(-1, 1f), Is.True);
            Assert.That(Chapter2InkMonkGuard.IsFrontHit(-1, -1f), Is.False);

            Assert.That(
                Chapter2InkMonkGuard.Evaluate(false, true, false),
                Is.EqualTo(Chapter2GuardVerdict.Blocked));
            Assert.That(
                Chapter2InkMonkGuard.Evaluate(false, true, true),
                Is.EqualTo(Chapter2GuardVerdict.BreakAndHit));
            Assert.That(
                Chapter2InkMonkGuard.Evaluate(false, false, false),
                Is.EqualTo(Chapter2GuardVerdict.Hit));
            Assert.That(
                Chapter2InkMonkGuard.Evaluate(true, true, false),
                Is.EqualTo(Chapter2GuardVerdict.Hit));
        }

        [Test]
        public void AttackPlansKeepTelegraphGeometryAndParryRules()
        {
            var lunge = Chapter2AttackPlans.PaperDollLunge(1, 8);
            Assert.That(lunge.IsValid, Is.True);
            Assert.That(lunge.IsParryable, Is.True);
            Assert.That(lunge.TelegraphDuration, Is.GreaterThan(0f));

            var ink = Chapter2AttackPlans.PaperDollInkBurst(14);
            Assert.That(ink.AttackId, Is.EqualTo("paper_ink"));
            Assert.That(ink.Shape, Is.EqualTo(EnemyTelegraphShape.Circle));
            Assert.That(ink.IsParryable, Is.False);
            Assert.That(ink.Radius, Is.EqualTo(Chapter2EnemyBalance.InkBurstRadius).Within(0.001f));
            Assert.That(ink.TelegraphDuration, Is.EqualTo(Chapter2EnemyBalance.InkBurstTelegraphSeconds).Within(0.001f));

            var sweep = Chapter2AttackPlans.InkMonkSweep(-1, 22);
            Assert.That(sweep.AttackId, Is.EqualTo("ink_monk_sweep"));
            Assert.That(sweep.IsParryable, Is.True);
            Assert.That(sweep.TelegraphDuration, Is.GreaterThan(0.8f));
            Assert.That(sweep.FacingDirection, Is.EqualTo(-1));
            Assert.That(sweep.LocalOffset.x, Is.LessThan(0f));

            var charge = Chapter2AttackPlans.BellCharge(1, 34);
            Assert.That(charge.AttackId, Is.EqualTo("bell_charge"));
            Assert.That(charge.IsParryable, Is.True);
            Assert.That(charge.Shape, Is.EqualTo(EnemyTelegraphShape.Box));
            Assert.That(charge.Damage, Is.EqualTo(34));

            var wave = Chapter2AttackPlans.BellWavePulse(-1, 2.55f, 20);
            Assert.That(wave.AttackId, Is.EqualTo("bell_wave"));
            Assert.That(wave.IsParryable, Is.False);
            Assert.That(wave.LocalOffset.x, Is.EqualTo(-2.55f).Within(0.001f));
            Assert.That(wave.Radius, Is.GreaterThan(0.5f));

            var rain = Chapter2AttackPlans.BellRainDrop(16);
            Assert.That(rain.AttackId, Is.EqualTo("bell_rain"));
            Assert.That(rain.IsParryable, Is.False);
            Assert.That(rain.Shape, Is.EqualTo(EnemyTelegraphShape.Circle));

            var summon = Chapter2AttackPlans.BellSummonMark();
            Assert.That(summon.AttackId, Is.EqualTo("bell_summon"));
            Assert.That(summon.Damage, Is.EqualTo(0));
            Assert.That(summon.IsValid, Is.True);
            Assert.That(summon.TelegraphDuration, Is.GreaterThan(0.4f));
        }

        [Test]
        public void IntegrationDocNamesThePoolKeysAndBossHook()
        {
            var docPath = Path.GetFullPath(Path.Combine(
                Application.dataPath, "..", "docs", "chapter2-integration.md"));
            var doc = File.ReadAllText(docPath);

            Assert.That(doc, Does.Contain(Chapter2EnemyBalance.PaperDollId));
            Assert.That(doc, Does.Contain(Chapter2EnemyBalance.InkMonkId));
            Assert.That(doc, Does.Contain(Chapter2EnemyBalance.BellSoulId));
            Assert.That(doc, Does.Contain("Chapter2EnemyRegistry.TryPopulate"));
            Assert.That(doc, Does.Contain("BellSoul"));
            Assert.That(doc, Does.Contain("OnBossSpawned"));
        }

        private static void AssertColor(string doc, string name, string hex, Color32 color)
        {
            Assert.That(doc, Does.Contain(name));
            Assert.That(doc, Does.Contain(hex));
            Assert.That(color.r, Is.EqualTo(byte.Parse(hex.Substring(1, 2), System.Globalization.NumberStyles.HexNumber)));
            Assert.That(color.g, Is.EqualTo(byte.Parse(hex.Substring(3, 2), System.Globalization.NumberStyles.HexNumber)));
            Assert.That(color.b, Is.EqualTo(byte.Parse(hex.Substring(5, 2), System.Globalization.NumberStyles.HexNumber)));
            Assert.That(color.a, Is.EqualTo(255));
        }
    }
}
