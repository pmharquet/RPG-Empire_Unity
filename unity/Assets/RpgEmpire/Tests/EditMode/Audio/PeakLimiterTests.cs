using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.Audio;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace RpgEmpire.Tests.EditMode.Audio
{
    public sealed class PeakLimiterTests
    {
        private const int Rate = 48000;

        [TestCase(1)]
        [TestCase(2)]
        public void AucuneCreteNeDepasseLePlafond(int channels)
        {
            var random = new Random(1);
            var limiter = new PeakLimiter(Rate);
            for (int block = 0; block < 200; block++)
            {
                // Bruit et impulsions jusqu'à cinq fois le maximum, en blocs de taille quelconque.
                float loudness = (float)random.NextDouble() * 5f;
                float[] data = Enumerable.Range(0, random.Next(1, 1500) * channels)
                    .Select(_ => ((float)random.NextDouble() - 0.5f) * 2f * loudness * (random.Next(50) == 0 ? 1f : 0.2f))
                    .ToArray();

                limiter.Process(data, channels);

                Assert.That(data.Max(Math.Abs), Is.LessThanOrEqualTo(PeakLimiter.Ceiling));
            }
        }

        [Test]
        public void SousLePlafondLeSonRessortIntactApresLeRetard()
        {
            float[] source = Sine(0.9f, Rate / 10);
            var limiter = new PeakLimiter(Rate);
            float[] data = (float[])source.Clone();

            limiter.Process(data, 1);

            Assert.That(data.Skip(limiter.Latency), Is.EqualTo(source.Take(source.Length - limiter.Latency)));
        }

        [Test]
        public void LeGainDescendSansSautPuisRevient()
        {
            var limiter = new PeakLimiter(Rate);
            float[] data = Enumerable.Repeat(0.5f, Rate).ToArray();
            data[Rate / 4] = 2f;

            limiter.Process(data, 1);

            float[] around = data.Skip(limiter.Latency).Where((_, i) => i != Rate / 4).ToArray();
            float largestStep = around.Zip(around.Skip(1), (a, b) => Math.Abs(b - a)).Max();
            Assert.That(around.Min(), Is.LessThan(0.3f), "la crête est bien amortie");
            Assert.That(largestStep, Is.LessThan(0.01f), "aucun clic");
            Assert.That(data[Rate - 1], Is.EqualTo(0.5f).Within(0.001f), "retour au plein niveau");
        }

        [Test]
        public void AucuneAllocationEnRegime()
        {
            var limiter = new PeakLimiter(Rate);
            float[] data = Sine(3f, 2048);
            limiter.Process(data, 2);

            Assert.That(() => limiter.Process(data, 2), Is.Not.AllocatingGCMemory());
        }

        private static float[] Sine(float amplitude, int length) =>
            Enumerable.Range(0, length).Select(i => amplitude * (float)Math.Sin(i * 0.05)).ToArray();
    }
}
