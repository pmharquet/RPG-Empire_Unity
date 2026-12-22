using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.World
{
    public class CollisionMapTests
    {
        private const double Tolerance = 1e-5;

        private static readonly TileRect Bounds = TileRect.FromBounds(0, 0, 20, 20);

        private static CollisionMap MapWith(params TileRect[] walls) =>
            new CollisionMap(Bounds, walls.Select(wall => new RectangleShape(wall)));

        [Test]
        public void Deplacement_SansObstacle_EstComplet()
        {
            MoveResult result = MapWith().Move(TileRect.FromBounds(1, 1, 2, 2), 3, -0.5);

            Assert.That(result.Rect, Is.EqualTo(TileRect.FromBounds(4, 0.5, 5, 1.5)));
            Assert.That(result.BlockedX || result.BlockedL, Is.False);
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void Deplacement_ContreUnMur_GlisseSurLAutreAxe(int direction)
        {
            CollisionMap map = MapWith(TileRect.FromBounds(4, 0, 5, 20), TileRect.FromBounds(0, 0, 1, 20));

            MoveResult result = map.Move(TileRect.FromBounds(2, 10, 3, 11), 2 * direction, 0.5);

            Assert.That(result.BlockedX, Is.True);
            Assert.That(result.BlockedL, Is.False);
            Assert.That(result.DeltaL, Is.EqualTo(0.5));
            Assert.That(result.DeltaX, Is.EqualTo(direction * (1 - CollisionMap.ContactSkin)).Within(Tolerance));
        }

        [Test]
        public void Deplacement_ResoutXAvantL()
        {
            // Coin convexe : en X d'abord, on passe sous le bloc puis on bute en montant.
            CollisionMap map = MapWith(TileRect.FromBounds(3, 3, 6, 6));

            MoveResult result = map.Move(TileRect.FromBounds(1.5, 1.5, 2.5, 2.5), 1, 1);

            Assert.That(result.BlockedX, Is.False);
            Assert.That(result.BlockedL, Is.True);
            Assert.That(result.Rect.MaxL, Is.EqualTo(3 - CollisionMap.ContactSkin).Within(Tolerance));
        }

        [Test]
        public void Deplacement_TresLong_NeTraversePasUnMurFin()
        {
            CollisionMap map = MapWith(TileRect.FromBounds(10, 0, 10.01, 20));

            MoveResult result = map.Move(TileRect.FromBounds(1, 1, 1.5, 1.5), 15, 0);

            Assert.That(result.Rect.MaxX, Is.LessThan(10));
        }

        [Test]
        public void Deplacement_NeSortPasDeLaCarte()
        {
            TileRect rect = MapWith().Move(TileRect.FromBounds(1, 1, 2, 2), -50, 50).Rect;

            Assert.That(rect.MinX, Is.EqualTo(CollisionMap.ContactSkin).Within(Tolerance));
            Assert.That(rect.MaxL, Is.EqualTo(20 - CollisionMap.ContactSkin).Within(Tolerance));
        }

        [Test]
        public void Deplacement_DepuisUnObstacle_AccepteSeulementUneArriveeLibre()
        {
            CollisionMap map = MapWith(TileRect.FromBounds(5, 5, 7, 7));
            var stuck = TileRect.FromBounds(6.5, 5.5, 7.5, 6.5);

            Assert.That(map.Move(stuck, 0.1, 0).DeltaX, Is.EqualTo(0));
            Assert.That(map.Move(stuck, 0.6, 0).DeltaX, Is.EqualTo(0.6));
        }

        [Test]
        public void Deplacement_RepeteAvecPositionEnFloat_NEntreJamaisDansUnMur()
        {
            var walls = new List<CollisionShape>
            {
                new RectangleShape(TileRect.FromBounds(4, 4, 8, 5)),
                new CircleShape(new TilePoint(12, 12), 2.3),
                new EllipseShape(new TilePoint(5, 13), 3, 1.1),
                new ConvexPolygonShape(new[] { new TilePoint(12, 2), new TilePoint(17, 4), new TilePoint(13, 7) }),
            };
            var map = new CollisionMap(Bounds, walls);
            var random = new Random(5);
            float x = 2, l = 2;
            for (int i = 0; i < 20000; i++)
            {
                double angle = random.NextDouble() * 2 * Math.PI;
                double length = random.NextDouble();
                MoveResult result = map.Move(
                    Footprint.Player.At(new TilePoint(x, l)), length * Math.Cos(angle), length * Math.Sin(angle));
                x = (float)(x + result.DeltaX);
                l = (float)(l + result.DeltaL);

                Assert.That(map.IsBlocked(Footprint.Player.At(new TilePoint(x, l))), Is.False, $"pas {i} : ({x} ; {l})");
            }
        }

        [Test]
        public void Index_RequeteEgaleALaRechercheExhaustive_SansDoublon()
        {
            var random = new Random(42);
            CollisionShape[] shapes = Enumerable.Range(0, 200).Select(i =>
            {
                // Certaines formes débordent volontairement des bornes.
                var center = new TilePoint(24 * random.NextDouble() - 2, 24 * random.NextDouble() - 2);
                double a = 0.05 + 2 * random.NextDouble(), b = 0.05 + 2 * random.NextDouble();
                return i % 2 == 0
                    ? new RectangleShape(TileRect.FromCenter(center.X, center.L, 2 * a, 2 * b))
                    : (CollisionShape)new EllipseShape(center, a, b);
            }).ToArray();
            var index = new SpatialIndex(Bounds, shapes, 1.5);

            for (int i = 0; i < 1000; i++)
            {
                TileRect rect = TileRect.FromCenter(
                    26 * random.NextDouble() - 3, 26 * random.NextDouble() - 3, 0.1 + 4 * random.NextDouble(), 0.1 + 4 * random.NextDouble());
                CollisionShape[] expected = shapes.Where(shape => shape.Overlaps(rect)).ToArray();
                var actual = new List<CollisionShape>();
                index.Query(rect, actual);

                Assert.That(actual, Is.EquivalentTo(expected), rect.ToString());
                Assert.That(index.AnyOverlap(rect), Is.EqualTo(expected.Length > 0), rect.ToString());
            }
        }

        [Test]
        public void Constructeur_RetourneLAxeVertical_EtRejetteLesFormesDegenerees()
        {
            var builder = new CollisionMapBuilder(new MapCoordinates(10, 10))
                .AddRectangle(1, 0, 0, 48, 96)
                .AddRectangle(2, 96, 0, 0, 96)
                .AddEllipse(3, 0, 0, 48, 0)
                .AddPolygon(4, 0, 0, new[] { (0.0, 0.0), (48.0, 0.0), (96.0, 0.0) });

            CollisionMap map = builder.Build();

            Assert.That(map.Shapes.Select(shape => shape.Bounds), Is.EqualTo(new[] { TileRect.FromBounds(0, 8, 1, 10) }));
            Assert.That(builder.Rejected.Select(rejected => rejected.Id), Is.EqualTo(new[] { 2, 3, 4 }));
        }

        [Test]
        public void Constructeur_DonneLesMemesFormes_EnTuilesEtEnPixels()
        {
            CollisionShape[] pixels = new CollisionMapBuilder(new MapCoordinates(10, 10))
                .AddRectangle(1, 0, 0, 48, 96)
                .AddEllipse(2, 96, 0, 24, 24)
                .AddEllipse(3, 96, 48, 48, 24)
                .AddPolygon(4, 0, 480, new[] { (0.0, 0.0), (48.0, 0.0), (0.0, -48.0) })
                .Build().Shapes.ToArray();
            var builder = new CollisionMapBuilder(new MapCoordinates(10, 10))
                .AddRectangle(1, TileRect.FromBounds(0, 8, 1, 10))
                .AddEllipse(2, TileRect.FromBounds(2, 9.5, 2.500001, 10))
                .AddEllipse(3, TileRect.FromBounds(2, 8.5, 3, 9))
                .AddPolygon(4, new[] { new TilePoint(0, 0), new TilePoint(1, 0), new TilePoint(0, 1) })
                .AddRectangle(5, TileRect.FromBounds(3, 3, 3, 4))
                .AddEllipse(6, TileRect.FromBounds(3, 3, 4, 3));
            CollisionShape[] tiles = builder.Build().Shapes.ToArray();

            Assert.That(tiles.Select(shape => shape.GetType()), Is.EqualTo(pixels.Select(shape => shape.GetType())));
            Assert.That(tiles.Select(shape => shape.Area), Is.EqualTo(pixels.Select(shape => shape.Area)).Within(1e-5));
            for (int i = 0; i < tiles.Length; i++)
            {
                Assert.That(tiles[i].Bounds.MinX, Is.EqualTo(pixels[i].Bounds.MinX).Within(1e-5));
                Assert.That(tiles[i].Bounds.MinL, Is.EqualTo(pixels[i].Bounds.MinL).Within(1e-5));
            }

            Assert.That(builder.Rejected.Select(rejected => rejected.Id), Is.EqualTo(new[] { 5, 6 }));
        }
    }
}
