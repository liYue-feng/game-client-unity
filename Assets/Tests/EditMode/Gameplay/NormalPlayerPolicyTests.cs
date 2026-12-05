using System.Collections.Generic;
using Game.Gameplay;
using NUnit.Framework;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed class NormalPlayerPolicyTests
    {
        [Test]
        public void Profile_MatchesTheCalibrationContract()
        {
            var profile = NormalPlayerProfile.Default;

            Assert.That(profile.ReactionDelayMinSeconds, Is.EqualTo(0.25f).Within(0.0001f));
            Assert.That(profile.ReactionDelayMaxSeconds, Is.EqualTo(0.40f).Within(0.0001f));
            Assert.That(profile.AttackWhiffChance, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(profile.ParrySuccessChance, Is.EqualTo(0.30f).Within(0.0001f));
            Assert.That(profile.TelegraphDashSuccessChance, Is.EqualTo(0.60f).Within(0.0001f));
            Assert.That(profile.AvoidsRangedAttacks, Is.False);
            Assert.That(profile.WhiffStandoffX, Is.GreaterThan(profile.HitRangeX));
        }

        [Test]
        public void ReactionDelay_HoldsParryUntilTheSampledDelayElapses()
        {
            var rolls = new Queue<float>(new[] { 0f, 0f });
            var brain = new NormalPlayerBrain(() => rolls.Dequeue(), NormalPlayerProfile.Default);

            brain.Decide(Threat(0f, AutoplayStimulus.MeleeTelegraph, 2.4f));
            var early = brain.Decide(Threat(0.10f, AutoplayStimulus.MeleeTelegraph, 2.4f));
            var late = brain.Decide(Threat(0.30f, AutoplayStimulus.MeleeTelegraph, 2.4f));

            Assert.That(early.Parry, Is.False);
            Assert.That(early.Dash, Is.False);
            Assert.That(late.Parry, Is.True);
            Assert.That(rolls, Is.Empty);
        }

        [Test]
        public void ReactionDelay_CanTakeTheFull400Milliseconds()
        {
            var rolls = new Queue<float>(new[] { 1f, 0f });
            var brain = new NormalPlayerBrain(() => rolls.Dequeue(), NormalPlayerProfile.Default);

            brain.Decide(Threat(0f, AutoplayStimulus.MeleeTelegraph, 2.4f));
            var tooSoon = brain.Decide(Threat(0.39f, AutoplayStimulus.MeleeTelegraph, 2.4f));
            var ready = brain.Decide(Threat(0.41f, AutoplayStimulus.MeleeTelegraph, 2.4f));

            Assert.That(tooSoon.Parry, Is.False);
            Assert.That(ready.Parry, Is.True);
        }

        [Test]
        public void FailedParry_StaysInTheHitAndDoesNotDash()
        {
            var rolls = new Queue<float>(new[] { 0f, 0.9f, 1f });
            var brain = new NormalPlayerBrain(() => rolls.Dequeue(), NormalPlayerProfile.Default);

            brain.Decide(Threat(0f, AutoplayStimulus.MeleeTelegraph, 0.4f));
            var command = brain.Decide(Threat(0.5f, AutoplayStimulus.MeleeTelegraph, 0.4f));

            Assert.That(command.Parry, Is.False);
            Assert.That(command.Dash, Is.False);
            Assert.That(command.Attack, Is.True);
        }

        [Test]
        public void WideTelegraph_DashesAwayOnlyWhenTheRollSucceeds()
        {
            var success = new Queue<float>(new[] { 0f, 0.1f });
            var successBrain = new NormalPlayerBrain(() => success.Dequeue(), NormalPlayerProfile.Default);
            successBrain.Decide(Threat(0f, AutoplayStimulus.WideTelegraph, 0.4f));
            var dodged = successBrain.Decide(Threat(0.5f, AutoplayStimulus.WideTelegraph, 0.4f));

            var failure = new Queue<float>(new[] { 0f, 0.95f });
            var failureBrain = new NormalPlayerBrain(() => failure.Dequeue(), NormalPlayerProfile.Default);
            failureBrain.Decide(Threat(0f, AutoplayStimulus.WideTelegraph, 0.4f));
            var hit = failureBrain.Decide(Threat(0.5f, AutoplayStimulus.WideTelegraph, 0.4f));

            Assert.That(dodged.Dash, Is.True);
            Assert.That(dodged.Move, Is.LessThan(0f));
            Assert.That(dodged.Parry, Is.False);
            Assert.That(hit.Dash, Is.False);
            Assert.That(hit.Move, Is.EqualTo(0f));
            Assert.That(hit.Attack, Is.False);
        }

        [Test]
        public void RangedThreat_IsNeverDodged()
        {
            var rolls = new Queue<float>(new[] { 0f, 0f, 0f, 0f });
            var brain = new NormalPlayerBrain(() => rolls.Dequeue(), NormalPlayerProfile.Default);

            var first = brain.Decide(Threat(0f, AutoplayStimulus.Ranged, 4f));
            var later = brain.Decide(Threat(0.8f, AutoplayStimulus.Ranged, 3f));

            Assert.That(first.Dash, Is.False);
            Assert.That(later.Dash, Is.False);
            Assert.That(later.Parry, Is.False);
            Assert.That(later.Move, Is.GreaterThan(0f));
        }

        [Test]
        public void Whiff_AttacksFromOutsideTheHitbox()
        {
            var whiff = new NormalPlayerProfile { AttackWhiffChance = 1f, ReactionDelayMinSeconds = 0f, ReactionDelayMaxSeconds = 0f };
            var accurate = new NormalPlayerProfile { AttackWhiffChance = 0f, ReactionDelayMinSeconds = 0f, ReactionDelayMaxSeconds = 0f };
            var whiffBrain = new NormalPlayerBrain(() => 0f, whiff);
            var accurateBrain = new NormalPlayerBrain(() => 0.99f, accurate);

            var missed = whiffBrain.Decide(Threat(0.2f, AutoplayStimulus.Melee, 0.4f));
            var landed = accurateBrain.Decide(Threat(0.2f, AutoplayStimulus.Melee, 0.4f));

            Assert.That(missed.Attack, Is.False);
            Assert.That(missed.Move, Is.LessThan(0f));
            Assert.That(landed.Attack, Is.True);
            Assert.That(landed.Move, Is.EqualTo(0f));
        }

        [Test]
        public void Whiff_RollsAgainForTheNextSwingAtTheSameEnemy()
        {
            var profile = new NormalPlayerProfile { ReactionDelayMinSeconds = 0f, ReactionDelayMaxSeconds = 0f };
            var rolls = new Queue<float>(new[] { 0f, 1f, 0f });
            var brain = new NormalPlayerBrain(() => rolls.Dequeue(), profile);
            Assert.That(brain.Decide(Threat(0f, AutoplayStimulus.Melee, 0.5f)).Attack, Is.True);

            var swinging = Threat(0.1f, AutoplayStimulus.Melee, 0.5f);
            swinging.Swinging = true;
            brain.Decide(swinging);

            var next = brain.Decide(Threat(0.4f, AutoplayStimulus.Melee, 0.5f));
            Assert.That(next.Attack, Is.False);
            Assert.That(next.Move, Is.LessThan(0f));
        }

        [Test]
        public void SeededSample_LandsNearThePublishedRates()
        {
            var brain = new NormalPlayerBrain(20261205);
            var parries = 0;
            var dashes = 0;
            const int samples = 400;
            for (var i = 0; i < samples; i++)
            {
                brain.Decide(Threat(0f, AutoplayStimulus.MeleeTelegraph, 3f, i + 1));
                if (brain.Decide(Threat(1f, AutoplayStimulus.MeleeTelegraph, 3f, i + 1)).Parry)
                {
                    parries++;
                }
            }

            for (var i = 0; i < samples; i++)
            {
                var id = 1000 + i;
                brain.Decide(Threat(10f, AutoplayStimulus.WideTelegraph, 0.2f, id));
                if (brain.Decide(Threat(11f, AutoplayStimulus.WideTelegraph, 0.2f, id)).Dash)
                {
                    dashes++;
                }
            }

            Assert.That(parries / (float)samples, Is.InRange(0.21f, 0.39f));
            Assert.That(dashes / (float)samples, Is.InRange(0.50f, 0.70f));
        }

        private static AutoplaySense Threat(float now, AutoplayStimulus stimulus, float deltaX, int id = 7)
        {
            return new AutoplaySense
            {
                HasThreat = true,
                ThreatId = id,
                DeltaX = deltaX,
                DeltaY = 0f,
                Stimulus = stimulus,
                Now = now,
                Swinging = false
            };
        }
    }
}
