using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.World
{
    public class PolygonGeometryTests
    {
        private static TilePoint P(double x, double l) => new TilePoint(x, l);

        private static readonly TilePoint[] LShape = { P(0, 0), P(3, 0), P(3, 1), P(1, 1), P(1, 3), P(0, 3) };

        [Test]
        public void Decomposition_PolygoneEnL_CouvreExactementLaForme()
        {
            Assert.That(PolygonGeometry.TryDecompose(LShape, out IReadOnlyList<ConvexPolygonShape> parts), Is.True);

            Assert.That(parts.Count, Is.EqualTo(2));
            Assert.That(parts.Sum(part => part.Area), Is.EqualTo(5).Within(1e-9));
            Assert.That(parts.Any(part => part.Overlaps(TileRect.FromBounds(1.1, 1.1, 2.9, 2.9))), Is.False, "le creux reste libre");
            Assert.That(parts.Any(part => part.Overlaps(TileRect.FromBounds(0.2, 2, 0.4, 2.5))), Is.True);
        }

        [Test]
        public void Decomposition_PolygoneConvexe_ResteEntier()
        {
            TilePoint[] square = { P(0, 0), P(0, 1), P(0, 2), P(2, 2), P(2, 0), P(0, 0) };

            Assert.That(PolygonGeometry.TryDecompose(square, out IReadOnlyList<ConvexPolygonShape> parts), Is.True);

            Assert.That(parts.Count, Is.EqualTo(1));
            Assert.That(parts[0].Vertices.Count, Is.EqualTo(4), "point de fermeture et point aligné retirés");
        }

        [Test]
        public void Decomposition_ContoursInvalides_Refuses()
        {
            TilePoint[] bowTie = { P(0, 0), P(3, 2), P(3, 0), P(0, 1) };
            TilePoint[] pentagram = Enumerable.Range(0, 5)
                .Select(i => P(Math.Cos(i * 4 * Math.PI / 5), Math.Sin(i * 4 * Math.PI / 5))).ToArray();

            Assert.That(PolygonGeometry.TryDecompose(bowTie, out _), Is.False);
            Assert.That(PolygonGeometry.TryDecompose(pentagram, out _), Is.False);
            Assert.That(PolygonGeometry.TryDecompose(new[] { P(0, 0), P(1, 0), P(2, 0) }, out _), Is.False);
            Assert.That(PolygonGeometry.TryDecompose(new[] { P(0, 0), P(1, 0) }, out _), Is.False);
            Assert.That(PolygonGeometry.TryDecompose(Array.Empty<TilePoint>(), out _), Is.False);
        }

        [Test]
        public void Decomposition_PolygonesEtoilesAleatoires_ConserventSurfaceEtAppartenance()
        {
            var random = new Random(99);
            for (int run = 0; run < 200; run++)
            {
                int count = 5 + random.Next(20);
                TilePoint[] star = Enumerable.Range(0, count).Select(i =>
                {
                    double angle = 2 * Math.PI * i / count;
                    double radius = 0.5 + 2 * random.NextDouble();
                    return P(radius * Math.Cos(angle), radius * Math.Sin(angle));
                }).ToArray();

                Assert.That(PolygonGeometry.TryDecompose(star, out IReadOnlyList<ConvexPolygonShape> parts), Is.True, $"tirage {run}");
                Assert.That(parts.Sum(part => part.Area), Is.EqualTo(PolygonGeometry.SignedArea(star)).Within(1e-6));
                for (int i = 0; i < 100; i++)
                {
                    TilePoint point = P(5 * random.NextDouble() - 2.5, 5 * random.NextDouble() - 2.5);
                    Assert.That(
                        parts.Any(part => part.Contains(point)), Is.EqualTo(PolygonGeometry.Contains(star, point)), $"tirage {run}, {point}");
                }
            }
        }

        [Test]
        public void Appartenance_FrontiereCommune_UnSeulProprietaire()
        {
            TilePoint[] left = { P(0, 0), P(1, 0), P(1, 1), P(0, 1) };
            TilePoint[] right = { P(1, 0), P(2, 0), P(2, 1), P(1, 1) };

            Assert.That(PolygonGeometry.Contains(left, P(1, 0.5)) ^ PolygonGeometry.Contains(right, P(1, 0.5)), Is.True);
        }

        [Test]
        public void Appartenance_AllerRetourDansLeContour_SansEffet()
        {
            TilePoint[] spiked = { P(0, 0), P(4, 0), P(4, 4), P(2, 4), P(1, 2), P(2, 4), P(0, 4) };

            Assert.That(PolygonGeometry.Contains(spiked, P(0.5, 2)), Is.True);
            Assert.That(PolygonGeometry.Contains(spiked, P(3, 2)), Is.True);
            Assert.That(PolygonGeometry.Contains(spiked, P(5, 2)), Is.False);
        }
    }
}
