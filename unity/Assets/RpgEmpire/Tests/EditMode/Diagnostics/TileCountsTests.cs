using System;
using NUnit.Framework;
using RpgEmpire.Runtime.Diagnostics.Performance;

namespace RpgEmpire.Tests.EditMode.Diagnostics
{
    public sealed class TileCountsTests
    {
        [Test]
        public void CountIn_MatchesADirectCount()
        {
            var random = new Random(7);
            var items = new (float X, float Row, double Amount)[200];
            for (int i = 0; i < items.Length; i++)
            {
                items[i] = ((float)random.NextDouble() * 30f, (float)random.NextDouble() * 20f, random.Next(1, 5));
            }

            var counts = new TileCounts(30, 20, items);
            for (int x = -3; x < 33; x++)
            {
                for (int row = -3; row < 23; row++)
                {
                    // Vue de 5 × 3 tuiles, calée sur la grille.
                    double expected = 0d;
                    foreach ((float itemX, float itemRow, double amount) in items)
                    {
                        expected += itemX >= x && itemX < x + 5 && itemRow >= row && itemRow < row + 3 ? amount : 0d;
                    }

                    Assert.That(counts.CountIn(x + 2.5f, row + 1.5f, 5f, 3f), Is.EqualTo(expected), $"({x} ; {row})");
                }
            }
        }

        [TestCase(10.5f, 1f, 1d)]
        [TestCase(11.4f, 1f, 1d, Description = "la tuile dépasse encore dans la vue")]
        [TestCase(11.5f, 1f, 0d)]
        public void CountIn_CountsTilesPartlyInView(float centerX, float width, double expected)
        {
            var counts = new TileCounts(20, 20, new[] { (10.9f, 5.5f, 1d) });

            Assert.That(counts.CountIn(centerX, 5.5f, width, 1f), Is.EqualTo(expected));
        }

        [Test]
        public void ItemsOutsideTheMap_AreIgnored()
        {
            var counts = new TileCounts(2, 2, new[] { (-0.1f, 0f, 1d), (2f, 0f, 1d), (0f, 2f, 1d), (1f, 1f, 1d) });

            Assert.That(counts.CountIn(1f, 1f, 50f, 50f), Is.EqualTo(1d));
        }
    }
}
