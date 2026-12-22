using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.World;

namespace RpgEmpire.Tests.EditMode.MonstersRuntime
{
    public sealed class MonsterSimulationTests
    {
        [Test]
        public void Chase_ReachesThePlayerAndHits()
        {
            var stage = new Stage(Maps.Open(20), Stage.At("goblin", 5f, 10f));
            stage.Target.BoxCenter = new TileVector(9f, 10f);
            int started = 0;
            stage.Simulation.AttackStarted += _ => started++;

            Assert.That(stage.RunUntil(() => stage.Target.Hits.Count == 2, 6f), Is.True);

            Assert.That(stage.Target.Hits, Is.EqualTo(new[] { 10, 10 }));
            Assert.That(started, Is.EqualTo(2));
            Assert.That(stage[0].AttackCount, Is.EqualTo(2));
            Assert.That(stage[0].Facing, Is.EqualTo(MonsterFacing.Right));
        }

        [Test]
        public void Position_IsInterpolatedBetweenSteps()
        {
            var stage = new Stage(Maps.Open(20), Stage.At("goblin", 5f, 10f));
            stage.Target.BoxCenter = new TileVector(10f, 10f);
            stage.Run(0.5f);
            float step = 3.125f * FixedStepClock.StepSeconds;

            Assert.That(stage[0].PositionAt(1f), Is.EqualTo(stage[0].Position));
            Assert.That(stage[0].Position.X - stage[0].PositionAt(0f).X, Is.EqualTo(step).Within(0.001f));
            Assert.That(stage[0].Position.X - stage[0].PositionAt(0.5f).X, Is.EqualTo(step / 2f).Within(0.001f));
        }

        [Test]
        public void OffScreen_IsFrozenBeyondThreeTiles()
        {
            var stage = new Stage(Maps.Open(40), Stage.At("goblin", 15f, 10f))
            {
                Camera = new TileVector(5f, 10f),
                CameraSize = new TileVector(10f, 10f),
            };
            stage.Target.BoxCenter = new TileVector(17f, 10f);
            stage.Run(1f);
            AssertAt(stage[0].Position, 15f, 10f);

            stage.Camera = new TileVector(7.5f, 10f);
            stage.Run(1f);
            Assert.That(stage[0].Position.X, Is.GreaterThan(15.5f));
        }

        [Test]
        public void Damage_KillsOnceWithTypedLoot()
        {
            var stage = new Stage(Maps.Open(20), Stage.At("Goblin", 5f, 10f));
            ((MonsterDeath Death, int Health)?, int) seen = (null, 0);
            stage.Simulation.Died += death => seen = ((death, stage[0].Health), seen.Item2 + 1);
            var losses = new List<int>();
            stage.Simulation.Damaged += (_, lost) => losses.Add(lost);

            Assert.That(stage.Simulation.Damage(0, 30), Is.EqualTo(30));
            Assert.That(stage.Simulation.Damage(0, 30), Is.EqualTo(20));
            Assert.That(stage.Simulation.Damage(0, 30), Is.Zero);

            Assert.That(losses, Is.EqualTo(new[] { 30, 20 }));
            Assert.That(seen.Item2, Is.EqualTo(1));
            MonsterDeath death = seen.Item1!.Value.Death;
            Assert.That(death.TypeId, Is.EqualTo("goblin"));
            AssertAt(death.Position, 5f, 10f);
            Assert.That(stage.Loot.Select(drop => drop.ItemId), Is.EqualTo(new[] { "peau-gobelin" }));
        }

        [Test]
        public void Dead_RespawnsAfterTwoMinutesOffScreenOnly()
        {
            var stage = new Stage(Maps.Open(60), Stage.At("goblin", 5f, 10f)) { CameraSize = new TileVector(10f, 10f) };
            stage.Simulation.Damage(0, 999);
            stage.Run(130f);
            Assert.That(stage[0].IsAlive, Is.False);

            stage.Camera = new TileVector(40f, 40f);
            stage.Run(1f);
            Assert.That(stage[0].IsAlive, Is.True);
            Assert.That(stage[0].Health, Is.EqualTo(50));
        }

        [Test]
        public void ResetAll_BringsEveryoneBackWithoutInterpolation()
        {
            var stage = new Stage(Maps.Open(20), Stage.At("goblin", 5f, 10f), Stage.At("rabbit", 15f, 15f));
            stage.Target.BoxCenter = new TileVector(9f, 10f);
            stage.Run(1f);
            stage.Simulation.Damage(1, 999);

            stage.Simulation.ResetAll();

            AssertAt(stage[0].PositionAt(0f), 5f, 10f);
            AssertAt(stage[0].Position, 5f, 10f);
            Assert.That(stage[1].IsAlive, Is.True);
        }

        [Test]
        public void PlayerDeath_CanResetEverythingDuringTheHit()
        {
            var stage = new Stage(Maps.Open(20), Stage.At("ogre", 9f, 10f), Stage.At("ogre", 11f, 10f));
            stage.Target.BoxCenter = new TileVector(10f, 10f);
            stage.Target.OnHit = stage.Simulation.ResetAll;

            stage.RunUntil(() => stage.Target.Hits.Count > 0, 3f);

            Assert.That(stage.Target.Hits.Count, Is.EqualTo(1), "le second coup vise un joueur déjà réapparu");
            AssertAt(stage[0].Position, 9f, 10f);
            AssertAt(stage[1].Position, 11f, 10f);
        }

        // L'image s'arrête plus près des pieds vers le bas : à 8,4 tuiles l'arc touche encore, hors de la zone active.
        [Test]
        public void HitBelowTheImage_BringsTheMonsterToThePlayer()
        {
            var feet = new TileVector(20.5f, 20.5f);
            MapPosition focus = PlayerPlacement.CameraFocus(new MapPosition(feet.X, feet.Y));
            var stage = new Stage(Maps.Open(40), Stage.At("goblin", feet.X, feet.Y - 8.4f))
            {
                Camera = new TileVector(focus.X, focus.Row),
                CameraSize = new TileVector(
                    WorldCamera.ImageWidth / (float)MapPosition.PixelsPerTile,
                    WorldCamera.ImageHeight / (float)MapPosition.PixelsPerTile),
            };
            stage.Target.BoxCenter = feet;
            stage.Run(5f);
            Assert.That(stage[0].Position, Is.EqualTo(stage[0].SpawnPosition), "hors de la zone, il dort");

            stage.Simulation.Damage(0, 12);

            Assert.That(stage.RunUntil(() => stage.Target.Hits.Count > 0, 5f), Is.True);
        }

        [Test]
        public void HitFromAfar_BringsTheMonsterToThePlayer()
        {
            var stage = new Stage(Maps.Open(30), Stage.At("goblin", 5f, 10f));
            stage.Target.BoxCenter = new TileVector(13f, 10f);
            stage.Run(1f);
            Assert.That(stage[0].State, Is.EqualTo(MonsterState.Wander));

            stage.Simulation.Damage(0, 12);

            Assert.That(stage.RunUntil(() => stage.Target.Hits.Count > 0, 5f), Is.True);
        }

        private static void AssertAt(TileVector actual, float x, float y) =>
            Assert.That(actual.DistanceTo(new TileVector(x, y)), Is.LessThan(1e-4f), $"en {actual}");
    }
}
