using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.Monsters
{
    public sealed class MonsterTests
    {
        private static readonly TileVector Center = new TileVector(30.5f, 30.5f);

        // BUG-04 : même écart, quel que soit le côté.
        [Test]
        public void HitsFromEverySideAndFacesThePlayer(
            [Values("goblin", "ogre", "orc", "lucas")] string id,
            [Values(MonsterFacing.Down, MonsterFacing.Up, MonsterFacing.Left, MonsterFacing.Right)] MonsterFacing side)
        {
            Arena arena = OpenArena(id);
            arena.Player = Center + Direction(side);

            MonsterIntent intent = arena.Tick();

            Assert.That(intent.AttackStarted, Is.True);
            Assert.That(intent.Damage, Is.EqualTo(arena.Monster.Definition.Attack!.Damage));
            Assert.That(intent.Facing, Is.EqualTo(side));
            Assert.That(intent.Animation, Is.EqualTo(MonsterAnimation.Attack));
            Assert.That(intent.Velocity.IsZero, Is.True);
        }

        // BUG-05.
        [TestCase("goblin", 2f)]
        [TestCase("lucas", 1f)]
        public void AttacksAtTheDeclaredCooldownAndHitsOncePerAttack(string id, float cooldown)
        {
            Arena arena = OpenArena(id);
            arena.Player = Center + new TileVector(1f, 0f);

            arena.Run(9.5f);

            Assert.That(arena.AttackTimes.Count, Is.EqualTo((int)(9.5f / cooldown) + 1));
            for (int i = 1; i < arena.AttackTimes.Count; i++)
            {
                Assert.That(arena.AttackTimes[i] - arena.AttackTimes[i - 1], Is.EqualTo(cooldown).Within(0.04f));
            }

            Assert.That(arena.TotalDamage, Is.EqualTo(arena.AttackTimes.Count * arena.Monster.Definition.Attack!.Damage));
        }

        // BUG-33.
        [Test]
        public void NeverRunsOnTheSpotBetweenAttacks()
        {
            Arena arena = OpenArena("goblin");
            arena.Player = Center + new TileVector(1f, 0f);

            arena.Run(5f, intent => Assert.That(intent.Animation, Is.Not.EqualTo(MonsterAnimation.Run)));
        }

        [Test]
        public void RunsOnlyWhileItMovesAndStopsRunningWhenHeld()
        {
            Arena arena = OpenArena("goblin");
            arena.Player = Center + new TileVector(6f, 0f);
            Assert.That(arena.Tick().Animation, Is.EqualTo(MonsterAnimation.Run));

            arena.IsHeld = true;
            arena.Run(0.3f);

            Assert.That(arena.Tick().Animation, Is.EqualTo(MonsterAnimation.Idle));
        }

        // Enfermé, il ne peut pas approcher : il attend au repos, tourné vers le joueur.
        [Test]
        public void WithoutAPathItWaitsIdleFacingThePlayer(
            [Values(MonsterFacing.Down, MonsterFacing.Up, MonsterFacing.Left, MonsterFacing.Right)] MonsterFacing side)
        {
            var grid = new TextGrid(
                ".....",
                ".###.",
                ".#.#.",
                ".###.",
                ".....");
            var cell = new TileVector(2.5f, 2.5f);
            var arena = new Arena("goblin", grid, cell) { Player = cell + (Direction(side) * 2f) };

            arena.Run(1f);
            MonsterIntent intent = arena.Tick();

            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Chase));
            Assert.That(intent.Velocity.IsZero, Is.True);
            Assert.That(intent.Animation, Is.EqualTo(MonsterAnimation.Idle));
            Assert.That(intent.Facing, Is.EqualTo(side));
        }

        [Test]
        public void NeverRunsOnTheSpotWhileItWandersOrHasNoWayToThePlayer()
        {
            var rows = Enumerable.Repeat(new string('.', 41), 41).ToArray();
            for (int i = 18; i <= 22; i++)
            {
                rows[i] = new string('.', 24) + (i == 18 || i == 22 ? "#####" : "#...#") + new string('.', 12);
            }

            var grid = new TextGrid(rows);
            AssertStandsStill(new Arena("goblin", grid, new TileVector(20.5f, 20.5f)), 10f, MonsterState.Wander);

            // Le joueur est enfermé à 6 tuiles : le gobelin s'arrête contre l'enclos.
            var hunt = new Arena("goblin", grid, new TileVector(20.5f, 20.5f));
            hunt.Player = new TileVector(26.5f, 20.5f);
            AssertStandsStill(hunt, 10f, MonsterState.Chase);
        }

        [Test]
        public void HeldWithinRangeItAttacksAnyway()
        {
            Arena arena = OpenArena("goblin");
            arena.Player = Center + new TileVector(1.5f, 0f);
            arena.IsHeld = true;

            Assert.That(arena.RunUntil(() => arena.AttackTimes.Count > 0, 1f), Is.True);
        }

        // MOB-16.
        [Test]
        public void ChaseTracksAMovingPlayer()
        {
            Arena arena = OpenArena("orc");
            arena.Player = Center + new TileVector(5f, 0f);
            arena.Run(0.2f);
            arena.Player = Center + new TileVector(0f, 5f);

            MonsterIntent intent = arena.Tick();

            Assert.That(intent.Velocity.Y, Is.GreaterThan(5f));
            Assert.That(intent.Velocity.Length, Is.EqualTo(arena.Monster.Definition.Speed).Within(0.001f));
        }

        // MOB-16 : derrière un mur, le chemin en cours est refait sans attendre son terme.
        [Test]
        public void RemainingPathLeadsAroundTheWallToThePlayer()
        {
            var grid = new TextGrid(
                ".....",
                "..#..",
                "..#..",
                "..#..");
            var arena = new Arena("goblin", grid, new TileVector(0.5f, 0.5f)) { Player = new TileVector(4.5f, 0.5f) };
            Assert.That(arena.Monster.RemainingPath.IsEmpty, Is.True);

            arena.Tick();
            ReadOnlySpan<TileVector> path = arena.Monster.RemainingPath;
            int planned = path.Length;

            Assert.That(planned, Is.GreaterThan(1));
            Assert.That(path[planned - 1], Is.EqualTo(arena.Player));
            Assert.That(arena.RunUntil(() => arena.Monster.RemainingPath.Length < planned, 5f), Is.True);
        }

        [Test]
        public void ChaseReplansAroundWallsBeforeThePathEnds()
        {
            var grid = new TextGrid(
                "...............",
                "...............",
                "...............",
                "......#........",
                "......#........",
                "......#........",
                "......#........",
                "......#........",
                "...............",
                "...............",
                "...............");
            var arena = new Arena("goblin", grid, new TileVector(4.5f, 5.5f)) { Player = new TileVector(8.5f, 6.5f) };
            arena.Run(0.2f);
            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Chase));
            Assert.That(arena.Tick().Velocity.Y, Is.GreaterThanOrEqualTo(0f));

            arena.Player = new TileVector(8.5f, 3.5f);
            arena.Run(0.4f);

            Assert.That(arena.Tick().Velocity.Y, Is.LessThan(0f));
            Assert.That(arena.RunUntil(() => arena.TotalDamage > 0, 10f), Is.True);
        }

        // BUG-25.
        [TestCase("goblin")]
        [TestCase("lucas")]
        public void ChaseThroughAMazeNeverEntersAWall(string id)
        {
            var grid = new TextGrid(
                "###########",
                "#...#.....#",
                "#.#.#.###.#",
                "#.#...#...#",
                "#.#####.###",
                "#.........#",
                "###########");
            var arena = new Arena(id, grid, new TileVector(1.5f, 5.5f)) { Player = new TileVector(5.5f, 5.5f) };

            for (int i = 0; i < 1200 && arena.TotalDamage == 0; i++)
            {
                arena.Tick();
                Assert.That(arena.IsInsideWall(), Is.False, $"dans un mur en {arena.Position}");
            }

            Assert.That(arena.TotalDamage, Is.GreaterThan(0));
        }

        [Test]
        public void ReachesAPlayerHuggingAnObstacle()
        {
            var grid = new TextGrid(
                "..........",
                "......##..",
                "......##..",
                "..........");
            // Le joueur, dont la boîte est plus petite, se tient sur une tuile que les monstres tiennent pour bloquée.
            var arena = new Arena("goblin", grid, new TileVector(1.5f, 1.5f)) { Player = new TileVector(6.4f, 1.8f) };

            Assert.That(arena.RunUntil(() => arena.TotalDamage > 0, 5f), Is.True);
            Assert.That(arena.IsInsideWall(), Is.False);
        }

        // Le centre de la tuile bloquée peut être dans l'obstacle : il faut en sortir sans y passer.
        [Test]
        public void LeavesABlockedTileWithoutGoingThroughItsCenter()
        {
            var grid = new TextGrid(
                ".........",
                "..##.....",
                "..##.....",
                ".........");
            var arena = new Arena("goblin", grid, new TileVector(1.5f, 1.5f))
            {
                Position = new TileVector(2.1f, 1.5f),
                Player = new TileVector(6.5f, 1.5f),
            };

            TileVector velocity = arena.Tick().Velocity;
            Assert.That(MathF.Abs(velocity.Y), Is.GreaterThan(MathF.Abs(velocity.X)));
            Assert.That(arena.RunUntil(() => arena.TotalDamage > 0, 10f), Is.True);
        }

        [Test]
        public void AggroHasHysteresis()
        {
            Arena arena = OpenArena("goblin");
            arena.IsHeld = true;
            AssertStateAt(arena, 6.4f, MonsterState.Wander);
            AssertStateAt(arena, 6.2f, MonsterState.Chase);
            AssertStateAt(arena, 7f, MonsterState.Chase);
            AssertStateAt(arena, 8.2f, MonsterState.Chase);
            AssertStateAt(arena, 8.5f, MonsterState.Wander);
            AssertStateAt(arena, 7f, MonsterState.Wander);
        }

        // BUG-04 vaut aussi pour la vue : 300 px de centre de boîte à centre de boîte, quel que soit le côté.
        [Test]
        public void SpotsThePlayerAtTheSameDistanceFromEverySide(
            [Values("goblin", "ogre", "orc", "lucas", "rabbit-horned")] string id,
            [Values(MonsterFacing.Down, MonsterFacing.Up, MonsterFacing.Left, MonsterFacing.Right)] MonsterFacing side)
        {
            Arena arena = OpenArena(id);
            arena.IsHeld = true;

            arena.Player = Center + (Direction(side) * 6.26f);
            arena.Tick();
            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Wander), "à 6,26 tuiles");

            arena.Player = Center + (Direction(side) * 6.24f);
            arena.Tick();
            Assert.That(arena.Monster.State, Is.Not.EqualTo(MonsterState.Wander), "à 6,24 tuiles");
        }

        [Test]
        public void AttackHasHysteresis()
        {
            Arena arena = OpenArena("goblin");
            arena.IsHeld = true;
            arena.Player = Center + new TileVector(1f, 0f);
            arena.Run(0.6f);
            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Attack));

            // Écart de 0,85 : au-delà de l'arrêt, mais encore à portée.
            AssertStateAt(arena, 1.5f, MonsterState.Attack);
            AssertStateAt(arena, 1.8f, MonsterState.Chase);
        }

        [Test]
        public void LeashSendsItHomeWithoutOscillating()
        {
            Arena arena = OpenArena("orc");
            arena.Camera = Center;
            arena.Player = Center + new TileVector(5f, 0f);
            arena.PlayerVelocity = new TileVector(6.25f, 0f);
            Assert.That(arena.RunUntil(() => arena.Monster.State == MonsterState.Return, 10f), Is.True);
            Assert.That(arena.Position.DistanceTo(Center), Is.EqualTo(10.42f).Within(0.2f));

            // Le joueur s'arrête juste à côté : le retour reste prioritaire.
            arena.PlayerVelocity = TileVector.Zero;
            arena.Player = arena.Position + new TileVector(1f, 0f);
            arena.States.Clear();
            int damageBefore = arena.TotalDamage;
            Assert.That(arena.RunUntil(() => arena.Monster.State != MonsterState.Return, 10f), Is.True);

            Assert.That(arena.Position.DistanceTo(Center), Is.LessThanOrEqualTo(2f));
            Assert.That(arena.TotalDamage, Is.EqualTo(damageBefore));
            arena.Run(1f);
            Assert.That(arena.States, Is.EqualTo(new[] { MonsterState.Return, MonsterState.Wander }));
        }

        // Le seul chemin sort de la laisse : le monstre attend au plus près au lieu d'aller et venir sans fin.
        [Test]
        public void ChaseNeverTakesADetourOutOfTheLeash()
        {
            var grid = new TextGrid(
                "................",
                "###############.",
                "................");
            var arena = new Arena("goblin", grid, new TileVector(1.5f, 2.5f)) { Player = new TileVector(6.5f, 0.5f) };

            arena.Run(20f);
            MonsterIntent intent = arena.Tick();

            Assert.That(arena.States, Has.No.Member(MonsterState.Return));
            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Chase));
            Assert.That(arena.Position.X, Is.EqualTo(6.5f).Within(0.1f));
            Assert.That(intent.Velocity.IsZero, Is.True);
            Assert.That(intent.Facing, Is.EqualTo(MonsterFacing.Down));
        }

        [Test]
        public void ReturnGoesAroundObstacles()
        {
            var rows = Enumerable.Repeat(new string('.', 40), 21).ToArray();
            for (int i = 4; i <= 16; i++)
            {
                rows[i] = new string('.', 12) + "#" + new string('.', 27);
            }

            var arena = new Arena("goblin", new TextGrid(rows), new TileVector(8.5f, 10.5f)) { Position = new TileVector(20.5f, 10.5f) };
            arena.Tick();
            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Return));

            for (float time = 0f; time < 15f && arena.Monster.State == MonsterState.Return; time += MonsterTestKit.Step)
            {
                arena.Tick();
                Assert.That(arena.IsInsideWall(), Is.False, $"dans le mur en {arena.Position}");
            }

            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Wander));
            Assert.That(arena.Position.X, Is.LessThan(12f), "revenu du bon côté du mur");
        }

        [Test]
        public void WanderStaysOnFreeTilesNearItsSpawnAndPauses()
        {
            var random = new Random(7);
            var rows = new string[41];
            for (int y = 0; y < rows.Length; y++)
            {
                rows[y] = new string(Enumerable.Range(0, 41).Select(x => (x != 20 || y != 20) && random.NextDouble() < 0.15 ? '#' : '.').ToArray());
            }

            var arena = new Arena("rabbit", new TextGrid(rows), new TileVector(20.5f, 20.5f));
            float moving = 0f;
            float still = 0f;
            arena.Run(180f, intent =>
            {
                Assert.That(arena.IsInsideWall(), Is.False);
                Assert.That(arena.Position.DistanceTo(arena.Monster.SpawnPosition), Is.LessThan(12f));
                moving += intent.Velocity.IsZero ? 0f : MonsterTestKit.Step;
                still += intent.Velocity.IsZero ? MonsterTestKit.Step : 0f;
            });

            Assert.That(moving, Is.GreaterThan(20f));
            Assert.That(still, Is.GreaterThan(60f));
        }

        // Errance du jeu d'origine : 2 s fixes avant le premier départ, comptées dans le cadre seulement.
        [Test]
        public void WanderStartsTwoSecondsAfterEnteringTheFrame()
        {
            Arena arena = OpenArena("goblin");
            arena.Run(0.5f);
            arena.Camera = new TileVector(500f, 500f);
            arena.Run(5f);
            arena.Camera = Center;

            Assert.That(TimeUntilItMoves(arena), Is.EqualTo(1.5f).Within(0.04f));
        }

        // La pause de 2 s court pendant la marche, dès que la première tuile est parcourue ; dès le départ si le
        // trajet ne fait qu'une tuile.
        [TestCase("goblin")]
        [TestCase("ogre")]
        public void WanderPauseRunsDuringTheLastLeg(string id)
        {
            Arena arena = OpenArena(id);
            float speed = arena.Monster.Definition.Speed;
            TimeUntilItMoves(arena);
            for (int i = 0; i < 40; i++)
            {
                float departure = arena.Time;
                TileVector start = arena.Position;
                Assert.That(arena.RunUntil(() => arena.Monster.RemainingPath.IsEmpty, 3f), Is.True);
                float length = arena.Position.DistanceTo(start);
                float firstTile = length < 1.1f ? 0f : 1f / speed;

                TimeUntilItMoves(arena);

                Assert.That(arena.Time - departure, Is.EqualTo(firstTile + 2f).Within(0.07f), $"trajet de {length}");
            }
        }

        [Test]
        public void WanderPauseResumesAfterAPursuit()
        {
            Arena arena = OpenArena("goblin");
            arena.Run(1.5f);
            arena.Player = Center + new TileVector(6f, 0f);
            arena.Run(1f);
            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Chase));
            arena.PlayerAlive = false;

            Assert.That(TimeUntilItMoves(arena), Is.EqualTo(0.5f).Within(0.04f));
        }

        [Test]
        public void RabbitIgnoresThePlayer()
        {
            Arena arena = OpenArena("rabbit");
            arena.Player = Center;

            arena.Run(10f);

            Assert.That(arena.States, Is.EqualTo(new[] { MonsterState.Wander }));
            Assert.That(arena.TotalDamage, Is.EqualTo(0));
        }

        // BUG-14 : même au contact, et même quand la ligne de fuite est murée.
        [TestCase(0f)]
        [TestCase(0.3f)]
        [TestCase(5f)]
        public void HornedRabbitRunsAway(float distance)
        {
            Arena arena = OpenArena("rabbit-horned");
            arena.Player = Center - new TileVector(distance, 0f);

            Assert.That(arena.RunUntil(() => arena.Position.DistanceTo(arena.Player) > 8f, 4f), Is.True);
        }

        [Test]
        public void HornedRabbitFleesAlongAWall()
        {
            var rows = Enumerable.Repeat(new string('.', 12) + "#", 30).ToArray();
            var arena = new Arena("rabbit-horned", new TextGrid(rows), new TileVector(11.5f, 15.5f)) { Player = new TileVector(9.5f, 15.5f) };
            float closest = float.MaxValue;

            bool escaped = arena.RunUntil(
                () =>
                {
                    closest = Math.Min(closest, arena.Position.DistanceTo(arena.Player));
                    Assert.That(arena.IsInsideWall(), Is.False);
                    return arena.Position.DistanceTo(arena.Player) > 5f;
                },
                4f);

            Assert.That(escaped, Is.True);
            Assert.That(closest, Is.GreaterThan(1.2f));
        }

        // Sans cette règle, l'arc (8 tuiles) tuerait sans risque depuis l'extérieur de l'aggro (6,25).
        [TestCase("goblin")]
        [TestCase("ogre")]
        [TestCase("orc")]
        [TestCase("lucas")]
        public void HitFromAfarItComesForThePlayer(string id)
        {
            Arena arena = OpenArena(id);
            arena.Player = Center + new TileVector(8f, 0f);
            arena.Tick();
            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Wander));

            arena.Monster.ApplyDamage(12, new List<LootDrop>());
            arena.Tick();

            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Chase));
            Assert.That(arena.RunUntil(() => arena.TotalDamage > 0, 5f), Is.True);
        }

        [TestCase(8f)]
        [TestCase(1.5f)]
        public void HitBrownRabbitKeepsWandering(float distance)
        {
            Arena arena = OpenArena("rabbit");
            arena.Player = Center + new TileVector(distance, 0f);

            arena.Monster.ApplyDamage(1, new List<LootDrop>());
            arena.Run(5f);

            Assert.That(arena.Monster.IsAlive, Is.True);
            Assert.That(arena.States, Is.EqualTo(new[] { MonsterState.Wander }));
        }

        [Test]
        public void HitFromAfarTheHornedRabbitRunsAwayUpToItsLeash()
        {
            Arena arena = OpenArena("rabbit-horned");
            arena.Player = Center + new TileVector(8f, 0f);

            arena.Monster.ApplyDamage(12, new List<LootDrop>());
            arena.Tick();

            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Flee));
            Assert.That(arena.RunUntil(() => arena.Monster.State == MonsterState.Return, 5f), Is.True);
            Assert.That(arena.Position.X, Is.LessThan(Center.X - 5f));
            arena.States.Clear();
            Assert.That(arena.RunUntil(() => arena.Monster.State != MonsterState.Return, 5f), Is.True);
            arena.Run(1f);
            Assert.That(arena.States, Is.EqualTo(new[] { MonsterState.Return, MonsterState.Wander }));
        }

        [Test]
        public void ProvokedPursuitStopsAtTheLeash()
        {
            Arena arena = OpenArena("goblin");
            arena.Player = Center + new TileVector(8f, 0f);
            arena.PlayerVelocity = new TileVector(4f, 0f);
            arena.Monster.ApplyDamage(12, new List<LootDrop>());

            Assert.That(arena.RunUntil(() => arena.Monster.State == MonsterState.Return, 10f), Is.True);
            Assert.That(arena.Position.DistanceTo(Center), Is.EqualTo(10.42f).Within(0.2f));

            // Touché pendant le retour, il ne repart pas en poursuite.
            arena.Monster.ApplyDamage(12, new List<LootDrop>());
            arena.States.Clear();
            Assert.That(arena.RunUntil(() => arena.Monster.State != MonsterState.Return, 10f), Is.True);
            arena.Run(1f);
            Assert.That(arena.States, Is.EqualTo(new[] { MonsterState.Return, MonsterState.Wander }));
        }

        [Test]
        public void ProvocationEndsWithThePlayer()
        {
            Arena arena = OpenArena("goblin");
            arena.Player = Center + new TileVector(8f, 0f);
            arena.IsHeld = true;
            arena.Monster.ApplyDamage(1, new List<LootDrop>());
            arena.PlayerAlive = false;
            arena.Tick();
            arena.PlayerAlive = true;
            arena.Tick();
            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Wander));

            arena.Monster.ApplyDamage(0, new List<LootDrop>());
            arena.Tick();
            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Wander));
        }

        // Un mur arrête la poursuite avant la laisse, qui ne la termine donc jamais.
        [TestCase("goblin")]
        [TestCase("ogre")]
        [TestCase("orc")]
        [TestCase("lucas")]
        public void ProvocationEndsWhereTheWayToAGonePlayerDoes(string id)
        {
            Arena arena = OpenArenaCutByAWall(id);
            arena.Player = new TileVector(14.5f, 4.5f);
            arena.PlayerVelocity = new TileVector(6.25f, 0f);
            arena.Monster.ApplyDamage(12, new List<LootDrop>());

            Assert.That(arena.RunUntil(() => arena.Monster.State == MonsterState.Return, 5f), Is.True);
            Assert.That(arena.Position.X, Is.InRange(11f, 11.6f), "sur la dernière tuile avant le mur");

            Assert.That(arena.RunUntil(() => arena.Monster.State != MonsterState.Return, 5f), Is.True);
            Assert.That(arena.Position.DistanceTo(arena.Monster.SpawnPosition), Is.LessThan(2.1f));
            arena.Run(10f);
            Assert.That(
                arena.States, Is.EqualTo(new[] { MonsterState.Chase, MonsterState.Return, MonsterState.Wander }));
        }

        // Proche mais inaccessible, le joueur est attendu ; la provocation ne finit qu'à son départ.
        [Test]
        public void ProvokedItWaitsForANearbyPlayerOutOfReach()
        {
            Arena arena = OpenArenaCutByAWall("goblin");
            arena.Player = new TileVector(14.5f, 4.5f);
            arena.Monster.ApplyDamage(12, new List<LootDrop>());

            arena.Run(20f);
            MonsterIntent intent = arena.Tick();

            Assert.That(arena.States, Is.EqualTo(new[] { MonsterState.Chase }));
            Assert.That(arena.Position.X, Is.EqualTo(11.5f).Within(0.1f));
            Assert.That(intent.Velocity.IsZero, Is.True);
            Assert.That(intent.Facing, Is.EqualTo(MonsterFacing.Right));

            arena.PlayerVelocity = new TileVector(6.25f, 0f);
            Assert.That(arena.RunUntil(() => arena.Monster.State == MonsterState.Return, 5f), Is.True);
            Assert.That(arena.Player.X - arena.Position.X, Is.GreaterThan(8.33f));
        }

        [Test]
        public void ProvokedItTakesTheWayAroundToAPlayerOutOfSight()
        {
            Arena arena = OpenArenaCutByAWall("goblin", lastRow: "....................................");
            arena.Player = new TileVector(14.5f, 4.5f);
            arena.Monster.ApplyDamage(12, new List<LootDrop>());

            Assert.That(arena.RunUntil(() => arena.TotalDamage > 0, 10f), Is.True);
            Assert.That(arena.States, Is.EqualTo(new[] { MonsterState.Chase, MonsterState.Attack }));
        }

        // Hors du cadre, la fin de la provocation l'endort ; il finit de rentrer quand le cadre revient.
        [Test]
        public void OffScreenAGonePlayerNoLongerKeepsItAwake()
        {
            Arena arena = OpenArenaCutByAWall("goblin");
            arena.Player = new TileVector(20.5f, 4.5f);
            arena.Camera = new TileVector(500f, 500f);
            arena.Monster.ApplyDamage(12, new List<LootDrop>());

            Assert.That(arena.RunUntil(() => arena.Monster.State == MonsterState.Return, 5f), Is.True);
            TileVector asleep = arena.Position;
            arena.Run(10f);
            Assert.That(arena.Position.DistanceTo(asleep), Is.LessThan(0.2f));

            arena.Camera = arena.Monster.SpawnPosition;
            Assert.That(arena.RunUntil(() => arena.Monster.State == MonsterState.Wander, 5f), Is.True);
            Assert.That(arena.Position.DistanceTo(arena.Monster.SpawnPosition), Is.LessThan(2.1f));
        }

        // Un autre monstre, figé hors du cadre, peut lui barrer la route sans fin.
        [Test]
        public void ProvocationEndsWhenItsWayToAGonePlayerIsBarred()
        {
            Arena arena = OpenArenaCutByAWall("goblin");
            arena.Player = new TileVector(20.5f, 4.5f);
            arena.Monster.ApplyDamage(12, new List<LootDrop>());
            Assert.That(arena.RunUntil(() => arena.Position.X > 9f, 5f), Is.True);

            arena.IsHeld = true;
            Assert.That(arena.RunUntil(() => arena.Monster.State == MonsterState.Return, 2f), Is.True);

            arena.IsHeld = false;
            Assert.That(arena.RunUntil(() => arena.Monster.State == MonsterState.Wander, 5f), Is.True);
            Assert.That(arena.Position.DistanceTo(arena.Monster.SpawnPosition), Is.LessThan(2.1f));
        }

        // Coincé avant sa laisse, il n'a plus rien à fuir une fois le joueur loin.
        [Test]
        public void CorneredHornedRabbitGoesHomeOnceThePlayerIsGone()
        {
            Arena arena = OpenArenaCutByAWall("rabbit-horned");
            arena.Player = new TileVector(14.5f, 4.5f);
            arena.PlayerVelocity = new TileVector(6.25f, 0f);
            arena.Monster.ApplyDamage(12, new List<LootDrop>());

            Assert.That(arena.RunUntil(() => arena.Monster.State == MonsterState.Return, 10f), Is.True);
            Assert.That(arena.Position.X, Is.LessThan(2f));

            Assert.That(arena.RunUntil(() => arena.Monster.State != MonsterState.Return, 5f), Is.True);
            arena.Run(10f);
            Assert.That(
                arena.States, Is.EqualTo(new[] { MonsterState.Flee, MonsterState.Return, MonsterState.Wander }));
        }

        // Hors du cadre, il poursuit jusqu'à sa laisse, puis dort ; il finit de rentrer quand le cadre revient.
        [Test]
        public void ProvokedOffScreenItComesUpToItsLeash()
        {
            Arena arena = OpenArena("goblin");
            arena.Player = Center + new TileVector(14f, 0f);
            arena.Camera = new TileVector(500f, 500f);
            arena.Monster.ApplyDamage(12, new List<LootDrop>());

            arena.Run(10f);

            Assert.That(arena.States, Is.EqualTo(new[] { MonsterState.Chase, MonsterState.Return }));
            Assert.That(arena.Position.DistanceTo(Center), Is.EqualTo(10.42f).Within(0.2f));

            // Le retour, suspendu et non oublié, reprend avec le cadre, même près du joueur.
            arena.Camera = Center;
            Assert.That(arena.RunUntil(() => arena.Monster.State != MonsterState.Return, 5f), Is.True);
            Assert.That(arena.Position.DistanceTo(Center), Is.LessThan(2.1f));
            Assert.That(
                arena.States, Is.EqualTo(new[] { MonsterState.Chase, MonsterState.Return, MonsterState.Wander }));
        }

        [Test]
        public void HitOffScreenTheBrownRabbitStaysFrozen()
        {
            Arena arena = OpenArena("rabbit");
            arena.Camera = new TileVector(500f, 500f);
            arena.Monster.ApplyDamage(1, new List<LootDrop>());

            arena.Run(10f);

            Assert.That(arena.Position, Is.EqualTo(Center));
        }

        [Test]
        public void IgnoresADeadPlayer()
        {
            Arena arena = OpenArena("lucas");
            arena.Player = Center + new TileVector(1f, 0f);
            arena.PlayerAlive = false;

            arena.Run(3f);

            Assert.That(arena.TotalDamage, Is.EqualTo(0));
            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Wander));
        }

        [Test]
        public void IsFrozenOutsideTheActiveArea()
        {
            Arena arena = OpenArena("goblin");
            arena.CameraSize = new TileVector(20f, 11.25f);
            arena.Player = Center + new TileVector(1f, 0f);
            arena.Camera = Center + new TileVector(13.1f, 0f);
            arena.Run(5f, intent => Assert.That(intent.Velocity.IsZero && intent.Damage == 0, Is.True));

            arena.Camera = Center + new TileVector(12.9f, 0f);

            Assert.That(arena.Tick().AttackStarted, Is.True);
        }

        // Image de 11,25 tuiles de haut et 3 tuiles autour : la limite est à 8,625 tuiles du centre.
        [TestCase(1f)]
        [TestCase(-1f)]
        public void IsFrozenAboveAndBelowTheActiveArea(float side)
        {
            Arena arena = OpenArena("goblin");
            arena.CameraSize = new TileVector(20f, 11.25f);
            arena.Player = Center + new TileVector(1f, 0f);
            arena.Camera = Center + new TileVector(0f, side * 8.7f);
            arena.Run(5f, intent => Assert.That(intent.Velocity.IsZero && intent.Damage == 0, Is.True));

            arena.Camera = Center + new TileVector(0f, side * 8.5f);

            Assert.That(arena.Tick().AttackStarted, Is.True);
        }

        [Test]
        public void GoblinEarDropsHalfOfTheTime()
        {
            Arena arena = OpenArena("goblin");
            var loot = new List<LootDrop>();
            arena.Random.Fixed = 0.49;
            Assert.That(arena.Monster.ApplyDamage(49, loot), Is.False);
            Assert.That(loot, Is.Empty);
            Assert.That(arena.Monster.ApplyDamage(5, loot), Is.True);
            Assert.That(loot.Select(drop => drop.ItemId), Is.EqualTo(new[] { "peau-gobelin", "oreille-gobelin" }));
            Assert.That(arena.Monster.ApplyDamage(5, loot), Is.False);
            Assert.That(loot.Count, Is.EqualTo(2));

            arena.Monster.Reset();
            loot.Clear();
            arena.Random.Fixed = 0.5;
            arena.Monster.ApplyDamage(50, loot);
            Assert.That(loot.Select(drop => drop.ItemId), Is.EqualTo(new[] { "peau-gobelin" }));
        }

        [Test]
        public void RespawnsAfterTheDelayOnceOffScreen()
        {
            Arena arena = OpenArena("goblin");
            arena.Player = Center + new TileVector(5f, 0f);
            arena.Run(1f);
            arena.Monster.ApplyDamage(50, new List<LootDrop>());
            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.Dead));

            arena.Run(130f, intent => Assert.That(intent.Respawned || intent.Damage > 0 || !intent.Velocity.IsZero, Is.False));
            Assert.That(arena.Monster.State, Is.EqualTo(MonsterState.AwaitingRespawn));

            arena.Camera = new TileVector(500f, 500f);
            Assert.That(arena.Tick().Respawned, Is.True);
            Assert.That(arena.Monster.Health, Is.EqualTo(50));
            Assert.That(arena.Position, Is.EqualTo(arena.Monster.SpawnPosition));
        }

        [Test]
        public void DoesNotRespawnBeforeTheDelay()
        {
            Arena arena = OpenArena("goblin");
            arena.Camera = new TileVector(500f, 500f);
            arena.Monster.ApplyDamage(50, new List<LootDrop>());

            arena.Run(119f);
            Assert.That(arena.Monster.IsAlive, Is.False);

            arena.Run(2f);
            Assert.That(arena.Monster.IsAlive, Is.True);
        }

        [Test]
        public void SpawnInsideAnObstacleMovesToTheNearestFreeTile()
        {
            var arena = new Arena("goblin", new TextGrid("....", "##..", "##.."), new TileVector(1.7f, 0.5f));

            Assert.That(arena.Monster.SpawnPosition, Is.EqualTo(new TileVector(2.5f, 0.5f)));
        }

        [Test]
        public void TicksDoNotAllocate()
        {
            Arena[] arenas = { MazeArena("goblin"), MazeArena("rabbit"), MazeArena("rabbit-horned") };
            var frames = new[]
            {
                new MonsterFrame(new TileVector(5.5f, 5.5f), new TileVector(0.6f, 0.4f), true, Center, new TileVector(99f, 99f), 3f),
                new MonsterFrame(new TileVector(1.5f, 1.5f), new TileVector(0.6f, 0.4f), true, Center, new TileVector(99f, 99f), 3f),
            };

            // Les autres fils de l'éditeur allouent aussi : une seule mesure propre suffit à conclure.
            long smallest = long.MaxValue;
            for (int attempt = 0; attempt < 10 && smallest > 0; attempt++)
            {
                int collections = GC.CollectionCount(0);
                long before = GC.GetTotalMemory(false);
                for (int i = 0; i < 20000; i++)
                {
                    foreach (Arena arena in arenas)
                    {
                        MonsterIntent intent = arena.Monster.Tick(MonsterTestKit.Step, arena.Position, frames[i / 200 % 2]);
                        arena.Position += intent.Velocity * MonsterTestKit.Step;
                    }
                }

                if (GC.CollectionCount(0) == collections)
                {
                    smallest = Math.Min(smallest, GC.GetTotalMemory(false) - before);
                }
            }

            // Un seul objet par pas pèserait plus de 1 Mo.
            Assert.That(smallest, Is.LessThan(100_000));
        }

        private static Arena MazeArena(string id) => new Arena(
            id,
            new TextGrid("###########", "#...#.....#", "#.#.#.###.#", "#.#...#...#", "#.#####.###", "#.........#", "###########"),
            new TileVector(1.5f, 5.5f));

        private static Arena OpenArena(string id) => new Arena(id, TextGrid.Open(61, 61), Center);

        /// <summary>Un mur en x = 12, à 6 tuiles de l'apparition ; <paramref name="lastRow"/> peut le percer.</summary>
        private static Arena OpenArenaCutByAWall(string id, string lastRow = "............#.......................")
        {
            var rows = new string[9];
            Array.Fill(rows, "............#.......................");
            rows[8] = lastRow;
            return new Arena(id, new TextGrid(rows), new TileVector(5.5f, 4.5f));
        }

        private static float TimeUntilItMoves(Arena arena)
        {
            float start = arena.Time;
            while (arena.Tick().Velocity.IsZero)
            {
                Assert.That(arena.Time - start, Is.LessThan(10f), "le monstre ne repart pas");
            }

            return arena.Time - start;
        }

        /// <summary>Il s'arrête au moins 1 s en tout pendant ce temps, et jamais avec l'image de course.</summary>
        private static void AssertStandsStill(Arena arena, float seconds, MonsterState state)
        {
            float still = 0f;
            arena.Run(seconds, intent =>
            {
                Assert.That(arena.Monster.State, Is.EqualTo(state));
                if (intent.Velocity.IsZero)
                {
                    still += MonsterTestKit.Step;
                    Assert.That(
                        intent.Animation, Is.Not.EqualTo(MonsterAnimation.Run), $"court sur place en {arena.Position}");
                }
            });

            Assert.That(still, Is.GreaterThan(1f));
        }

        private static void AssertStateAt(Arena arena, float distance, MonsterState expected)
        {
            arena.Player = Center + new TileVector(distance, 0f);
            arena.Tick();
            Assert.That(arena.Monster.State, Is.EqualTo(expected), $"à {distance} tuiles");
        }

        private static TileVector Direction(MonsterFacing facing)
        {
            switch (facing)
            {
                case MonsterFacing.Down:
                    return new TileVector(0f, -1f);
                case MonsterFacing.Up:
                    return new TileVector(0f, 1f);
                case MonsterFacing.Left:
                    return new TileVector(-1f, 0f);
                default:
                    return new TileVector(1f, 0f);
            }
        }
    }
}
