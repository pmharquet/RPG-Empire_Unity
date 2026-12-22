using System;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Tests.EditMode.Player
{
    public sealed class MapObstaclesTests
    {
        private static readonly MapObstacles Obstacles = new MapObstacles(new CollisionMap(
            TileRect.FromBounds(0, 0, 20, 20),
            new CollisionShape[] { new RectangleShape(TileRect.FromBounds(12, 0, 13, 20)), new CircleShape(new TilePoint(5, 5), 1) }));

        [Test]
        public void Player_StopsAgainstAMapWall()
        {
            var position = new TileVector(10f, 10f);
            for (int i = 0; i < 60; i++)
            {
                position = PlayerMotion.Move(position, new TileVector(0.1f, 0.05f), Obstacles, Array.Empty<ArrowTarget>());
            }

            Assert.That(PlayerBody.At(position).Right, Is.EqualTo(12f).Within(0.01f));
            Assert.That(position.Y, Is.EqualTo(13f).Within(1e-3f));
        }

        [Test]
        public void Arrow_StopsOneRadiusBeforeTheWall()
        {
            bool hit = Obstacles.TryGetContact(new TileVector(10f, 10f), new TileVector(18f, 10f), 0.1f, out float distance);

            Assert.That(hit, Is.True);
            Assert.That(distance, Is.EqualTo(1.9f).Within(0.01f));
        }

        [TestCase(10f, 10f, 11f, 10f, false)]
        [TestCase(10f, 5f, 3f, 5f, true)]
        [TestCase(10f, 10f, 10f, 25f, true)]
        public void Arrow_MeetsShapesAndMapEdges(float x, float y, float toX, float toY, bool expected)
        {
            Assert.That(Obstacles.TryGetContact(new TileVector(x, y), new TileVector(toX, toY), 0.1f, out _), Is.EqualTo(expected));
        }
    }
}
