using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.World
{
    public class ShapeTests
    {
        private static TilePoint P(double x, double l) => new TilePoint(x, l);

        [Test]
        public void Rectangle_ContactSimple_NeChevauchePas()
        {
            var shape = new RectangleShape(TileRect.FromBounds(1, 1, 2, 3));

            Assert.That(shape.Overlaps(TileRect.FromBounds(2, 1, 3, 3)), Is.False);
            Assert.That(shape.Overlaps(TileRect.FromBounds(0, 3, 3, 4)), Is.False);
            Assert.That(shape.Overlaps(TileRect.FromBounds(1.999, 2.999, 3, 4)), Is.True);
        }

        [Test]
        public void TileRect_BornesInverseesOuNaN_Refusees()
        {
            Assert.That(() => TileRect.FromBounds(1, 0, 0, 1), Throws.ArgumentException);
            Assert.That(() => TileRect.FromBounds(0, 0, double.NaN, 1), Throws.ArgumentException);
        }

        [Test]
        public void Cercle_CoinDeLaBoiteEnglobante_EstLibre()
        {
            var circle = new CircleShape(P(0, 0), 1);

            Assert.That(circle.Overlaps(TileRect.FromBounds(0.75, 0.75, 2, 2)), Is.False);
            Assert.That(circle.Overlaps(TileRect.FromBounds(0.7, 0.7, 2, 2)), Is.True);
            Assert.That(circle.Overlaps(TileRect.FromBounds(1, -1, 2, 1)), Is.False, "contact");
            Assert.That(circle.Overlaps(TileRect.FromBounds(-0.1, -0.1, 0.1, 0.1)), Is.True, "rectangle inclus");
            Assert.That(circle.Overlaps(TileRect.FromBounds(-5, -5, 5, 5)), Is.True, "cercle inclus");
        }

        // BUG-19 : le jeu Java remplaçait l'ellipse par un cercle de rayon min(l, h) / 2.
        [Test]
        public void Ellipse_EstExacte_EtNonUnCercle()
        {
            var ellipse = new EllipseShape(P(0, 0), 3, 1);

            Assert.That(ellipse.Overlaps(TileRect.FromBounds(2.5, -0.1, 4, 0.1)), Is.True, "hors du petit cercle, dans l'ellipse");
            Assert.That(ellipse.Overlaps(TileRect.FromBounds(2.5, 0.7, 4, 1)), Is.False, "dans la boîte englobante, hors de l'ellipse");
            Assert.That(ellipse.Overlaps(TileRect.FromBounds(0, 1, 1, 2)), Is.False, "contact");
        }

        [Test]
        public void Ellipse_ConcordeAvecUnEchantillonnageDense()
        {
            var ellipse = new EllipseShape(P(5, 5), 2.3, 0.8);
            var random = new Random(1234);
            for (int i = 0; i < 2000; i++)
            {
                TileRect rect = TileRect.FromCenter(
                    2 + 6 * random.NextDouble(), 3 + 4 * random.NextDouble(), 0.1 + random.NextDouble(), 0.1 + random.NextDouble());
                bool sampled = false;
                for (int a = 0; a <= 60 && !sampled; a++)
                {
                    for (int b = 0; b <= 60 && !sampled; b++)
                    {
                        sampled = ellipse.Contains(P(rect.MinX + rect.Width * a / 60, rect.MinL + rect.Depth * b / 60));
                    }
                }

                if (sampled)
                {
                    Assert.That(ellipse.Overlaps(rect), Is.True, rect.ToString());
                }
                else
                {
                    // L'échantillonnage peut manquer un effleurement : on retire un pas de grille.
                    TileRect inner = TileRect.FromCenter(
                        rect.Center.X, rect.Center.L, rect.Width * 0.96, rect.Depth * 0.96);
                    Assert.That(ellipse.Overlaps(inner), Is.False, rect.ToString());
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Triangle_HypotenuseRespectee_DansLesDeuxSens(bool reversed)
        {
            TilePoint[] points = { P(0, 0), P(2, 0), P(0, 2) };
            var triangle = new ConvexPolygonShape(reversed ? points.Reverse().ToArray() : points);

            Assert.That(triangle.Area, Is.EqualTo(2).Within(1e-9));
            Assert.That(triangle.Overlaps(TileRect.FromBounds(1, 1, 2, 2)), Is.False, "touche l'hypoténuse");
            Assert.That(triangle.Overlaps(TileRect.FromBounds(0.99, 0.99, 2, 2)), Is.True);
            Assert.That(triangle.Overlaps(TileRect.FromBounds(-1, -1, 0, 3)), Is.False, "contact");
            Assert.That(triangle.Contains(P(0.5, 0.5)), Is.True);
            Assert.That(triangle.Contains(P(1.5, 1.5)), Is.False);
        }

        [Test]
        public void FormesSansSurface_Refusees()
        {
            Assert.That(() => new RectangleShape(TileRect.FromBounds(0, 0, 0, 2)), Throws.ArgumentException);
            Assert.That(() => new CircleShape(P(0, 0), 0), Throws.ArgumentException);
            Assert.That(() => new EllipseShape(P(0, 0), 1, 0), Throws.ArgumentException);
            Assert.That(() => new ConvexPolygonShape(new[] { P(0, 0), P(1, 1), P(2, 2) }), Throws.ArgumentException);
            Assert.That(
                () => new ConvexPolygonShape(new[] { P(0, 0), P(4, 0), P(4, 4), P(2, 1), P(0, 4) }), Throws.ArgumentException, "concave");
        }

        [Test]
        public void Extrusion_DonneBoiteCylindreEtPrisme()
        {
            ExtrudedPrimitive box = new RectangleShape(TileRect.FromBounds(1, 2, 4, 3)).Extrude(2, 0.5);
            Assert.That(box.Kind, Is.EqualTo(ExtrudedPrimitiveKind.Box));
            Assert.That(box.Footprint, Is.EqualTo(TileRect.FromBounds(1, 2, 4, 3)));
            Assert.That(box.BaseHeight, Is.EqualTo(0.5));
            Assert.That(box.Height, Is.EqualTo(2));

            ExtrudedPrimitive cylinder = new CircleShape(P(3, 4), 0.5).Extrude(1);
            Assert.That(cylinder.Kind, Is.EqualTo(ExtrudedPrimitiveKind.Cylinder));
            Assert.That(cylinder.Radius, Is.EqualTo(0.5));
            Assert.That(cylinder.Footprint.Center, Is.EqualTo(P(3, 4)));

            ExtrudedPrimitive prism = new ConvexPolygonShape(new[] { P(0, 0), P(0, 1), P(1, 0) }).Extrude(1);
            Assert.That(prism.Kind, Is.EqualTo(ExtrudedPrimitiveKind.ConvexPrism));
            Assert.That(prism.Outline.Count, Is.EqualTo(3));
            Assert.That(PolygonGeometry.SignedArea(prism.Outline), Is.EqualTo(0.5).Within(1e-9), "sens trigonométrique");

            Assert.That(() => new CircleShape(P(0, 0), 1).Extrude(0), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void Extrusion_EllipseEnPrismeConvexeFidele()
        {
            var ellipse = new EllipseShape(P(3, 4), 2, 0.5);

            ExtrudedPrimitive prism = ellipse.Extrude(1);

            Assert.That(prism.Kind, Is.EqualTo(ExtrudedPrimitiveKind.ConvexPrism));
            Assert.That(prism.Outline.Count, Is.EqualTo(EllipseShape.PrismSides));
            Assert.That(new ConvexPolygonShape(prism.Outline).Area, Is.EqualTo(ellipse.Area).Within(1).Percent);
        }

        [Test]
        public void Extrusion_EllipseEnPrisme_ArreteUneBoiteAuMemeEndroit()
        {
            var bounds = TileRect.FromBounds(0, 0, 10, 10);
            var ellipse = new EllipseShape(P(5, 5), 1, 0.5);
            var exact = new CollisionMap(bounds, new[] { ellipse });
            var prism = new CollisionMap(bounds, new[] { new ConvexPolygonShape(ellipse.Extrude(1).Outline) });
            var random = new Random(31);
            for (int i = 0; i < 5000; i++)
            {
                // Depuis la gauche puis depuis le bas, jusqu'à effleurer les pôles.
                TileRect left = TileRect.FromCenter(2, 4 + 2 * random.NextDouble(), 0.6, 0.4);
                TileRect below = TileRect.FromCenter(3.5 + 3 * random.NextDouble(), 2, 0.6, 0.4);

                Assert.That(prism.Move(left, 3, 0).DeltaX, Is.EqualTo(exact.Move(left, 3, 0).DeltaX).Within(0.008), left.ToString());
                Assert.That(prism.Move(below, 0, 3).DeltaL, Is.EqualTo(exact.Move(below, 0, 3).DeltaL).Within(0.008), below.ToString());
            }
        }
    }
}
