using System.Collections.Generic;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode.Gameplay
{
    public sealed class TouchInputRouterTests
    {
        private static readonly Vector2 ScreenSize = new Vector2(1000f, 500f);

        [Test]
        public void LeftHalfDragMovesAndReleaseStops()
        {
            var router = new TouchInputRouter();
            var begin = Frame(router, 0f, Sample(1, TouchSamplePhase.Began, new Vector2(120f, 200f)));
            Assert.That(begin.JoystickActive, Is.True);
            Assert.That(begin.Move, Is.EqualTo(0f).Within(0.001f));

            var drag = Frame(router, 0.1f,
                Sample(1, TouchSamplePhase.Moved, new Vector2(120f + router.JoystickRadius(ScreenSize), 200f)));
            Assert.That(drag.Move, Is.EqualTo(1f).Within(0.001f));
            Assert.That(drag.Attack, Is.False);

            var end = Frame(router, 0.2f, Sample(1, TouchSamplePhase.Ended, new Vector2(180f, 200f)));
            Assert.That(end.JoystickActive, Is.False);
            Assert.That(end.Move, Is.EqualTo(0f));
        }

        [Test]
        public void JoystickDeadZoneIgnoresASmallDrag()
        {
            var router = new TouchInputRouter();
            Frame(router, 0f, Sample(1, TouchSamplePhase.Began, new Vector2(120f, 200f)));
            var drag = Frame(router, 0.05f, Sample(1, TouchSamplePhase.Moved, new Vector2(125f, 200f)));

            Assert.That(drag.JoystickActive, Is.True);
            Assert.That(drag.Move, Is.EqualTo(0f));
        }

        [Test]
        public void RightHalfRecognizesTapSwipeUpHorizontalSwipeAndLongPress()
        {
            var tap = new TouchInputRouter();
            Frame(tap, 0f, Sample(2, TouchSamplePhase.Began, new Vector2(760f, 220f)));
            var tapped = Frame(tap, 0.08f, Sample(2, TouchSamplePhase.Ended, new Vector2(764f, 224f)));
            Assert.That(tapped.Attack, Is.True);
            Assert.That(tapped.HeavyAttack, Is.False);
            Assert.That(tapped.Dash, Is.False);
            Assert.That(tapped.Parry, Is.False);

            var heavy = new TouchInputRouter();
            Frame(heavy, 0f, Sample(3, TouchSamplePhase.Began, new Vector2(760f, 180f)));
            var swipedUp = Frame(heavy, 0.12f, Sample(3, TouchSamplePhase.Moved, new Vector2(768f, 240f)));
            Assert.That(swipedUp.HeavyAttack, Is.True);
            Assert.That(swipedUp.Attack, Is.False);
            var heavyEnd = Frame(heavy, 0.2f, Sample(3, TouchSamplePhase.Ended, new Vector2(768f, 240f)));
            Assert.That(heavyEnd.Attack, Is.False, "上滑松手不能再当成点击。");

            var dash = new TouchInputRouter();
            Frame(dash, 0f, Sample(4, TouchSamplePhase.Began, new Vector2(700f, 200f)));
            var swiped = Frame(dash, 0.1f, Sample(4, TouchSamplePhase.Moved, new Vector2(780f, 206f)));
            Assert.That(swiped.Dash, Is.True);
            Assert.That(swiped.DashDirection, Is.EqualTo(1));

            var back = new TouchInputRouter();
            Frame(back, 0f, Sample(5, TouchSamplePhase.Began, new Vector2(800f, 200f)));
            var swipedLeft = Frame(back, 0.1f, Sample(5, TouchSamplePhase.Moved, new Vector2(720f, 190f)));
            Assert.That(swipedLeft.Dash, Is.True);
            Assert.That(swipedLeft.DashDirection, Is.EqualTo(-1));

            var down = new TouchInputRouter();
            Frame(down, 0f, Sample(6, TouchSamplePhase.Began, new Vector2(760f, 240f)));
            var swipedDown = Frame(down, 0.1f, Sample(6, TouchSamplePhase.Moved, new Vector2(760f, 160f)));
            var downEnd = Frame(down, 0.16f, Sample(6, TouchSamplePhase.Ended, new Vector2(760f, 160f)));
            Assert.That(swipedDown.Attack || swipedDown.HeavyAttack || swipedDown.Dash || swipedDown.Parry, Is.False);
            Assert.That(downEnd.Attack, Is.False);

            var parry = new TouchInputRouter();
            Frame(parry, 0f, Sample(7, TouchSamplePhase.Began, new Vector2(760f, 200f)));
            var early = Frame(parry, 0.2f, Sample(7, TouchSamplePhase.Stationary, new Vector2(762f, 201f)));
            Assert.That(early.Parry, Is.False);
            var held = Frame(parry, 0.36f, Sample(7, TouchSamplePhase.Stationary, new Vector2(762f, 201f)));
            Assert.That(held.Parry, Is.True);
            Assert.That(held.Attack, Is.False);
            var again = Frame(parry, 0.5f, Sample(7, TouchSamplePhase.Stationary, new Vector2(762f, 201f)));
            Assert.That(again.Parry, Is.False, "长按只在越过阈值的那一帧触发。");
        }

        [Test]
        public void JoystickAndGestureCanHappenOnTheSameFrame()
        {
            var router = new TouchInputRouter();
            Frame(router, 0f, Sample(1, TouchSamplePhase.Began, new Vector2(100f, 180f)));
            var both = router.Process(new List<TouchSample>
            {
                Sample(1, TouchSamplePhase.Moved, new Vector2(100f + router.JoystickRadius(ScreenSize), 180f)),
                Sample(2, TouchSamplePhase.Began, new Vector2(760f, 200f))
            }, 0.1f, ScreenSize);
            var ended = router.Process(new List<TouchSample>
            {
                Sample(1, TouchSamplePhase.Moved, new Vector2(100f + router.JoystickRadius(ScreenSize), 180f)),
                Sample(2, TouchSamplePhase.Ended, new Vector2(764f, 204f))
            }, 0.16f, ScreenSize);

            Assert.That(both.Move, Is.EqualTo(1f).Within(0.001f));
            Assert.That(ended.Move, Is.EqualTo(1f).Within(0.001f));
            Assert.That(ended.Attack, Is.True);
        }

        private static TouchFrameOutput Frame(TouchInputRouter router, float time, TouchSample sample)
        {
            return router.Process(new List<TouchSample> { sample }, time, ScreenSize);
        }

        private static TouchSample Sample(int finger, TouchSamplePhase phase, Vector2 position)
        {
            return new TouchSample(finger, phase, position);
        }
    }
}
