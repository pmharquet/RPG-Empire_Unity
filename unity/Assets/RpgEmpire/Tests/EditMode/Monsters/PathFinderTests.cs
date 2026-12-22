using System;
using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.Monsters
{
    public sealed class PathFinderTests
    {
        private static readonly Footprint OneTile = new Footprint(new TileVector(0.6667f, 1f));

        [Test]
        public void GoesAroundAWallThroughTileCenters()
        {
            var grid = new TextGrid(
                ".....",
                "..#..",
                "..#..",
                "..#..");
            var path = new TilePath();

            PathResult result = new PathFinder(grid).Find(At(0.2f, 0.9f), At(4.1f, 0.1f), OneTile, 500, path);

            Assert.That(result, Is.EqualTo(PathResult.Complete));
            Assert.That(LengthOf(path), Is.EqualTo(10f));
            Assert.That(path[0], Is.EqualTo(At(0.5f, 0.5f)));
            Assert.That(path[path.Count - 1], Is.EqualTo(At(4.5f, 0.5f)));
            AssertCentersAndClearOfWalls(grid, path);
        }

        [Test]
        public void AlwaysFindsAShortestPath()
        {
            var random = new Random(42);
            var path = new TilePath(400);
            int compared = 0;
            for (int map = 0; map < 200; map++)
            {
                var rows = new string[15];
                for (int y = 0; y < rows.Length; y++)
                {
                    var row = new char[15];
                    for (int x = 0; x < row.Length; x++)
                    {
                        row[x] = random.NextDouble() < 0.3 ? '#' : '.';
                    }

                    rows[y] = new string(row);
                }

                var grid = new TextGrid(rows);
                int fromX = random.Next(15);
                int fromY = random.Next(15);
                int toX = random.Next(15);
                int toY = random.Next(15);
                if (!grid.IsWalkable(fromX, fromY) || !grid.IsWalkable(toX, toY))
                {
                    continue;
                }

                int expected = BreadthFirstDistance(grid, fromX, fromY, toX, toY);
                PathResult result = new PathFinder(grid).Find(
                    Footprint.CenterOf(fromX, fromY), Footprint.CenterOf(toX, toY), OneTile, 5000, path);

                Assert.That(result == PathResult.Complete, Is.EqualTo(expected >= 0), $"carte {map}");
                if (expected >= 0)
                {
                    Assert.That(LengthOf(path), Is.EqualTo((float)expected), $"carte {map}");
                    AssertCentersAndClearOfWalls(grid, path);
                    compared++;
                }
            }

            Assert.That(compared, Is.GreaterThan(50));
        }

        [Test]
        public void WideFootprintRefusesANarrowDoor()
        {
            var grid = new TextGrid(
                "...#...",
                "...#...",
                ".......",
                "...#...",
                "...#...");
            var path = new TilePath();
            var finder = new PathFinder(grid);

            Assert.That(finder.Find(At(1.5f, 2.5f), At(5.5f, 2.5f), OneTile, 500, path), Is.EqualTo(PathResult.Complete));
            var wide = new Footprint(new TileVector(1.5f, 1.5f));
            Assert.That(finder.Find(At(1.5f, 2.5f), At(5.5f, 2.5f), wide, 500, path), Is.Not.EqualTo(PathResult.Complete));
        }

        [Test]
        public void UnreachableGoalLeadsAsCloseAsPossible()
        {
            var grid = new TextGrid(
                "......",
                "...###",
                "...#.#",
                "...###",
                "......");
            var path = new TilePath();

            PathResult result = new PathFinder(grid).Find(At(0.5f, 2.5f), At(4.5f, 2.5f), OneTile, 500, path);

            Assert.That(result, Is.EqualTo(PathResult.Partial));
            Assert.That(path[path.Count - 1], Is.EqualTo(At(2.5f, 2.5f)));
        }

        [Test]
        public void BlockedGoalStopsOnANeighbourWithoutExhaustingTheBudget()
        {
            var finder = new PathFinder(new TextGrid("......", "....#.", "......"));
            var path = new TilePath();

            Assert.That(finder.Find(At(0.5f, 1.5f), At(4.5f, 1.5f), OneTile, 500, path), Is.EqualTo(PathResult.Partial));
            Assert.That(path[path.Count - 1], Is.EqualTo(At(3.5f, 1.5f)));
            Assert.That(finder.LastExpandedNodes, Is.LessThan(10));
        }

        [Test]
        public void NeverExceedsItsNodeBudget()
        {
            var finder = new PathFinder(new TextGrid(
                "..........",
                "########..",
                "..........",
                ".........."));
            var path = new TilePath();

            Assert.That(finder.Find(At(0.5f, 0.5f), At(0.5f, 3.5f), OneTile, 12, path), Is.EqualTo(PathResult.Partial));
            Assert.That(finder.LastExpandedNodes, Is.EqualTo(12));
            Assert.That(finder.Find(At(0.5f, 0.5f), At(0.5f, 3.5f), OneTile, 500, path), Is.EqualTo(PathResult.Complete));
        }

        [Test]
        public void LeavesABlockedStartButStaysPutWhenEnclosed()
        {
            var path = new TilePath();

            Assert.That(
                new PathFinder(new TextGrid("...", "#..", "...")).Find(At(0.5f, 1.5f), At(2.5f, 1.5f), OneTile, 500, path),
                Is.EqualTo(PathResult.Complete));
            Assert.That(
                new PathFinder(new TextGrid("###..", "#.#..", "###..")).Find(At(1.5f, 1.5f), At(4.5f, 1.5f), OneTile, 500, path),
                Is.EqualTo(PathResult.None));
            Assert.That(path.IsDone, Is.True);
        }

        [Test]
        public void GoalOutsideTheWindowGivesAPartialPathTowardsIt()
        {
            var path = new TilePath();

            PathResult result = new PathFinder(TextGrid.Open(60, 3), 8).Find(At(1.5f, 1.5f), At(50.5f, 1.5f), OneTile, 500, path);

            Assert.That(result, Is.EqualTo(PathResult.Partial));
            Assert.That(path[path.Count - 1], Is.EqualTo(At(9.5f, 1.5f)));
        }

        [Test]
        public void SweepSeesCornersThatTheCenterLineMisses()
        {
            var grid = new TextGrid(
                "....",
                ".#..",
                "....");

            Assert.That(OneTile.CanSweep(grid, At(0.5f, 0.5f), At(3.5f, 0.5f)), Is.True);
            Assert.That(OneTile.CanSweep(grid, At(0.5f, 1.5f), At(3.5f, 1.5f)), Is.False);
            // La ligne des centres frôle le coin de la tuile bloquée ; la boîte, elle, le touche.
            Assert.That(new Footprint(TileVector.Zero).CanSweep(grid, At(0.9f, 0.5f), At(3.5f, 1.5f)), Is.True);
            Assert.That(OneTile.CanSweep(grid, At(0.9f, 0.5f), At(3.5f, 1.5f)), Is.False);
        }

        private static TileVector At(float x, float y) => new TileVector(x, y);

        private static float LengthOf(TilePath path)
        {
            float length = 0f;
            for (int i = 1; i < path.Count; i++)
            {
                length += path[i - 1].DistanceTo(path[i]);
            }

            return length;
        }

        private static void AssertCentersAndClearOfWalls(IWalkabilityGrid grid, TilePath path)
        {
            for (int i = 0; i < path.Count; i++)
            {
                Assert.That(path[i].X - Math.Floor(path[i].X), Is.EqualTo(0.5));
                Assert.That(path[i].Y - Math.Floor(path[i].Y), Is.EqualTo(0.5));
                if (i > 0)
                {
                    Assert.That(OneTile.CanSweep(grid, path[i - 1], path[i]), Is.True);
                }
            }
        }

        private static int BreadthFirstDistance(IWalkabilityGrid grid, int fromX, int fromY, int toX, int toY)
        {
            var distances = new Dictionary<(int, int), int> { [(fromX, fromY)] = 0 };
            var queue = new Queue<(int X, int Y)>();
            queue.Enqueue((fromX, fromY));
            while (queue.Count > 0)
            {
                (int x, int y) = queue.Dequeue();
                int distance = distances[(x, y)];
                if (x == toX && y == toY)
                {
                    return distance;
                }

                foreach ((int X, int Y) next in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                {
                    if (grid.IsWalkable(next.X, next.Y) && distances.TryAdd(next, distance + 1))
                    {
                        queue.Enqueue(next);
                    }
                }
            }

            return -1;
        }
    }
}
