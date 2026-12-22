using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Monsters;

namespace RpgEmpire.Tests.EditMode.MonstersRuntime
{
    public sealed class MonsterCrowdTests
    {
        private const float Pixel = 1f / 48f;

        [Test]
        public void Pack_SurroundsThePlayerWithoutOverlappingOrTrembling()
        {
            var stage = new Stage(
                Maps.Open(20),
                Stage.At("goblin", 5f, 9f),
                Stage.At("goblin", 5f, 10f),
                Stage.At("goblin", 5f, 11f),
                Stage.At("ogre", 4f, 10f),
                Stage.At("orc", 6f, 12f));
            stage.Target.BoxCenter = new TileVector(10f, 10f);
            stage.Run(6f);

            // Le jeu Java rejoué sur ce cas : 0 px en 3 s aussi, mais aucun des cinq n'arrive à frapper.
            TileVector[] last = stage.Simulation.Actors.Select(actor => actor.Position).ToArray();
            var walked = new float[last.Length];
            stage.Run(3f, () =>
            {
                for (int i = 0; i < last.Length; i++)
                {
                    walked[i] += stage[i].Position.DistanceTo(last[i]);
                    last[i] = stage[i].Position;
                    Assert.That(walked[i], Is.LessThan(2f * Pixel), $"le monstre {i} piétine");
                }
            });

            AssertApart(stage, 0.1f);
            foreach (MonsterActor actor in stage.Simulation.Actors)
            {
                Assert.That(actor.AttackCount, Is.GreaterThan(0), $"le monstre {actor.Id} n'a jamais pu attaquer");
            }
        }

        [Test]
        public void Superposed_MonstersSeparate()
        {
            var stage = new Stage(Maps.Open(20), Stage.At("goblin", 5f, 10f), Stage.At("goblin", 5f, 10f));

            stage.Run(1f);

            AssertApart(stage, 0.05f);
        }

        [Test]
        public void Chaser_GoesAroundAStandingMonster()
        {
            // Le lapin, immobile, est exactement entre le gobelin et le joueur.
            var stage = new Stage(Maps.Open(20), Stage.At("goblin", 5.5f, 10.5f), Stage.At("rabbit", 7.5f, 10.5f));
            stage.Target.BoxCenter = new TileVector(10.5f, 10.5f);

            Assert.That(stage.RunUntil(() => stage.Target.Hits.Count > 0, 5f), Is.True);
        }

        [Test]
        public void ReturningMonster_PassesAStandingOneInACorridor()
        {
            var stage = new Stage(
                Maps.FromRows("####################", "#..................#", "####################"),
                Stage.At("goblin", 1.5f, 1.5f),
                Stage.At("rabbit", 7.5f, 1.5f))
            {
                Camera = new TileVector(10f, 1f),
            };

            // Le gobelin est attiré au bout du couloir, puis le joueur disparaît : il doit rentrer.
            for (float x = 5f; x < 17f && stage[0].State != MonsterState.Return; x += 0.02f)
            {
                stage.Target.BoxCenter = new TileVector(x, 1.5f);
                stage.Step();
            }

            stage.Target.BoxCenter = FakeTarget.Far;
            Assert.That(stage[0].Position.X, Is.GreaterThan(8f), "le gobelin doit avoir dépassé le lapin");
            Assert.That(stage.RunUntil(() => stage[0].Position.X < 4f, 15f), Is.True);
        }

        // Un joueur immobile sur la route du retour : le monstre passe à côté, sans l'attaquer ni le traverser.
        [Test]
        public void ReturningMonster_GoesAroundAStandingPlayer(
            [Values("goblin", "orc", "rabbit-horned")] string id,
            [Values(0, 10, 45, 80, 90, 180, 225, 270)] int degrees,
            [Values(-0.7f, -0.35f, 0f, 0.35f, 0.7f)] float offset,
            [Values(2.2f, 5f)] float playerDistance)
        {
            var home = new TileVector(30f, 30f);
            float angle = degrees * MathF.PI / 180f;
            var away = new TileVector(MathF.Cos(angle), MathF.Sin(angle));
            var aside = new TileVector(-away.Y, away.X);
            var stage = new Stage(Maps.Open(60), Stage.At(id, home.X, home.Y)) { Camera = home };
            DriveAway(stage, home, away);
            int attacks = stage[0].AttackCount;
            stage.Target.BoxCenter = home + (away * playerDistance) + (aside * offset);

            float walked = 0f;
            float closest = float.MaxValue;
            for (int i = 0; i < 10 * 60 && stage[0].State == MonsterState.Return; i++)
            {
                TileVector before = stage[0].Position;
                closest = Math.Min(closest, before.DistanceTo(home));
                Assert.That(stage[0].AttackCount, Is.EqualTo(attacks), "n'attaque pas pendant le retour");
                stage.Step();
                walked += stage[0].Position.DistanceTo(before);
                Assert.That(stage.TouchesPlayer(), Is.False);
            }

            Assert.That(closest, Is.LessThanOrEqualTo(2f), $"arrêté en {stage[0].Position}");
            Assert.That(walked, Is.LessThan(12f), "au plus court : 8,4 tuiles et un pas de côté");
        }

