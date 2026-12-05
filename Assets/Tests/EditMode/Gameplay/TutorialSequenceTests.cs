using Game.Gameplay;
using NUnit.Framework;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed class TutorialSequenceTests
    {
        [Test]
        public void StepsAdvanceOnlyInOrderAndIgnoreOtherActions()
        {
            var sequence = new TutorialSequence(0);
            var completed = 0;
            sequence.StepCompleted += _ => completed++;

            sequence.Observe(0f, true, true, true, 1f);
            Assert.That(sequence.Current, Is.EqualTo(TutorialStep.Move));
            Assert.That(completed, Is.EqualTo(0));

            sequence.Observe(1f, false, false, false, 0.59f);
            Assert.That(sequence.Current, Is.EqualTo(TutorialStep.Move));
            sequence.Observe(1f, false, false, false, 0.02f);
            Assert.That(sequence.IsLingering, Is.True);
            Assert.That(sequence.PersistedStep, Is.EqualTo(1));
            Assert.That(completed, Is.EqualTo(1));

            sequence.Observe(1f, true, true, true, 0.8f);
            Assert.That(sequence.Current, Is.EqualTo(TutorialStep.Attack));
            Assert.That(sequence.IsLingering, Is.False);

            sequence.Observe(0f, true, false, false, 0.01f);
            sequence.Observe(0f, false, false, false, 0.8f);
            Assert.That(sequence.Current, Is.EqualTo(TutorialStep.Dash));

            sequence.Observe(0f, false, true, false, 0.01f);
            sequence.Observe(0f, false, false, false, 0.8f);
            Assert.That(sequence.Current, Is.EqualTo(TutorialStep.Parry));

            sequence.Observe(0f, false, false, true, 0.01f);
            sequence.Observe(0f, false, false, false, 0.8f);
            Assert.That(sequence.IsDone, Is.True);
            Assert.That(sequence.PersistedStep, Is.EqualTo((int)TutorialStep.Done));

            sequence.Observe(1f, true, true, true, 1f);
            Assert.That(sequence.IsDone, Is.True);
        }

        [Test]
        public void HintsNameTheSchemeThatIsActuallyAvailable()
        {
            Assert.That(TutorialSequence.Hint(TutorialStep.Move, InputScheme.Keyboard), Does.Contain("A"));
            Assert.That(TutorialSequence.Hint(TutorialStep.Attack, InputScheme.Keyboard), Does.Contain("J"));
            Assert.That(TutorialSequence.Hint(TutorialStep.Dash, InputScheme.Keyboard), Does.Contain("L"));
            Assert.That(TutorialSequence.Hint(TutorialStep.Parry, InputScheme.Keyboard), Does.Contain("K"));

            Assert.That(TutorialSequence.Hint(TutorialStep.Move, InputScheme.Touch), Does.Contain("左半屏"));
            Assert.That(TutorialSequence.Hint(TutorialStep.Attack, InputScheme.Touch), Does.Contain("轻点"));
            Assert.That(TutorialSequence.Hint(TutorialStep.Dash, InputScheme.Touch), Does.Contain("横划"));
            Assert.That(TutorialSequence.Hint(TutorialStep.Parry, InputScheme.Touch), Does.Contain("长按"));
            Assert.That(TutorialSequence.Hint(TutorialStep.Done, InputScheme.Touch), Is.Empty);
        }

        [Test]
        public void SavedDoneStepDoesNotRestart()
        {
            var sequence = new TutorialSequence(99);
            Assert.That(sequence.IsDone, Is.True);
            sequence.Observe(1f, true, true, true, 1f);
            Assert.That(sequence.PersistedStep, Is.EqualTo((int)TutorialStep.Done));
        }
    }
}
