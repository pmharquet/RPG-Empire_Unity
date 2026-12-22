using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.MonstersRuntime
{
    public sealed class MonsterGridTests
    {
        private const double Corner = 0.2;

        // Au centre de la tuile, la boîte d'un lapin ne toucherait pas l'obstacle : elle s'y coincerait en marchant.
        [TestCase(3, 3)]
        [TestCase(4 - Corner, 3)]
        [TestCase(3, 4 - Corner)]
        [TestCase(4 - Corner, 4 - Corner)]
        public void TileWithAnObstacleInACorner_IsRefused(double x, double l)
        {
            var map = new CollisionMap(TileRect.FromBounds(0, 0, 8, 8), new CollisionShape[] { ObstacleAt(x, l) });

            var grid = new CollisionGrid(map);

            for (int column = 0; column < 8; column++)
            {
                for (int row = 0; row < 8; row++)
                {
                    Assert.That(grid.IsWalkable(column, row), Is.EqualTo(column != 3 || row != 3), $"{column}, {row}");
                }
            }
        }

        [Test]
        public void Rabbit_NeverFreezesAmongCornerObstacles()
        {
            var obstacles = new List<CollisionShape>();
            for (int x = 1; x < 20; x += 3)
            {
                for (int y = 1; y < 20; y += 3)
                {
                    obstacles.Add(ObstacleAt(x, y));
                    obstacles.Add(ObstacleAt(x + 2 - Corner, y + 2 - Corner));
                }
            }

            var map = new CollisionMap(TileRect.FromBounds(0, 0, 22, 22), obstacles);
            var stage = new Stage(map, new SeededRandom(3), Stage.At("rabbit", 10.5f, 10.5f));

            for (int window = 0; window < 6; window++)
            {
                float walked = 0f;
                TileVector last = stage[0].Position;
                stage.Run(20f, () =>
                {
                    walked += stage[0].Position.DistanceTo(last);
                    last = stage[0].Position;
                    MonsterCrowdTests.AssertOutsideWalls(stage);
                });
                Assert.That(walked, Is.GreaterThan(1f), $"figé en {last}");
            }
        }

        private static RectangleShape ObstacleAt(double x, double l) =>
            new RectangleShape(TileRect.FromBounds(x, l, x + Corner, l + Corner));
    }
}
