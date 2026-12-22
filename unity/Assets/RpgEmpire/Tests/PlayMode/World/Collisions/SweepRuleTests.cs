using NUnit.Framework;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.PlayMode.World.Collisions
{
    /// <summary>La règle qui juge la physique doit refuser un arrêt faux : un mur en x = 5, une boîte qui va vers lui.</summary>
    public sealed class SweepRuleTests
    {
        private const double HalfHeight = 0.25;

        private static readonly CollisionMap Map = new CollisionMap(
            TileRect.FromBounds(0, 0, 10, 10), new CollisionShape[] { new RectangleShape(TileRect.FromBounds(5, 0, 6, 4)) });

        [TestCase(2, ExpectedResult = true, Description = "au contact")]
        [TestCase(1.9988, ExpectedResult = true, Description = "à la marge de 0,00125")]
        [TestCase(2.0002, ExpectedResult = false, Description = "dans le mur")]
        [TestCase(double.PositiveInfinity, ExpectedResult = false, Description = "à travers le mur")]
        [TestCase(1.998, ExpectedResult = false, Description = "avant la marge")]
        [TestCase(1, ExpectedResult = false, Description = "sans raison")]
        public bool ArretFaceAuMur(double stop) => IsRight(TileRect.FromBounds(2, 1, 3, 2), stop);

        [TestCase(4.001, 2, ExpectedResult = true, Description = "frôle le mur à moins de la marge")]
        [TestCase(4.001, double.PositiveInfinity, ExpectedResult = true, Description = "passe sans le voir")]
        [TestCase(4.001, 1.5, ExpectedResult = false, Description = "s'arrête avant le mur")]
        [TestCase(4.002, 2, ExpectedResult = false, Description = "passe plus loin que la marge")]
        [TestCase(3.999, double.PositiveInfinity, ExpectedResult = false, Description = "accroche le mur sans le voir")]
        public bool PassageAuRasDuMur(double bottom, double stop) =>
            IsRight(TileRect.FromBounds(2, bottom, 3, bottom + 1), stop);

        // Ellipse de rayons 1 et 0,75 au point (5 ; 5) : T = 0,0007 × (2 + 1,5 + 2) / 2, soit 0,0029 de rognage admis.
        [TestCase(1.9, 0, ExpectedResult = true, Description = "au contact")]
        [TestCase(1.902, 0.69, ExpectedResult = true, Description = "rognée de 0,002")]
        [TestCase(1.904, 1.38, ExpectedResult = false, Description = "rognée de 0,004")]
        [TestCase(1.91, 3.46, ExpectedResult = false, Description = "rétrécie de 0,01")]
        [TestCase(double.PositiveInfinity, 260, ExpectedResult = false, Description = "manquante")]
        public bool ArretFaceAUneEllipse(double stop, double share)
        {
            var map = SweepRule.AsVolumes(new CollisionMap(
                TileRect.FromBounds(0, 0, 10, 10), new CollisionShape[] { new EllipseShape(new TilePoint(5, 5), 1, 0.75) }));
            SweepGap? gap = SweepRule.FindGap(map, TileRect.FromCenter(2, 5, 0.2, 0.2), 0.1, new TilePoint(1, 0), 4, stop);

            Assert.That(gap?.Share ?? 0, Is.EqualTo(share).Within(1).Percent);
            return gap?.IsError != true;
        }

        // Face penchée de 0,001 sur 2 tuiles, sans sommet que PhysX puisse abandonner. Marge de la boîte : 0,0005.
        [TestCase(1.9, ExpectedResult = true, Description = "au contact")]
        [TestCase(1.89945, ExpectedResult = true, Description = "0,00005 avant la marge")]
        [TestCase(1.89935, ExpectedResult = false, Description = "0,00015 avant la marge")]
        [TestCase(1.9002, ExpectedResult = false, Description = "dans le prisme")]
        public bool ArretFaceAUnPrismePresqueDroit(double stop)
        {
            var map = new CollisionMap(TileRect.FromBounds(0, 0, 10, 10), new CollisionShape[]
            {
                new ConvexPolygonShape(new[]
                    { new TilePoint(3.9995, 4), new TilePoint(5, 4), new TilePoint(5, 6), new TilePoint(4.0005, 6) }),
            });

            // Le bas de la boîte, en L = 5, touche la face en x = 4.
            return SweepRule.FindGap(map, TileRect.FromBounds(1.9, 5, 2.1, 5.2), 0.1, new TilePoint(1, 0), 4, stop)?.IsError != true;
        }

        private static bool IsRight(TileRect body, double stop) =>
            SweepRule.FindGap(Map, body, HalfHeight, new TilePoint(1, 0), 4, stop) == null;
    }
}
