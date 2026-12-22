using System;
using NUnit.Framework;
using RpgEmpire.Domain.Lighting;

namespace RpgEmpire.Tests.EditMode.Lighting
{
    public sealed class FlickerTests
    {
        [Test]
        public void EstDeterministe() =>
            Assert.That(Flicker.Evaluate(12.34, 7, 0.3f, 6f), Is.EqualTo(Flicker.Evaluate(12.34, 7, 0.3f, 6f)));

        [Test]
        public void ResteDansLesBornesContinuEtVivant()
        {
            var min = 1f;
            var max = 0f;
            var previous = Flicker.Evaluate(0, 42, 0.25f, 6f);
            for (var i = 1; i < 60 * 60; i++)
            {
                var value = Flicker.Evaluate(i / 60.0, 42, 0.25f, 6f);
                Assert.That(value, Is.InRange(0.75f, 1f));
                Assert.That(Math.Abs(value - previous), Is.LessThan(0.08f));
                min = Math.Min(min, value);
                max = Math.Max(max, value);
                previous = value;
            }

            Assert.That(max - min, Is.GreaterThan(0.12f));
        }

        [Test]
        public void DeuxGrainesVacillentDifferemment() =>
            Assert.That(Flicker.Evaluate(3.3, 1, 0.5f, 6f), Is.Not.EqualTo(Flicker.Evaluate(3.3, 2, 0.5f, 6f)));

        [Test]
        public void SansAmplitudeResteFixe() => Assert.That(Flicker.Evaluate(5, 1, 0f, 6f), Is.EqualTo(1f));

        [Test]
        public void LaGraineEstStable() => Assert.That(Flicker.SeedFrom("a"), Is.EqualTo(unchecked((int)0xE40C292Cu)));
    }
}
