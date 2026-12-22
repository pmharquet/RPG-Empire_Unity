using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.Combat
{
    /// <summary>
    /// Même scénario à plusieurs fréquences. Les appuis tombent sur des multiples de 1/6 s, instants
    /// communs à 6, 30, 60 et 144 images par seconde.
    /// </summary>
    public sealed class FrameRateIndependenceTests
    {
        private const int StepsPerSecond = 6;
        private const int DurationSteps = 60;
        private static readonly TileRect Body = PlayerMetrics.HitboxAt(new TileVector(0f, -0.5f));

        [TestCase(6)]
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void SwordDealsTheSameDamage(int fps)
        {
            // Clic tous les 1/6 s pendant 10 s : deux coups par seconde, deux cibles à portée.
            var result = Simulate(fps, 0);
            Assert.That(result.Blows, Is.EqualTo(20));
            Assert.That(result.Damage, Is.EqualTo(new[] { 200, 200, 0 }));
        }

        [TestCase(6)]
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void PolearmDealsTheSameDamage(int fps)
        {
            var result = Simulate(fps, 1);
            Assert.That(result.Blows, Is.EqualTo(10));
            Assert.That(result.Damage, Is.EqualTo(new[] { 150, 150, 0 }));
        }

        [TestCase(6)]
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void BowDealsTheSameDamage(int fps)
        {
            // Recharge de 2,2 s, donc un tir tous les 14/6 s : 0, 14, 28, 42 et 56 sixièmes.
            // Le dernier est lâché après la fin du scénario.
            var result = Simulate(fps, 2);
            Assert.That(result.Blows, Is.EqualTo(5));
            Assert.That(result.Damage, Is.EqualTo(new[] { 48, 0, 0 }));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void MovementAroundAnAttackIsTheSame(int fps)
        {
            var player = new PlayerCombat(CombatTestData.LoadCatalog());
            var distance = 0f;
            for (var frame = 0; frame < fps * 2; frame++)
            {
                var input = new PlayerInput(new TileVector(1f, 0f), primaryPressed: frame == fps / 2);
                distance += player.Tick(1f / fps, input, Body).Displacement.X;
            }

            // 2 s de marche moins 0,3 s d'attaque.
            Assert.That(distance, Is.EqualTo(3.125f * 1.7f).Within(0.001f));
        }

        private static Result Simulate(int fps, int set)
        {
            var player = new PlayerCombat(CombatTestData.LoadCatalog());
            // Vers le bas : deux cibles côte à côte, celle de gauche dans l'axe, et une hors d'atteinte.
            var targets = new[]
            {
                new ArrowTarget(0, TileRect.FromSize(-0.3f, -1.4f, 0.6f, 0.6f)),
                new ArrowTarget(1, TileRect.FromSize(0.5f, -1.4f, 0.6f, 0.6f)),
                new ArrowTarget(2, TileRect.FromSize(4f, 4f, 0.6f, 0.6f))
            };
            var damage = new int[targets.Length];
            var arrows = new List<ArrowFlight>();
            var blows = 0;
            var framesPerStep = fps / StepsPerSecond;
            for (var frame = 0; frame < DurationSteps * framesPerStep; frame++)
            {
                var pressed = frame % framesPerStep == 0;
                var tick = player.Tick(1f / fps, new PlayerInput(primaryPressed: pressed, selectedSet: set), Body);
                blows += tick.StartedAttacks.Count;
                foreach (var attack in tick.ActiveAttacks)
                foreach (var target in targets.Where(target => attack.TryHit(target.Id, target.Bounds)))
                    damage[target.Id] += attack.Damage;

                arrows.AddRange(tick.ReleasedArrows);
                foreach (var arrow in arrows)
                    if (arrow.Advance(1f / fps, targets) == ArrowStatus.HitTarget)
                        damage[arrow.HitTargetId!.Value] += arrow.Damage;
                arrows.RemoveAll(arrow => arrow.Status != ArrowStatus.Flying);
            }

            return new Result(blows, damage);
        }

        private readonly struct Result
        {
            public Result(int blows, int[] damage)
            {
                Blows = blows;
                Damage = damage;
            }

            public int Blows { get; }
            public int[] Damage { get; }
        }
    }
}
