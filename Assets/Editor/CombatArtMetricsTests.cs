using NUnit.Framework;
using UnityEngine;

namespace Game.Editor
{
    public sealed class CombatArtMetricsTests
    {
        [Test]
        public void SpriteFilter_IsBilinear_AndFourTimesScaleKeepsWorldSize()
        {
            Assert.That(CombatArtMetrics.SpriteFilter, Is.EqualTo(FilterMode.Bilinear));
            Assert.That(CombatArtMetrics.NormalCell, Is.EqualTo(256));
            Assert.That(CombatArtMetrics.LargeCell, Is.EqualTo(384));
            Assert.That(CombatArtMetrics.PixelsPerUnit, Is.EqualTo(256f));
            Assert.That(CombatArtMetrics.NormalCell / CombatArtMetrics.PixelsPerUnit, Is.EqualTo(1f).Within(0.001f));
            Assert.That(CombatArtMetrics.LargeCell / CombatArtMetrics.PixelsPerUnit, Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(CombatArtMetrics.PixelsPerUnitForCell(64, false), Is.EqualTo(64f).Within(0.001f));
            Assert.That(CombatArtMetrics.PixelsPerUnitForCell(256, false), Is.EqualTo(256f).Within(0.001f));
            Assert.That(CombatArtMetrics.PixelsPerUnitForCell(96, true), Is.EqualTo(64f).Within(0.001f));
            Assert.That(CombatArtMetrics.PixelsPerUnitForCell(384, true), Is.EqualTo(256f).Within(0.001f));
            Assert.That(CombatSpriteFrameAnimator.PlayerCellPixels, Is.EqualTo(CombatArtMetrics.NormalCell));
            Assert.That(CombatSpriteFrameAnimator.LargeCellPixels, Is.EqualTo(CombatArtMetrics.LargeCell));
        }
    }
}
