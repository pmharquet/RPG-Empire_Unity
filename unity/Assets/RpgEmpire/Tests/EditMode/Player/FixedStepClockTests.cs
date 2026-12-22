using System;
using NUnit.Framework;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Tests.EditMode.Player
{
    public sealed class FixedStepClockTests
    {
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(75)]
        [TestCase(144)]
        [TestCase(240)]
        public void TenSeconds_GiveTheSameStepCountAtAnyFrameRate(int framesPerSecond)
        {
            var clock = new FixedStepClock();
            int steps = 0;
            for (int i = 0; i < framesPerSecond * 10; i++)
            {
                steps += clock.Advance(1f / framesPerSecond);
                Assert.That(clock.Alpha, Is.InRange(0f, 1f));
            }

            Assert.That(steps, Is.EqualTo(600).Within(1));
        }

        [Test]
        public void Remainder_BecomesAlpha()
        {
            var clock = new FixedStepClock();

            Assert.That(clock.Advance(FixedStepClock.StepSeconds * 2.25f), Is.EqualTo(2));
            Assert.That(clock.Alpha, Is.EqualTo(0.25f).Within(1e-4f));
        }

        [Test]
        public void LongFrame_IsCapped()
        {
            Assert.That(new FixedStepClock().Advance(30f), Is.EqualTo(15).Within(1));
        }

        [TestCase(-0.01f)]
        [TestCase(float.NaN)]
        public void InvalidDuration_IsRejected(float delta)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new FixedStepClock().Advance(delta));
        }
    }
}
