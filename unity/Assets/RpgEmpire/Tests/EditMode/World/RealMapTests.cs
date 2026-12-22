using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.World
{
    /// <summary>Vérifications sur la vraie carte, assets/rpg-map.tmx (MAP-06 à MAP-11, BUG-19, BUG-25).</summary>
    public class RealMapTests
    {
        private static readonly int[] ConcaveIds = { 127, 129, 156, 162, 763, 1923, 2651 };

        private static TmxTestMap Map => TmxTestMap.Instance;

        private static TilePoint FromPixels(double x, double y) =>
            new TilePoint(MapCoordinates.ToTiles(x), MapCoordinates.ToTiles(y));

        [Test]
        public void Calque_ContientLesObjetsInventories()
        {
            Assert.That(Map.CollisionObjects.Count(o => o.Kind == "rectangle"), Is.EqualTo(1791));
            Assert.That(Map.CollisionObjects.Count(o => o.Kind == "ellipse"), Is.EqualTo(470));
            Assert.That(Map.CollisionObjects.Count(o => o.Kind == "polygon"), Is.EqualTo(73));
            Assert.That(Map.CollisionObjects.Count, Is.EqualTo(2334));
            Assert.That(Map.Coordinates.Bounds, Is.EqualTo(TileRect.FromBounds(0, 0, 200, 200)));
        }

        [Test]
        public void Construction_NeRejetteQueLeRectangle1649()
        {
            Assert.That(Map.Builder.Rejected.Select(rejected => rejected.Id), Is.EqualTo(new[] { 1649 }));
        }

        [Test]
        public void Ellipses_NonRondesGardentLeursDeuxRayons()
        {
            Assert.That(Map.Collisions.Shapes.OfType<CircleShape>().Count(), Is.EqualTo(441));
            Assert.That(Map.Collisions.Shapes.OfType<EllipseShape>().Count(), Is.EqualTo(29));
        }

        [Test]
        public void Polygones_SeulsLesSeptConcavesSontDecoupes_SansPerteDeSurface()
        {
            var split = new List<int>();
            foreach (TmxObject item in Map.CollisionObjects.Where(o => o.Kind == "polygon"))
            {
                TilePoint[] outline = Map.Outline(item);
                Assert.That(PolygonGeometry.TryDecompose(outline, out IReadOnlyList<ConvexPolygonShape> parts), Is.True, $"objet {item.Id}");
                Assert.That(
                    parts.Sum(part => part.Area),
                    Is.EqualTo(Math.Abs(PolygonGeometry.SignedArea(outline))).Within(1e-6),
                    $"objet {item.Id}");
                if (parts.Count > 1)
                {
                    split.Add(item.Id);
                }
            }

            Assert.That(split, Is.EquivalentTo(ConcaveIds));
        }

        [Test]
        public void Rectangles_FusionnesSansChangerLaSurface()
        {
            List<TileRect> source = Map.CollisionObjects
                .Where(o => o.Kind == "rectangle" && o.Width > 0 && o.Height > 0)
                .Select(o => Map.Coordinates.FromTiled(o.X, o.Y, o.Width, o.Height))
                .ToList();

            IReadOnlyList<TileRect> merged = RectangleMerger.Merge(source);

            TestContext.WriteLine($"{source.Count} rectangles -> {merged.Count}");
            Assert.That(merged.Count, Is.LessThan(source.Count));
            Assert.That(UnionArea(merged), Is.EqualTo(UnionArea(source)).Within(1e-6));
            Assert.That(UnionArea(merged.Concat(source).ToList()), Is.EqualTo(UnionArea(source)).Within(1e-6), "même région");
        }

        [Test]
        public void CarteConstruite_EquivautAuxObjetsBruts()
        {
            var random = new Random(2024);
            for (int i = 0; i < 20000; i++)
            {
                var point = new TilePoint(200 * random.NextDouble(), 200 * random.NextDouble());
                bool expected = Map.CollisionObjects.Any(item => RawContains(item, point));
                bool actual = Map.Collisions.IsBlocked(TileRect.FromCenter(point.X, point.L, 1e-6, 1e-6));

                Assert.That(actual, Is.EqualTo(expected), point.ToString());
            }
        }

        [Test]
        public void ToutesLesFormes_SontExtrudables()
        {
            foreach (CollisionShape shape in Map.Collisions.Shapes)
            {
                ExtrudedPrimitive primitive = shape.Extrude(1);
                Assert.That(primitive.Footprint, Is.EqualTo(shape.Bounds));
                Assert.That(primitive.Kind == ExtrudedPrimitiveKind.ConvexPrism, Is.EqualTo(primitive.Outline.Count >= 3));
            }
        }

        [Test]
        public void Apparition_EstLibre()
        {
            Assert.That(Map.Collisions.IsBlocked(Footprint.Player.At(FromPixels(8300, 2530 - 24))), Is.False);
        }

        // JOU-04 : pour une position Java (x, y), la hitbox va de x-15 à x+15 et de y-24 à y-4.
        [Test]
        public void EmpreinteDuJoueur_PoseeAuxPieds_EstLaHitboxJava()
        {
            TileRect rect = Footprint.Player.At(FromPixels(8300, 2530 - 24));
            TilePoint min = FromPixels(8300 - 15, 2530 - 24);
            TilePoint max = FromPixels(8300 + 15, 2530 - 4);

            Assert.That(rect.MinX, Is.EqualTo(min.X).Within(1e-9));
            Assert.That(rect.MinL, Is.EqualTo(min.L).Within(1e-9));
            Assert.That(rect.MaxX, Is.EqualTo(max.X).Within(1e-9));
            Assert.That(rect.MaxL, Is.EqualTo(max.L).Within(1e-9));
        }

        [Test]
        public void Zones_OrdreEtNoms()
        {
            Assert.That(Map.Zones.Zones.Select(zone => zone.Name), Is.EqualTo(new[]
            {
                "Ville", "Champs", "Forêt Sanglante", "Forêt Interdite", "Port", "Cimetière", "Montagne Ardente",
                "Île", "Village", "Forêt", "Plaine", "Petite Île", "Champs",
            }));
        }

        [TestCase(8300, 2530, "Port")]
        [TestCase(8520, 3240, "Port")]
        [TestCase(1265, 1831, "Ville")]
        [TestCase(900, 580, "Ville")]
        [TestCase(5300, 4600, "Village")]
        [TestCase(5700, 4250, "Village")]
        [TestCase(5350, 2400, "Champs")]
        [TestCase(6350, 3000, "Plaine")]
        public void Zones_PointsConnus(double x, double y, string expected)
        {
            Assert.That(Map.Zones.FindAt(FromPixels(x, y))?.Name, Is.EqualTo(expected));
        }

        [Test]
        public void Zones_RepartitionDesMonstresDeLInventaire()
        {
            Dictionary<string, string> types = Map.Mobs
                .GroupBy(mob => Map.Zones.FindAt(Map.Coordinates.FromTiled(mob.X, mob.Y))?.Name ?? "aucune")
                .ToDictionary(zone => zone.Key, zone => string.Join(", ", zone
                    .GroupBy(mob => mob.Name)
                    .OrderBy(type => type.Key, StringComparer.Ordinal)
                    .Select(type => $"{type.Count()} {type.Key}")));

            Assert.That(types, Is.EquivalentTo(new Dictionary<string, string>
            {
                ["Forêt"] = "14 goblin, 6 ogre, 1 orc, 24 rabbit, 1 rabbit-horned",
                ["Forêt Sanglante"] = "1 goblin, 4 ogre, 7 orc, 7 rabbit, 1 rabbit-horned",
                ["Montagne Ardente"] = "5 goblin, 21 ogre, 2 orc",
                ["Forêt Interdite"] = "4 lucas, 3 rabbit, 3 rabbit-horned",
                ["Plaine"] = "7 goblin, 12 rabbit",
                ["Champs"] = "14 rabbit",
                ["Petite Île"] = "3 goblin, 2 rabbit",
                ["Village"] = "1 rabbit",
            }));
        }

        [Test]
        public void Zones_HorsDeTouteZone()
        {
            Assert.That(Map.Zones.FindAt(new TilePoint(-1, 100)), Is.Null);
        }

        private static bool RawContains(TmxObject item, TilePoint point)
        {
            if (item.Kind == "polygon")
            {
                return PolygonGeometry.Contains(Map.Outline(item), point);
            }

            double x = point.X * 48 - item.X;
            double y = 9600 - point.L * 48 - item.Y;
            if (item.Kind == "ellipse")
            {
                x = (x - item.Width / 2) / (item.Width / 2);
                y = (y - item.Height / 2) / (item.Height / 2);
                return x * x + y * y < 1;
            }

            return x > 0 && x < item.Width && y > 0 && y < item.Height;
        }

        /// <summary>Surface de l'union par balayage de bandes verticales, sans réutiliser le code testé.</summary>
        private static double UnionArea(IReadOnlyList<TileRect> rectangles)
        {
            double[] edges = rectangles.SelectMany(r => new[] { r.MinX, r.MaxX }).Distinct().OrderBy(x => x).ToArray();
            TileRect[] byL = rectangles.OrderBy(r => r.MinL).ToArray();
            double area = 0;
            for (int i = 0; i + 1 < edges.Length; i++)
            {
                double covered = 0;
                double top = double.NegativeInfinity;
                foreach (TileRect rect in byL)
                {
                    if (rect.MinX <= edges[i] && rect.MaxX >= edges[i + 1] && rect.MaxL > top)
                    {
                        covered += rect.MaxL - Math.Max(top, rect.MinL);
                        top = rect.MaxL;
                    }
                }

                area += covered * (edges[i + 1] - edges[i]);
            }

            return area;
        }
    }
}
