using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.World
{
    public class RectangleMergerTests
    {
        [Test]
        public void Fusion_RectanglesMitoyensEtInclus()
        {
            IReadOnlyList<TileRect> merged = RectangleMerger.Merge(new[]
            {
                TileRect.FromBounds(0, 0, 1, 1), TileRect.FromBounds(1, 0, 2, 1), TileRect.FromBounds(0, 1, 2, 2),
                TileRect.FromBounds(0.5, 0.5, 1.5, 1.5), TileRect.FromBounds(0, 0, 1, 1),
            });

            Assert.That(merged, Is.EqualTo(new[] { TileRect.FromBounds(0, 0, 2, 2) }));
        }

        [Test]
        public void Fusion_LaisseSeparesLesRectanglesEcartesOuDecales()
        {
            TileRect[] rectangles =
            {
                TileRect.FromBounds(0, 0, 1, 1), TileRect.FromBounds(1.0001, 0, 2, 1), TileRect.FromBounds(5, 0, 6, 1), TileRect.FromBounds(6, 0, 7, 1.5),
            };

            Assert.That(RectangleMerger.Merge(rectangles), Is.EquivalentTo(rectangles));
        }

        [Test]
        public void Fusion_TiragesAleatoires_ConserventLaSurfaceCouverte()
        {
            var random = new Random(7);
            for (int run = 0; run < 100; run++)
            {
                var rectangles = new List<TileRect>();
                for (int i = 0; i < 30; i++)
                {
                    int x = random.Next(10), l = random.Next(10), w = 1 + random.Next(2), d = 1 + random.Next(2);
                    rectangles.Add(TileRect.FromBounds(x, l, x + w, l + d));
                }

                Assert.That(Cover(RectangleMerger.Merge(rectangles)), Is.EqualTo(Cover(rectangles)), $"tirage {run}");
            }
        }

        [Test]
        public void Fusion_ListeVide()
        {
            Assert.That(RectangleMerger.Merge(Enumerable.Empty<TileRect>()), Is.Empty);
        }

        [Test]
        public void Fusion_VraieCarte_MemeListeQueLaComparaisonComplete()
        {
            TmxTestMap map = TmxTestMap.Instance;
            List<TileRect> rectangles = map.CollisionObjects
                .Where(o => o.Kind == "rectangle" && o.Width > 0 && o.Height > 0)
                .Select(o => map.Coordinates.FromTiled(o.X, o.Y, o.Width, o.Height))
                .ToList();

            Assert.That(rectangles, Has.Count.GreaterThan(1000));
            Assert.That(RectangleMerger.Merge(rectangles), Is.EqualTo(ReferenceMerger.Merge(rectangles)));
        }

        // Bords entiers pour multiplier les inclusions et les soudures, bords quelconques pour les cas voisins.
        [Test]
        public void Fusion_CartesAuHasard_MemeListeQueLaComparaisonComplete(
            [Values(3, 12, 200, 100000)] int side, [Values(1d, 0.25, 0d)] double step)
        {
            var random = new Random(side);
            for (int run = 0; run < 60; run++)
            {
                double originX = random.Next(-side, side), originL = random.Next(-side, side);
                List<TileRect> rectangles = Enumerable.Range(0, random.Next(1, 250)).Select(i =>
                {
                    double size = random.Next(10) == 0 ? side : Math.Min(side, 6);
                    double x = originX + Draw(side), l = originL + Draw(side);
                    return TileRect.FromBounds(x, l, x + Draw(size), l + Draw(size));
                }).ToList();

                Assert.That(
                    RectangleMerger.Merge(rectangles), Is.EqualTo(ReferenceMerger.Merge(rectangles)), $"tirage {run}");
            }

            double Draw(double maximum) => step > 0d
                ? Math.Round(random.NextDouble() * maximum / step) * step
                : random.NextDouble() * maximum;
        }

        private static bool[] Cover(IReadOnlyList<TileRect> rectangles) => Enumerable.Range(0, 144)
            .Select(i => rectangles.Any(r => r.Contains(new TilePoint(i % 12 + 0.5, i / 12 + 0.5))))
            .ToArray();

        /// <summary>Première version, qui compare chaque rectangle à tous les autres : lente, mais sans index.</summary>
        private static class ReferenceMerger
        {
            public static List<TileRect> Merge(IEnumerable<TileRect> rectangles)
            {
                List<TileRect> current = rectangles.ToList();
                int before;
                do
                {
                    before = current.Count;
                    current = RemoveContained(current);
                    current = JoinAlongX(current);
                    current = JoinAlongL(current);
                }
                while (current.Count < before);

                return current;
            }

            private static List<TileRect> RemoveContained(List<TileRect> rectangles)
            {
                var kept = new List<TileRect>();
                foreach (TileRect candidate in rectangles.OrderByDescending(r => r.Area))
                {
                    if (!kept.Exists(other =>
                        other.MinX <= candidate.MinX && other.MaxX >= candidate.MaxX
                        && other.MinL <= candidate.MinL && other.MaxL >= candidate.MaxL))
                    {
                        kept.Add(candidate);
                    }
                }

                return kept;
            }

            private static List<TileRect> JoinAlongX(List<TileRect> rectangles) => rectangles
                .GroupBy(r => (r.MinL, r.MaxL))
                .SelectMany(band => Join(band.OrderBy(r => r.MinX), (a, b) => b.MinX <= a.MaxX))
                .ToList();

            private static List<TileRect> JoinAlongL(List<TileRect> rectangles) => rectangles
                .GroupBy(r => (r.MinX, r.MaxX))
                .SelectMany(band => Join(band.OrderBy(r => r.MinL), (a, b) => b.MinL <= a.MaxL))
                .ToList();

            private static List<TileRect> Join(IEnumerable<TileRect> band, Func<TileRect, TileRect, bool> touches)
            {
                var joined = new List<TileRect>();
                foreach (TileRect next in band)
                {
                    int last = joined.Count - 1;
                    if (last >= 0 && touches(joined[last], next))
                    {
                        TileRect previous = joined[last];
                        joined[last] = TileRect.FromBounds(
                            Math.Min(previous.MinX, next.MinX), Math.Min(previous.MinL, next.MinL),
                            Math.Max(previous.MaxX, next.MaxX), Math.Max(previous.MaxL, next.MaxL));
                    }
                    else
                    {
                        joined.Add(next);
                    }
                }

                return joined;
            }
        }
    }
}