        [Test]
        public void ReturningMonster_TurnsBackWhenAWallClosesOneSideOfThePlayer([Values(6.2f, 5.8f)] float playerRow)
        {
            // Le joueur touche presque le mur du haut : le passage n'existe que par le bas.
            var wall = new RectangleShape(TileRect.FromBounds(0, 7, 30, 8));
            var map = new CollisionMap(TileRect.FromBounds(0, 0, 30, 20), new CollisionShape[] { wall });
            var stage = new Stage(map, Stage.At("goblin", 5.5f, 6f)) { Camera = new TileVector(10f, 6f) };
            DriveAway(stage, new TileVector(5.5f, 6f), new TileVector(1f, 0f));
            stage.Target.BoxCenter = new TileVector(10.5f, playerRow);

            Assert.That(stage.RunUntil(() => stage[0].State != MonsterState.Return, 10f), Is.True);
        }

        // MOB-15 : attiré derrière un mur, il en fait le tour au lieu de rester collé contre.
        [Test]
        public void ReturningMonster_ComesHomeFromBehindAWall()
        {
            Stage stage = LuredBehindAWall();
            stage.Target.BoxCenter = FakeTarget.Far;

            Assert.That(stage.RunUntil(() => stage[0].State != MonsterState.Return, 15f), Is.True);
            Assert.That(stage[0].Position.DistanceTo(new TileVector(6.5f, 2.5f)), Is.LessThan(2.1f));
        }

        [Test]
        public void ReturningMonster_GoesAroundAPlayerStandingOnItsPath()
        {
            // Le chemin du retour contourne la pointe du mur, exactement là où se tient le joueur.
            Stage stage = LuredBehindAWall();
            TileVector corner = stage[0].RemainingPath[0];
            Assert.That(stage[0].RemainingPath.Length, Is.GreaterThan(1), "le retour passe par la pointe du mur");
            stage.Target.BoxCenter = corner;

            Assert.That(stage.RunUntil(() => stage[0].State != MonsterState.Return, 15f), Is.True);
        }

