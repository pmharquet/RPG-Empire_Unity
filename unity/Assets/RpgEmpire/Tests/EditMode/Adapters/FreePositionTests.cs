using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Tests.EditMode.World;

namespace RpgEmpire.Tests.EditMode.Adapters
{
    public sealed class FreePositionTests
    {
        private static readonly TileVector Port = new TileVector(2.5f, 2.5f);

        private static readonly TileVector RealPort =
            new TileVector(NewGame.SpawnPosition.X, NewGame.SpawnPosition.Line);

        [Test]
        public void InsideAWall_GoesToTheNearestSide()
        {
            MapObstacles map = Map(TileRect.FromBounds(8, 5, 12, 15));

            Assert.That(FreePosition.Nearest(new TileVector(8.2f, 10f), Port, map), Is.EqualTo(new TileVector(7.5f, 10f)));
            Assert.That(FreePosition.Nearest(new TileVector(11.8f, 10f), Port, map), Is.EqualTo(new TileVector(12.5f, 10f)));
            Assert.That(FreePosition.Nearest(new TileVector(10f, 14.9f), Port, map), Is.EqualTo(new TileVector(10f, 15f)));
        }

        [TestCase(250f, 10f, 19.5f, 10f)]
        [TestCase(-3f, 10f, 0.5f, 10f)]
        [TestCase(10f, 1000f, 10f, 19.5f)]
        public void OutsideTheMap_GoesToTheNearestEdge(float x, float line, float expectedX, float expectedLine)
        {
            Assert.That(
                FreePosition.Nearest(new TileVector(x, line), Port, Map()),
                Is.EqualTo(new TileVector(expectedX, expectedLine)));
        }

        [TestCase(float.NaN, 10f)]
        [TestCase(10f, float.PositiveInfinity)]
        public void NotANumber_GoesToThePort(float x, float line) =>
            Assert.That(FreePosition.Nearest(new TileVector(x, line), Port, Map()), Is.EqualTo(Port));

        [Test]
        public void ClosedRoom_IsNeverChosen()
        {
            MapObstacles map = Map(
                TileRect.FromBounds(9, 9, 15, 10),
                TileRect.FromBounds(9, 14, 15, 15),
                TileRect.FromBounds(9, 9, 10, 15),
                TileRect.FromBounds(14, 9, 15, 15));
            Assert.That(map.IsBlocked(PlayerBody.At(new TileVector(12f, 12f))), Is.False, "la pièce est libre, mais fermée");

            TileVector result = FreePosition.Nearest(new TileVector(9.9f, 12f), Port, map);

            Assert.That(result, Is.EqualTo(new TileVector(8.5f, 12f)));
        }

        [Test]
        public void NoFreePlace_GoesToThePort() =>
            Assert.That(
                FreePosition.Nearest(new TileVector(10f, 10f), Port, Map(TileRect.FromBounds(0, 0, 20, 20))), Is.EqualTo(Port));

        /// <summary>Marche au hasard sur la vraie carte, en frottant les murs : aucune position ne bouge.</summary>
        [Test]
        public void RealMap_WalkedPositions_NeverMove()
        {
            var map = new MapObstacles(TmxTestMap.Instance.Collisions);
            var random = new Random(1);
            TileVector position = RealPort;
            Assert.That(map.IsBlocked(PlayerBody.At(position)), Is.False, "Port");

            int contacts = 0;
            for (int i = 0; i < 400; i++)
            {
                double angle = random.NextDouble() * 2 * Math.PI;
                var step = new TileVector((float)Math.Cos(angle), (float)Math.Sin(angle)) * (5f / 48f);
                for (int j = 0; j < 100; j++)
                {
                    TileVector next = PlayerMotion.Move(position, step, map, Array.Empty<ArrowTarget>());
                    contacts += next.Equals(position + step) ? 0 : 1;
                    position = next;
                    AssertSameBits(FreePosition.Nearest(position, RealPort, map), position);
                }
            }

            Assert.That(contacts, Is.GreaterThan(1000), "la marche doit toucher des murs");
        }

        [Test]
        public void RealMap_FromInsideObstacles_LandsWhereThePlayerCanWalk()
        {
            var map = new MapObstacles(TmxTestMap.Instance.Collisions);
            CollisionShape[] shapes = TmxTestMap.Instance.Collisions.Shapes.ToArray();
            for (int i = 0; i < shapes.Length; i += Math.Max(1, shapes.Length / 5))
            {
                TilePoint center = shapes[i].Bounds.Center;
                var inside = new TileVector((float)center.X, (float)center.L);
                if (!map.IsBlocked(PlayerBody.At(inside)))
                {
                    continue;
                }

                TileVector result = FreePosition.Nearest(inside, RealPort, map);

                Assert.That(map.IsBlocked(PlayerBody.At(result)), Is.False, $"obstacle {i}");
                Assert.That(
                    AccessibilityTests.FromSpawn.Any(p => Math.Abs(p.X - result.X) < 0.01 && Math.Abs(p.L - result.Y) < 0.01),
                    Is.True,
                    $"obstacle {i} : {result} n'est pas accessible à pied");
            }
        }

        /// <summary>
        /// Un chargement ne doit pas figer l'image. Compte les tests d'obstacle, car une durée dépend de la machine :
        /// 58 000, le plus grand nombre relevé sur la carte, prennent 10 ms.
        /// </summary>
        [TestCase(5f, 105f, TestName = "RealMap_StaysCheap_InTheLargestObstacle")]
        [TestCase(0f, 199.9f, TestName = "RealMap_StaysCheap_InTheFarthestCorner")]
        [TestCase(148.3f, 0.3f, TestName = "RealMap_StaysCheap_AtTheWorstPoint")]
        public void RealMap_StaysCheap(float x, float line)
        {
            var map = new CountingObstacles(new MapObstacles(TmxTestMap.Instance.Collisions));

            TileVector result = FreePosition.Nearest(new TileVector(x, line), RealPort, map);

            Assert.That(result, Is.Not.EqualTo(RealPort));
            Assert.That(map.Count, Is.LessThan(100000));
        }

        private static void AssertSameBits(TileVector actual, TileVector expected)
        {
            if (BitConverter.SingleToInt32Bits(actual.X) != BitConverter.SingleToInt32Bits(expected.X)
                || BitConverter.SingleToInt32Bits(actual.Y) != BitConverter.SingleToInt32Bits(expected.Y))
            {
                Assert.Fail($"{expected} déplacé en {actual}");
            }
        }

        /// <summary>Carte de 20 tuiles de côté.</summary>
        private static MapObstacles Map(params TileRect[] walls) => new MapObstacles(
            new CollisionMap(TileRect.FromBounds(0, 0, 20, 20), walls.Select(wall => new RectangleShape(wall))));

        private sealed class CountingObstacles : IPlayerObstacles
        {
            private readonly IPlayerObstacles _source;

            public CountingObstacles(IPlayerObstacles source) => _source = source;

            public int Count { get; private set; }

            public bool IsBlocked(TileRect footprint)
            {
                Count++;
                return _source.IsBlocked(footprint);
            }
        }
    }
}
