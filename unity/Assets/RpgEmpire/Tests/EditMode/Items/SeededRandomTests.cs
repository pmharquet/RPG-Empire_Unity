using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Tests.EditMode.Items
{
    public sealed class SeededRandomTests
    {
        [Test]
        public void SameSeedGivesSameSequence()
        {
            var a = new SeededRandom(42);
            var b = new SeededRandom(42);

            for (var i = 0; i < 100; i++)
            {
                Assert.That(a.NextDouble(), Is.EqualTo(b.NextDouble()));
                Assert.That(a.Next(-50, 50), Is.EqualTo(b.Next(-50, 50)));
            }
        }

        [Test]
        public void NeighbouringSeedsDiverge()
        {
            var values = Enumerable.Range(-50, 100).Select(seed => new SeededRandom(seed).NextDouble()).ToList();

            Assert.That(values.Distinct().Count(), Is.EqualTo(100));
        }

        [Test]
        public void NextDoubleStaysInRangeAndIsBalanced()
        {
            var random = new SeededRandom(0);
            var values = Enumerable.Range(0, 20000).Select(_ => random.NextDouble()).ToList();

            Assert.That(values.Min(), Is.GreaterThanOrEqualTo(0.0));
            Assert.That(values.Max(), Is.LessThan(1.0));
            Assert.That(values.Count(v => v < 0.5) / 20000.0, Is.EqualTo(0.5).Within(0.02));
        }

        [Test]
        public void NextReachesEveryValueButNeverTheUpperBound()
        {
            var random = new SeededRandom(7);
            var values = Enumerable.Range(0, 2000).Select(_ => random.Next(-2, 3)).Distinct().OrderBy(v => v);

            Assert.That(values, Is.EqualTo(new[] { -2, -1, 0, 1, 2 }));
        }

        [Test]
        public void NextSupportsTheFullIntRange()
        {
            var random = new SeededRandom(7);
            var values = Enumerable.Range(0, 1000).Select(_ => random.Next(int.MinValue, int.MaxValue)).ToList();

            Assert.That(values.Min(), Is.LessThan(-1000000000));
            Assert.That(values.Max(), Is.GreaterThan(1000000000));
        }

        [TestCase(3, 3)]
        [TestCase(3, 2)]
        public void NextRejectsAnEmptyRange(int min, int max)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SeededRandom(1).Next(min, max));
        }
    }
}