        // Il a commencé à traverser un voisin en rentrant ; dès qu'il se bat, il doit s'en écarter.
        [Test]
        public void MonsterThatStartsFighting_NoLongerPassesThroughOthers()
        {
            var stage = new Stage(Maps.Open(20), Stage.At("goblin", 5f, 10f), Stage.At("goblin", 5f, 10f));
            stage.Target.BoxCenter = new TileVector(9f, 10f);
            typeof(MonsterActor)
                .GetProperty("IsPassingThrough", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(stage[0], true);

            stage.Run(4f);

            Assert.That(stage[0].AttackCount + stage[1].AttackCount, Is.GreaterThan(0));
            AssertApart(stage, 0.1f);
        }

        [Test]
        public void Monster_NeverEntersThePlayer()
        {
            var stage = new Stage(
                Maps.Open(20), new SeededRandom(7), Stage.At("rabbit", 9f, 10f), Stage.At("rabbit", 11f, 10f));
            stage.Target.BoxCenter = new TileVector(10f, 10f);

            stage.Run(60f, () => Assert.That(stage.TouchesPlayer(), Is.False));
        }

        [Test]
        public void Monster_LeavesAPlayerWhoAppearsOnIt()
        {
            var stage = new Stage(Maps.Open(20), Stage.At("rabbit", 10f, 10f), Stage.At("goblin", 10.2f, 9.9f));
            stage.Target.BoxCenter = new TileVector(10.1f, 10f);

            Assert.That(stage.RunUntil(() => !stage.TouchesPlayer(), 1f), Is.True);
        }

        // Les obstacles de la vraie carte ne suivent pas la grille : un mur partiel arrête le monstre à son bord.
        [Test]
        public void PartialObstacle_IsNeverEntered()
        {
            var wall = new RectangleShape(TileRect.FromBounds(6.3, 2.4, 6.7, 6.6));
            var map = new CollisionMap(TileRect.FromBounds(0, 0, 14, 9), new CollisionShape[] { wall });
            var stage = new Stage(
                map, Stage.At("goblin", 3.5f, 4.5f), Stage.At("orc", 4.5f, 5.5f), Stage.At("ogre", 4.5f, 3.5f));
            stage.Target.BoxCenter = new TileVector(7.2f, 4.5f);

            stage.Run(10f, () => AssertOutsideWalls(stage));

            Assert.That(stage.Simulation.Actors.All(actor => actor.AttackCount > 0), Is.True);
        }

        [Test]
        public void Pack_TurnsAroundAWallWithoutEnteringIt()
        {
            var stage = new Stage(
                Maps.FromRows(
                    "..............",
                    "..............",
                    "......#.......",
                    "......#.......",
                    "......#.......",
                    "......#.......",
                    "......#.......",
                    "..............",
                    ".............."),
                Stage.At("goblin", 3.5f, 4.5f),
                Stage.At("goblin", 4.5f, 4.5f),
                Stage.At("goblin", 4.5f, 5.5f),
                Stage.At("goblin", 3.5f, 3.5f));
            stage.Target.BoxCenter = new TileVector(8.5f, 4.5f);

            bool allAttacked = stage.RunUntil(
                () =>
                {
                    AssertOutsideWalls(stage);
                    return stage.Simulation.Actors.All(actor => actor.AttackCount > 0);
                },
                20f);

            Assert.That(allAttacked, Is.True);
        }

        internal static void AssertOutsideWalls(Stage stage)
        {
            foreach (MonsterActor actor in stage.Simulation.Actors)
            {
                if (stage.IsInWall(actor))
                {
                    Assert.Fail($"{actor.Definition.Id} {actor.Id} est dans un mur en {actor.Position}");
                }
            }
        }

        /// <summary>Un gobelin qui prend le chemin du retour, séparé de chez lui, en (6,5 ; 2,5), par un mur.</summary>
        private static Stage LuredBehindAWall()
        {
            var stage = new Stage(
                Maps.FromRows(
                    "....................",
                    "....................",
                    "....................",
                    "....................",
                    "..........#.........",
                    "..........#.........",
                    "..........#.........",
                    "..........#.........",
                    "..........#.........",
                    "..........#........."),
                Stage.At("goblin", 6.5f, 2.5f));
            foreach (TileVector lure in new[]
            {
                new TileVector(8.5f, 7.5f), new TileVector(13.5f, 7.5f),
                new TileVector(16.5f, 4.5f), new TileVector(18.5f, 1.5f),
            })
            {
                stage.Target.BoxCenter = lure;
                stage.RunUntil(
                    () => stage[0].State == MonsterState.Return || stage[0].Position.DistanceTo(lure) < 1.5f, 8f);
            }

            Assert.That(stage.RunUntil(() => stage[0].State == MonsterState.Return, 5f), Is.True, "trop loin de chez lui");
            return stage;
        }

        /// <summary>
        /// Éloigne le monstre de chez lui jusqu'à ce qu'il rentre : le joueur l'attire, ou le chasse s'il fuit.
        /// </summary>
        private static void DriveAway(Stage stage, TileVector home, TileVector away)
        {
            bool flees = stage[0].Definition.Behaviour == MonsterBehaviour.Flee;
            for (int i = 0; i < 20 * 60 && stage[0].State != MonsterState.Return; i++)
            {
                stage.Target.BoxCenter = stage[0].Position + (away * (flees ? -1.5f : 3f));
                stage.Step();
            }

            Assert.That(stage[0].State, Is.EqualTo(MonsterState.Return));
            TileVector offset = stage[0].Position - home;
            Assert.That((offset.X * away.Y) - (offset.Y * away.X), Is.Zero.Within(flees ? 4f : 0.1f), "parti tout droit");
        }

        private static void AssertApart(Stage stage, float tolerance)
        {
            for (int i = 0; i < stage.Simulation.Actors.Count; i++)
            {
                for (int j = i + 1; j < stage.Simulation.Actors.Count; j++)
                {
                    float contact = (stage[i].Definition.BoxSize.X + stage[j].Definition.BoxSize.X) * 0.5f;
                    float distance = stage[i].Position.DistanceTo(stage[j].Position);
                    Assert.That(distance, Is.GreaterThan(contact - tolerance), $"{i} et {j}");
                }
            }
        }
    }
}
