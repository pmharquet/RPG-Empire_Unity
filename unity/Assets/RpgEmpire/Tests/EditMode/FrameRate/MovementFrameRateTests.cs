using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Tests.EditMode.MonstersRuntime;
using RpgEmpire.Tests.EditMode.World;

namespace RpgEmpire.Tests.EditMode.FrameRate
{
    /// <summary>Même trajet et mêmes arrêts à chaque cadence, y compris avec une image de 200 ms.</summary>
    public sealed class MovementFrameRateTests
    {
        private static readonly TileVector Start = new TileVector(20f, 20f);

        /// <summary>Un pas de course : les 1/144 s arrondis peuvent repousser le dernier pas à l'image suivante.</summary>
        private const float OneStep = PlayerMetrics.RunSpeed / 60f;

        [Test]
        public void Path_IsTheSameAtEveryRate([ValueSource(typeof(Frames), nameof(Frames.Rates))] int fps)
        {
            InputScript script = new InputScript()
                .Hold(0d, 2d, 1f, 0f)
                .Hold(2d, 3d, 0f, 1f, run: true)
                .Hold(3d, 4d, -1f, 1f, run: true);

            TileVector end = Play(Maps.Open(60), script, Frames.Cut(fps, 5d));

            float diagonal = PlayerMetrics.RunSpeed * 0.70710678f;
            Assert.That(end.X, Is.EqualTo(Start.X + (2f * PlayerMetrics.WalkSpeed) - diagonal).Within(OneStep));
            Assert.That(end.Y, Is.EqualTo(Start.Y + PlayerMetrics.RunSpeed + diagonal).Within(OneStep));
        }

        [Test]
        public void ReleaseBetweenTwoFrames_CostsAtMostOneFrameAndOneStep(
            [ValueSource(typeof(Frames), nameof(Frames.Rates))] int fps,
            [Values(1.2345d, 1.7001d, 1.9999d)] double release)
        {
            TileVector end = Play(
                Maps.Open(60), new InputScript().Hold(0d, release, 1f, 0f, run: true), Frames.Cut(fps, 3d));

            double expected = Start.X + (PlayerMetrics.RunSpeed * release);
            Assert.That(end.X, Is.EqualTo(expected).Within(PlayerMetrics.RunSpeed * Frames.Tolerance(fps)));
        }

        [Test]
        public void Wall_StopsAtTheSamePlace(
            [ValueSource(typeof(Frames), nameof(Frames.Rates))] int fps,
            [Values(false, true)] bool run)
        {
            // Mur à x = 23 : la moitié du corps fait 15 px.
            CollisionMap map = MapWith(TileRect.FromBounds(23f, 10f, 24f, 30f));
            TileVector end = Play(map, new InputScript().Hold(0d, 2d, 1f, 0f, run), Frames.Cut(fps, 2d));

            // Le contact se cherche au 1/256 du pas.
            Assert.That(end.X, Is.EqualTo(23f - (15f / 48f)).Within(OneStep / 256f));
            Assert.That(end.X, Is.LessThanOrEqualTo(23f - (15f / 48f)));
        }

        [Test]
        public void Hitch_NeverCrossesAThinWall(
            [ValueSource(typeof(Frames), nameof(Frames.Rates))] int fps,
            [Range(0, 7)] int direction)
        {
            (int x, int row) = Frames.Direction(direction);

            // Une pièce fermée par des murs d'un pixel, et l'à-coup à chaque instant de la course.
            const float Thin = 1f / 48f;
            CollisionMap map = MapWith(
                TileRect.FromBounds(18f, 18f, 18f + Thin, 22f),
                TileRect.FromBounds(22f, 18f, 22f + Thin, 22f + Thin),
                TileRect.FromBounds(18f, 18f, 22f, 18f + Thin),
                TileRect.FromBounds(18f, 22f, 22f, 22f + Thin));
            InputScript script = new InputScript().Hold(0d, 2d, x, row, run: true);
            for (int i = 0; i < 60; i++)
            {
                WorldReplay world = NewWorld(map);
                world.Play(script, Frames.Cut(fps, 1.2d, i / 60d), time =>
                {
                    TileRect body = world.Player.Body;
                    Assert.That(body.X >= 18f + Thin && body.Right <= 22f, Is.True, $"x {body.X} à {time} s");
                    Assert.That(body.Y >= 18f + Thin && body.Top <= 22f, Is.True, $"L {body.Y} à {time} s");
                });
            }
        }

        [Test]
        public void Hitch_NeverEntersACollisionOfTheRealMap([Values(30, 144)] int fps)
        {
            // Course en étoile depuis les abords de chaque monstre, avec un à-coup par direction.
            CollisionMap map = TmxTestMap.Instance.Collisions;
            var obstacles = new MapObstacles(map);
            int runs = 0;
            foreach (TmxObject mob in TmxTestMap.Instance.Mobs)
            {
                TilePoint at = TmxTestMap.Instance.Coordinates.FromTiled(mob.X, mob.Y);
                var start = new TileVector((float)at.X, (float)at.L);
                if (obstacles.IsBlocked(PlayerBody.At(start)))
                {
                    continue;
                }

                for (int direction = 0; direction < 8; direction++)
                {
                    (int x, int row) = Frames.Direction(direction);
                    InputScript script = new InputScript().Hold(0d, 2d, x, row, run: true);
                    WorldReplay world = NewWorld(map, start);
                    world.Play(script, Frames.Cut(fps, 1.5d, 0.1d + (direction * 0.15d)), time => Assert.That(
                        obstacles.IsBlocked(world.Player.Body), Is.False, $"{world.Player.Position.X} ; {world.Player.Position.Y}"));
                    runs++;
                }
            }

            Assert.That(runs, Is.GreaterThan(100));
        }

        private static CollisionMap MapWith(params TileRect[] walls)
        {
            var shapes = new List<CollisionShape>();
            foreach (TileRect wall in walls)
            {
                shapes.Add(new RectangleShape(wall));
            }

            return new CollisionMap(TileRect.FromBounds(0f, 0f, 60f, 60f), shapes);
        }

        private static WorldReplay NewWorld(CollisionMap map, TileVector? start = null) =>
            new WorldReplay(map, start ?? Start, new FixedRandom());

        private static TileVector Play(CollisionMap map, InputScript script, IEnumerable<Frame> frames) =>
            NewWorld(map).Play(script, frames).Player.Position;
    }
}
