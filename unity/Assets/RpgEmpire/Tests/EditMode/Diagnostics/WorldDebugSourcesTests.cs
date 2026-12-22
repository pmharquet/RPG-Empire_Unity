using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App.DebugSources;
using RpgEmpire.Runtime.Diagnostics;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Tests.EditMode.Combat;
using RpgEmpire.Tests.EditMode.MonstersRuntime;
using RpgEmpire.Tests.EditMode.Player;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Diagnostics
{
    /// <summary>Ce que le mode debug montre d'une partie, sans moteur.</summary>
    public sealed class WorldDebugSourcesTests
    {
        private DebugCanvas _canvas = null!;

        [SetUp]
        public void SetUp()
        {
            _canvas = new DebugCanvas();
            _canvas.Begin(new MapArea(0f, 0f, 20f, 15f));
        }

        [Test]
        public void Player_IsShownWhereItIsDisplayed_WithItsCurrentHealth()
        {
            var health = new Health(100);
            PlayerSimulation player = PlayerAt(new TileVector(10f, 10f), health);
            player.Step(FixedStepClock.StepSeconds, new PlayerInput(new TileVector(1f, 0f)));
            health.TakeDamage(30);
            float alpha = 0f;
            var source = new PlayerDebugSource(player, "Aria", health, () => alpha);

            source.Draw(_canvas);
            Assert.That(Texts(), Is.EqualTo(new[] { "X: 10.00 Y: 10.00", "Health: 70/100", "Name: Aria [player]" }));

            alpha = 1f;
            _canvas.Begin(_canvas.View);
            source.Draw(_canvas);
            Assert.That(Texts()[0], Is.EqualTo("X: 10.05 Y: 10.00"));
        }

        [Test]
        public void PlayerAttack_ShowsItsHitboxAndDamage()
        {
            PlayerSimulation player = PlayerAt(new TileVector(10f, 10f), new Health(100));
            player.Step(FixedStepClock.StepSeconds, new PlayerInput(primaryPressed: true));
            ActiveAttack attack = player.CurrentAttack!;

            new PlayerDebugSource(player, "Aria", new Health(100), () => 1f).Draw(_canvas);

            Assert.That(Texts(), Has.Member($"ID: {attack.Definition.Id} Damage: {attack.Damage}"));
            Vector3[] zone = PointsOf(DebugPalette.Attack);
            Assert.That(zone, Has.Length.EqualTo(8));
            Assert.That(zone.Min(point => point.x), Is.EqualTo((float)attack.Hitbox.MinX).Within(1e-4f));
            Assert.That(zone.Max(point => point.z), Is.EqualTo((float)attack.Hitbox.MaxL).Within(1e-4f));
        }

        [Test]
        public void MonsterAttack_ShowsTheReachOfItsBlow()
        {
            var stage = new Stage(Maps.Open(20), Stage.At("goblin", 10f, 10f));
            stage.Target.BoxCenter = new TileVector(10f, 8.9f);
            Assert.That(stage.RunUntil(() => stage[0].Animation == MonsterAnimation.Attack, 2f), Is.True);
            MonsterDefinition goblin = stage[0].Definition;

            new MonsterDebugSource(stage.Simulation, () => 1f).Draw(_canvas);

            Assert.That(Texts(), Has.Member($"Health: {goblin.MaxHealth}/{goblin.MaxHealth}"));
            Assert.That(Texts(), Has.Member($"Name: {goblin.Name} [0]"));
            Assert.That(Texts(), Has.Member($"ID: 0 Damage: {goblin.Attack!.Damage}"));
            float left = PointsOf(DebugPalette.Attack).Min(point => point.x);
            Assert.That(
                left,
                Is.EqualTo(stage[0].Position.X - (goblin.BoxSize.X / 2f) - goblin.Attack.Range).Within(1e-3f));
        }

        [Test]
        public void Monster_ShowsItsPath_ThenNothingOnceDead()
        {
            CollisionMap map = Maps.FromRows(
                "..........",
                "..........",
                "....#.....",
                "....#.....",
                "....#.....",
                "....#.....",
                "....#.....",
                "....#.....",
                "..........",
                "..........");
            var stage = new Stage(map, Stage.At("goblin", 2.5f, 4.5f));
            stage.Target.BoxCenter = new TileVector(7f, 4.5f);
            Assert.That(stage.RunUntil(() => stage[0].RemainingPath.Length > 1, 2f), Is.True);
            var source = new MonsterDebugSource(stage.Simulation, () => 1f);

            source.Draw(_canvas);
            Vector3[] path = PointsOf(DebugPalette.Path);
            Assert.That(path, Has.Length.EqualTo(2 * stage[0].RemainingPath.Length));
            Assert.That(path[0].x, Is.EqualTo(stage[0].Position.X).Within(1e-4f));

            stage.Simulation.Damage(0, 999);
            _canvas.Begin(_canvas.View);
            source.Draw(_canvas);
            Assert.That(_canvas.Lines.Count, Is.Zero);
            Assert.That(Texts(), Is.Empty);
        }

        [Test]
        public void Map_ShowsEveryCollisionShape_AndNamedZones()
        {
            var collisions = new CollisionMap(TileRect.FromBounds(0, 0, 20, 15), new CollisionShape[]
            {
                new RectangleShape(TileRect.FromBounds(1, 1, 3, 2)),
                new ConvexPolygonShape(new[] { new TilePoint(5, 5), new TilePoint(8, 5), new TilePoint(5, 7) }),
                new EllipseShape(new TilePoint(12, 8), 2, 1)
            });
            var zones = new ZoneMap(new[]
            {
                new Zone("Port", new[] { new TilePoint(4, 4), new TilePoint(9, 4), new TilePoint(9, 9), new TilePoint(4, 9) })
            });

            new MapDebugSource(collisions, zones).Draw(_canvas);

            // Bords de la carte et rectangle : 4 côtés chacun ; triangle : 3 ; ellipse : 24.
            Vector3[] points = PointsOf(DebugPalette.Collision);
            Assert.That(points, Has.Length.EqualTo(2 * (4 + 4 + 3 + 24)));
            Assert.That(points.Count(point => point == new Vector3(5f, 0f, 7f)), Is.EqualTo(2), "sommet du triangle");
            Assert.That(PointsOf(DebugPalette.Zone), Has.Length.EqualTo(8));
            Assert.That(Texts(), Is.EqualTo(new[] { "Port" }));
        }

        private static PlayerSimulation PlayerAt(TileVector feet, Health health)
        {
            var walls = new FakeWalls();
            return new PlayerSimulation(
                new PlayerCombat(CombatTestData.LoadCatalog()), health, walls, walls, new FakeMonsters(), feet);
        }

        private string[] Texts() => _canvas.Labels.Select(label => label.Text).ToArray();

        private Vector3[] PointsOf(Color32 color)
        {
            IEnumerable<DebugVertex> drawn = _canvas.Lines.Vertices.Take(_canvas.Lines.Count);
            return drawn.Where(vertex => vertex.Color.Equals(color)).Select(vertex => vertex.Position).ToArray();
        }
    }
}
