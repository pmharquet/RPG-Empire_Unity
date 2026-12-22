using System;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Diagnostics.Performance;

namespace RpgEmpire.Tests.EditMode.Diagnostics
{
    public sealed class SweepPathTests
    {
        /// <summary>
        /// Avec le nombre d'images du budget, chaque tuile est à l'écran au moins une fois. La caméra saute les coins
        /// exacts du trajet : une tuile d'angle peut n'être visible qu'en partie, ce qui suffit à la faire dessiner.
        /// </summary>
        [TestCase(200, 200, 20f, 11.25f)]
        [TestCase(30, 40, 20f, 11.25f)]
        [TestCase(10, 5, 20f, 11.25f)]
        public void Path_ShowsEveryTile(int width, int height, float viewWidth, float viewHeight)
        {
            int frames = PerformanceBudget.Default.MeasuredFrames;
            var path = new SweepPath(width, height, viewWidth, viewHeight);
            var seen = new bool[width, height];
            for (int frame = 0; frame < frames; frame++)
            {
                MapPosition center = path.At(frame / (frames - 1d));
                float right = Math.Min(width, center.X + (viewWidth / 2f));
                float top = Math.Min(height, center.Row + (viewHeight / 2f));
                for (int x = Math.Max(0, (int)(center.X - (viewWidth / 2f))); x < right; x++)
                {
                    for (int row = Math.Max(0, (int)(center.Row - (viewHeight / 2f))); row < top; row++)
                    {
                        seen[x, row] = true;
                    }
                }
            }

            int missing = 0;
            foreach (bool tile in seen)
            {
                missing += tile ? 0 : 1;
            }

            Assert.That(missing, Is.Zero, "tuiles jamais affichées");
        }

        [Test]
        public void Path_IsContinuousAndStaysInsideTheMap()
        {
            const int Steps = 5000;
            var path = new SweepPath(200f, 200f, 20f, 11.25f);
            double largestStep = path.Length / Steps * 1.01;
            MapPosition previous = path.At(0d);
            for (int step = 1; step <= Steps; step++)
            {
                MapPosition next = path.At((double)step / Steps);
                Assert.That(previous.DistanceTo(next), Is.LessThanOrEqualTo(largestStep));
                Assert.That(next.X, Is.InRange(9.999f, 190.001f));
                Assert.That(next.Row, Is.InRange(5.624f, 194.376f));
                previous = next;
            }
        }

        [Test]
        public void SmallMap_IsCentered()
        {
            Assert.That(new SweepPath(10f, 5f, 20f, 11.25f).At(0.7), Is.EqualTo(new MapPosition(5f, 2.5f)));
        }
    }
}
