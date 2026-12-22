using System;
using NUnit.Framework;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Lighting
{
    public sealed class DayNightCurveTests
    {
        private static readonly DayNightCurve Curve = new DayNightCurve(WorldLighting.Ambient);

        [TestCase(10f)]
        [TestCase(12f)]
        [TestCase(17f)]
        public void LePleinJourEstLEclairageDeReference(float hour)
        {
            var sky = Curve.Evaluate(hour / 24f);
            Assert.That(sky.Ambient.R, Is.EqualTo(WorldLighting.Ambient).Within(1e-5f));
            Assert.That(sky.Ambient.G, Is.EqualTo(WorldLighting.Ambient).Within(1e-5f));
            Assert.That(sky.Ambient.B, Is.EqualTo(WorldLighting.Ambient).Within(1e-5f));
            Assert.That(sky.SunIntensity, Is.EqualTo(WorldLighting.SunIntensity).Within(1e-5f));
        }

        [Test]
        public void LaDirectionDuSoleilEstCelleDeReference()
        {
            var direction = new Vector3(
                DayNightCurve.SunDirectionX, DayNightCurve.SunDirectionY, DayNightCurve.SunDirectionZ).normalized;
            Assert.That(Vector3.Distance(direction, WorldLighting.SunDirection), Is.LessThan(1e-5f));
        }

        [TestCase(-0.1f)]
        [TestCase(1.1f)]
        [TestCase(float.NaN)]
        public void RefuseUnRapportDOmbreHorsBornes(float ratio) =>
            Assert.Throws<ArgumentOutOfRangeException>(() => new DayNightCurve(ratio));

        [Test]
        public void MidiRendLesCouleursDOrigine()
        {
            var light = Curve.Evaluate(0.5f).SurfaceLight;
            Assert.That(light.R, Is.EqualTo(1f).Within(0.001f));
            Assert.That(light.G, Is.EqualTo(1f).Within(0.001f));
            Assert.That(light.B, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void SolsEtMursRecoiventLaMemeLumiere()
        {
            var length = Math.Sqrt(
                DayNightCurve.SunDirectionX * DayNightCurve.SunDirectionX +
                DayNightCurve.SunDirectionY * DayNightCurve.SunDirectionY +
                DayNightCurve.SunDirectionZ * DayNightCurve.SunDirectionZ);
            Assert.That(-DayNightCurve.SunDirectionY / length, Is.EqualTo(DayNightCurve.SurfaceIncidence).Within(0.0001));
            Assert.That(DayNightCurve.SunDirectionZ / length, Is.EqualTo(DayNightCurve.SurfaceIncidence).Within(0.0001));
        }

        [Test]
        public void LaNuitEstBleueSombreMaisLisible()
        {
            var light = Curve.Evaluate(0f).SurfaceLight;
            Assert.That(light.Luminance, Is.InRange(0.14f, 0.35f));
            Assert.That(light.B, Is.GreaterThan(light.R));
        }

        [Test]
        public void ResteLisibleEtSansSautToutAuLongDuCycle()
        {
            const int Steps = 24 * 60;
            var previous = Curve.Evaluate((Steps - 1f) / Steps);
            for (var i = 0; i < Steps; i++)
            {
                var current = Curve.Evaluate(i / (float)Steps);
                Assert.That(current.SurfaceLight.Luminance, Is.InRange(0.14f, 1.001f), "minute " + i);
                Assert.That(current.SurfaceLight.Luminance, Is.EqualTo(previous.SurfaceLight.Luminance).Within(0.01f), "minute " + i);
                Assert.That(current.NightFactor, Is.InRange(0f, 1f), "minute " + i);
                Assert.That(current.NightFactor, Is.EqualTo(previous.NightFactor).Within(0.02f), "minute " + i);
                previous = current;
            }
        }

        [TestCase(12f, 0f)]
        [TestCase(0f, 1f)]
        [TestCase(23f, 1f)]
        public void FacteurDeNuit(float hour, float expected) =>
            Assert.That(Curve.Evaluate(hour / 24f).NightFactor, Is.EqualTo(expected).Within(0.0001f));

        [Test]
        public void AccepteUnMomentHorsBornes() =>
            Assert.That(Curve.Evaluate(-0.5f).SunIntensity, Is.EqualTo(Curve.Evaluate(0.5f).SunIntensity));

        [Test]
        public void HorlogeArreteeLaLumiereNeBougePlus()
        {
            var clock = new GameClock(startHour: 19f);
            var before = Curve.Evaluate(clock);
            clock.Tick(0f);
            Assert.That(Curve.Evaluate(clock), Is.EqualTo(before));
            clock.Tick(30f);
            Assert.That(Curve.Evaluate(clock), Is.Not.EqualTo(before));
        }

        [Test]
        public void HeureRestaureeLaLumiereSuitToutDeSuite()
        {
            var clock = new GameClock(startHour: 12f);
            clock.Restore(0f);
            Assert.That(Curve.Evaluate(clock), Is.EqualTo(Curve.Evaluate(0f)));
            Assert.That(Curve.Evaluate(clock).NightFactor, Is.EqualTo(1f));
        }

        [Test]
        public void JourPermanentEtAbsenceDHorlogeDonnentMidi()
        {
            var clock = new GameClock(startHour: 23f) { PermanentDay = true };
            Assert.That(Curve.Evaluate(clock), Is.EqualTo(Curve.Evaluate(0.5f)));
            Assert.That(Curve.Evaluate(null), Is.EqualTo(Curve.Evaluate(0.5f)));
        }
    }
}
