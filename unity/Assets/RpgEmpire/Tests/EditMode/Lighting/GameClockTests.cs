using System;
using NUnit.Framework;
using RpgEmpire.Domain.Lighting;

namespace RpgEmpire.Tests.EditMode.Lighting
{
    public sealed class GameClockTests
    {
        [Test]
        public void DemarreLeMatin() => Assert.That(new GameClock().Hour, Is.EqualTo(9f).Within(0.001f));

        [Test]
        public void AvanceEtBoucleApresMinuit()
        {
            var clock = new GameClock(cycleSeconds: 240f, startHour: 23f);
            clock.Tick(20f);
            Assert.That(clock.Hour, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void ResteJusteSurUnCycleEntierA60ImagesParSeconde()
        {
            var clock = new GameClock(cycleSeconds: 1440f, startHour: 9f);
            for (var i = 0; i < 1440 * 60; i++)
            {
                clock.Tick(1f / 60f);
            }

            Assert.That(clock.Hour, Is.EqualTo(9f).Within(0.01f));
        }

        [Test]
        public void SeSauvegardeEnUnFlottant()
        {
            var source = new GameClock();
            source.Tick(500f);
            var restored = new GameClock();
            restored.Restore(source.TimeOfDay);
            Assert.That(restored.TimeOfDay, Is.EqualTo(source.TimeOfDay));
        }

        [TestCase(1.25f, 0.25f)]
        [TestCase(-0.25f, 0.75f)]
        [TestCase(1f, 0f)]
        [TestCase(float.NaN, 0.375f)]
        [TestCase(float.PositiveInfinity, 0.375f)]
        public void RestaureUneValeurHorsBornes(float saved, float expected)
        {
            var clock = new GameClock();
            clock.Restore(saved);
            Assert.That(clock.TimeOfDay, Is.EqualTo(expected).Within(0.0001f));
        }

        [Test]
        public void TimeOfDayResteSousUnMalgreLArrondi()
        {
            var clock = new GameClock();
            clock.Restore(-1e-12f);
            Assert.That(clock.TimeOfDay, Is.InRange(0f, 0.99999999f).And.LessThan(1f));
        }

        [Test]
        public void JourPermanentFigeLHeureEtEclaireAMidi()
        {
            var clock = new GameClock(startHour: 23f) { PermanentDay = true };
            clock.Tick(300f);
            Assert.That(clock.LightingTime, Is.EqualTo(0.5f));
            clock.PermanentDay = false;
            Assert.That(clock.LightingTime, Is.EqualTo(23f / 24f).Within(0.0001f));
        }

        [TestCase(-1f)]
        [TestCase(0f)]
        [TestCase(float.NaN)]
        public void IgnoreUnDeltaInvalide(float delta)
        {
            var clock = new GameClock();
            clock.Tick(delta);
            Assert.That(clock.Hour, Is.EqualTo(9f).Within(0.001f));
        }

        [TestCase(0f)]
        [TestCase(-5f)]
        [TestCase(float.NaN)]
        public void RefuseUneDureeDeCycleInvalide(float seconds) =>
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameClock(seconds));
    }
}
