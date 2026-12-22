using System;
using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Tests.EditMode.Player
{
    public sealed class PlayerMotionTests
    {
        private const float HalfPixel = 0.5f / 48f;
        private const float Step = 5f / 48f;

        private static readonly IReadOnlyList<ArrowTarget> NoMonster = Array.Empty<ArrowTarget>();
        private static readonly TileVector Start = new TileVector(10f, 10f);

        [Test]
        public void Footprint_Is30By20PixelsAboveTheFeet()
        {
            TileRect body = PlayerBody.At(Start);

            Assert.That((body.X - Start.X) * 48f, Is.EqualTo(-15f).Within(1e-3f));
            Assert.That((body.Y - Start.Y) * 48f, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(body.Width * 48f, Is.EqualTo(30f).Within(1e-3f));
            Assert.That(body.Height * 48f, Is.EqualTo(20f).Within(1e-3f));
        }

        [Test]
        public void FreeMove_IsExact()
        {
            TileVector end = PlayerMotion.Move(Start, new TileVector(0.1f, -0.05f), new FakeWalls(), NoMonster);

            Assert.That(end, Is.EqualTo(Start + new TileVector(0.1f, -0.05f)));
        }

        [TestCase(1f, 0f)]
        [TestCase(-1f, 0f)]
        [TestCase(0f, 1f)]
        [TestCase(0f, -1f)]
        public void Wall_StopsAtContact(float x, float y)
        {
            var walls = new FakeWalls(
                TileRect.FromSize(11f, 0f, 1f, 20f), TileRect.FromSize(8f, 0f, 1f, 20f),
                TileRect.FromSize(0f, 11f, 20f, 1f), TileRect.FromSize(0f, 8f, 20f, 1f));

            TileRect body = PlayerBody.At(Walk(Start, new TileVector(x, y) * Step, walls, NoMonster));

            float gap = x > 0f ? 11f - body.Right : x < 0f ? body.X - 9f : y > 0f ? 11f - body.Top : body.Y - 9f;
            Assert.That(gap, Is.InRange(0f, HalfPixel));
            Assert.That(walls.IsBlocked(body), Is.False);
        }

        [Test]
        public void Diagonal_SlidesAlongTheWall()
        {
            var walls = new FakeWalls(TileRect.FromSize(11f, 0f, 1f, 40f));

            TileVector end = Walk(Start, new TileVector(Step, Step), walls, NoMonster);

            Assert.That(end.Y, Is.EqualTo(Start.Y + (60 * Step)).Within(1e-3f));
            Assert.That(PlayerBody.At(end).Right, Is.EqualTo(11f).Within(HalfPixel));
        }

        // Contre un arbre, les deux axes se bloquent ensemble : le joueur doit le contourner sans jamais s'arrêter.
        [Test]
        public void Diagonal_GoesAroundATree(
            [Values(-1f, 1f)] float x, [Values(-1f, 1f)] float y, [Values(Step / 2f, Step)] float speed)
        {
            var tree = new TileVector(10f, 10f);
            var walls = new MapObstacles(new CollisionMap(
                TileRect.FromBounds(0, 0, 20, 20), new CollisionShape[] { new CircleShape(new TilePoint(tree.X, tree.Y), 0.5) }));
            TileVector move = new TileVector(x, y).Normalized() * speed;
            for (float aside = -1f; aside <= 1f; aside += 0.05f)
            {
                TileVector feet = tree + (new TileVector(x, y) * -2f) + (new TileVector(-y, x) * aside);
                int steps = (int)(6f / speed);
                for (int i = 0; i < steps; i++)
                {
                    TileVector next = PlayerMotion.Move(feet, move, walls, NoMonster);

                    Assert.That(walls.IsBlocked(PlayerBody.At(next)), Is.False, $"dans l'arbre, écart {aside}, pas {i}");
                    Assert.That((next - feet).Length, Is.InRange(speed / 4f, speed * 1.001f), $"écart {aside}, pas {i}");
                    feet = next;
                }

                Assert.That(TileVector.Dot(feet - tree, new TileVector(x, y)), Is.GreaterThan(2f), $"pas passé, écart {aside}");
            }
        }

        // Poussé de face contre une pente à 45°, le joueur s'arrête net, sans glisser de côté ni trembler.
        [Test]
        public void Diagonal_StopsFacingASlope(
            [Values(-1f, 1f)] float x, [Values(-1f, 1f)] float y, [Values(Step / 2f, Step)] float speed)
        {
            var center = new TileVector(70.5f, 147f);
            var walls = new MapObstacles(new CollisionMap(TileRect.FromBounds(0, 0, 300, 300), new CollisionShape[]
            {
                new ConvexPolygonShape(new[]
                {
                    new TilePoint(center.X - 2f, center.Y), new TilePoint(center.X, center.Y - 2f),
                    new TilePoint(center.X + 2f, center.Y), new TilePoint(center.X, center.Y + 2f),
                }),
            }));
            var forward = new TileVector(x, y).Normalized();
            var sideways = new TileVector(-forward.Y, forward.X);
            for (float aside = -0.5f; aside <= 0.5f; aside += 0.01f)
            {
                TileVector start = center + (forward * -3f) + (sideways * aside);
                TileVector stopped = Walk(start, forward * speed, walls, NoMonster);

                Assert.That(TileVector.Dot(stopped - start, forward), Is.GreaterThan(0.5f), $"trop loin, écart {aside}");
                Assert.That(MathF.Abs(TileVector.Dot(stopped - start, sideways)), Is.LessThan(speed), $"de côté, écart {aside}");
                TileVector feet = stopped;
                for (int i = 0; i < 60; i++)
                {
                    feet = PlayerMotion.Move(feet, forward * speed, walls, NoMonster);
                    Assert.That((feet - stopped).Length, Is.LessThan(HalfPixel), $"écart {aside}, pas {i}");
                }
            }
        }

        [Test]
        public void Diagonal_StopsInAnInnerCorner()
        {
            var walls = new FakeWalls(TileRect.FromSize(11f, 0f, 1f, 20f), TileRect.FromSize(0f, 11f, 20f, 1f));

            TileVector corner = Walk(Start, new TileVector(Step, Step), walls, NoMonster);

            Assert.That(PlayerBody.At(corner).Right, Is.EqualTo(11f).Within(HalfPixel));
            Assert.That(PlayerBody.At(corner).Top, Is.EqualTo(11f).Within(HalfPixel));
            Assert.That((Walk(corner, new TileVector(Step, Step), walls, NoMonster) - corner).Length, Is.LessThan(HalfPixel));
        }

        // Encoche de la vraie carte (objets 2153, 2179 et 2202) : le recul n'y est possible qu'en avançant en même temps.
        [Test]
        public void Diagonal_LeavesANotchBetweenThreeObstacles()
        {
            CollisionShape slope = new ConvexPolygonShape(new[]
            {
                Pixels(0f, 33.45f), Pixels(35.45f, 8.18f), Pixels(46f, 10.55f), Pixels(47.45f, 26.55f), Pixels(13.27f, 48.36f),
            });
            var walls = new MapObstacles(new CollisionMap(TileRect.FromBounds(0, 0, 10, 10), new[]
            {
                slope, new CircleShape(Pixels(72f, 72f), 0.5), new RectangleShape(TileRect.FromBounds(2 + (53.27 / 48), 2, 2 + (91.8 / 48), 3)),
            }));
            TilePoint start = Pixels(10f, 56f);
            float diagonal = 2.5f / 48f / MathF.Sqrt(2f);

            TileVector stuck = Walk(start, new TileVector(diagonal, -diagonal), walls, NoMonster);
            TileVector end = Walk(stuck, new TileVector(diagonal, diagonal), walls, NoMonster);

            Assert.That((Walk(stuck, new TileVector(diagonal, -diagonal), walls, NoMonster) - stuck).Length, Is.LessThan(HalfPixel));
            Assert.That(end.Y - stuck.Y, Is.GreaterThan(1f));
        }

        [Test]
        public void StartingInsideAWall_IsNotATrap()
        {
            var walls = new FakeWalls(TileRect.FromSize(9f, 9f, 2f, 2f));

            Assert.That(walls.IsBlocked(PlayerBody.At(Walk(Start, new TileVector(Step, 0f), walls, NoMonster))), Is.False);
        }

        [Test]
        public void Monster_StopsThePlayer_ButLetsHimSlide()
        {
            ArrowTarget[] monster = { new ArrowTarget(1, TileRect.FromSize(11f, 9.5f, 0.7f, 1f)) };

            TileVector blocked = Walk(Start, new TileVector(Step, 0f), new FakeWalls(), monster);
            TileVector slid = Walk(blocked, new TileVector(Step, Step), new FakeWalls(), monster);

            Assert.That(PlayerBody.At(blocked).Right, Is.EqualTo(11f).Within(HalfPixel));
            Assert.That(slid.X, Is.GreaterThan(12f));
        }

        [TestCase(0.2f, 0.1f)]
        [TestCase(0f, 0f)]
        [TestCase(-0.3f, 0.2f)]
        public void MonsterOverThePlayer_NeverTrapsHim(float offsetX, float offsetY)
        {
            TileVector center = PlayerBody.At(Start).Center + new TileVector(offsetX, offsetY);
            ArrowTarget[] monster = { new ArrowTarget(1, TileRect.FromCenter(center, 0.7f, 1f)) };
            float away = offsetX > 0f ? -Step : Step;

            TileVector end = Walk(Start, new TileVector(away, 0f), new FakeWalls(), monster, 20);

            Assert.That(PlayerBody.At(end).Overlaps(monster[0].Bounds), Is.False);
        }

        [Test]
        public void MonsterOverThePlayer_CannotBeCrossed()
        {
            TileVector center = PlayerBody.At(Start).Center + new TileVector(0.3f, 0f);
            ArrowTarget[] monster = { new ArrowTarget(1, TileRect.FromCenter(center, 0.7f, 1f)) };

            TileVector end = Walk(Start, new TileVector(Step, 0f), new FakeWalls(), monster);

            Assert.That(end.X, Is.EqualTo(Start.X).Within(HalfPixel));
        }

        /// <summary>Point donné en pixels depuis (2, 2).</summary>
        private static TilePoint Pixels(float x, float y) => new TilePoint(2 + (x / 48), 2 + (y / 48));

        private static TileVector Walk(
            TileVector from, TileVector step, IPlayerObstacles walls, IReadOnlyList<ArrowTarget> monsters, int steps = 60)
        {
            for (int i = 0; i < steps; i++)
            {
                from = PlayerMotion.Move(from, step, walls, monsters);
            }

            return from;
        }
    }
}
