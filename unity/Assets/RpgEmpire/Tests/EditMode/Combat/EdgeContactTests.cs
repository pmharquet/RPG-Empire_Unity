using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.Combat
{
    /// <summary>
    /// Flèche juste à sa portée maximale et attaque qui affleure un monstre, à un pas de flottant près. Les bords
    /// attendus sont recalculés en simple précision, celle des positions du combat.
    /// </summary>
    public sealed class EdgeContactTests
    {
        private const float MonsterSize = 1f;
        private const float BodyWidth = 30f / 48f;
        private const float BodyHeight = 20f / 48f;

        [TestCase(Facing.Up)]
        [TestCase(Facing.Down)]
        [TestCase(Facing.Left)]
        [TestCase(Facing.Right)]
        public void Arrow_HitsATargetUpToItsExactMaximumRange(Facing facing)
        {
            ProjectileDefinition projectile = CombatTestData.LoadCatalog().GetAttack("BOW_SHOOT1").Projectile!;
            var outcomes = new HashSet<bool>();
            foreach (TileVector origin in PositionsAcrossTheMap())
            {
                float from = IsVertical(facing) ? origin.Y : origin.X;
                float reach = projectile.Range + projectile.Radius;
                for (int step = -3; step <= 3; step++)
                {
                    // Coin de la cible du côté des petites coordonnées ; vers le bas ou la gauche, le bord
                    // atteint est l'opposé.
                    float corner = Step(IsForward(facing) ? from + reach : from - reach - MonsterSize, step);
                    float near = IsForward(facing)
                        ? (float)(corner - from)
                        : (float)(from - (float)(corner + MonsterSize));
                    bool expected = (float)(near - projectile.Radius) <= projectile.Range;
                    outcomes.Add(expected);

                    var arrow = new ArrowFlight(origin, facing, projectile, 12);
                    arrow.Advance(10f, new[] { new ArrowTarget(1, MonsterAt(facing, corner, origin)) });

                    Assert.That(arrow.HitTargetId.HasValue, Is.EqualTo(expected), $"départ {origin}, pas {step}");
                }
            }

            Assert.That(outcomes.Count, Is.EqualTo(2), "les deux issues doivent être vues");
        }

        [TestCase(Facing.Up)]
        [TestCase(Facing.Down)]
        [TestCase(Facing.Left)]
        [TestCase(Facing.Right)]
        public void Attack_GrazingAMonsterMisses_OneStepFurtherHits(Facing facing)
        {
            var outcomes = new HashSet<bool>();
            foreach (TileVector feet in PositionsAcrossTheMap())
            {
                ActiveAttack attack = Strike(feet, facing);
                float tip = TipOf(attack.Definition.HitboxDepth, feet, facing);
                for (int step = -3; step <= 3; step++)
                {
                    float corner = Step(IsForward(facing) ? tip : tip - MonsterSize, step);
                    bool expected = IsForward(facing) ? corner < tip : (float)(corner + MonsterSize) > tip;
                    outcomes.Add(expected);

                    bool hit = attack.TryHit(step, MonsterAt(facing, corner, feet));

                    Assert.That(hit, Is.EqualTo(expected), $"pieds {feet}, pas {step}");
                }
            }

            Assert.That(outcomes.Count, Is.EqualTo(2), "les deux issues doivent être vues");
        }

        /// <summary>Extrémité de l'attaque : milieu du corps, puis son bord avant, puis la profondeur de l'attaque.</summary>
        private static float TipOf(float depth, TileVector feet, Facing facing)
        {
            float half = IsVertical(facing) ? BodyHeight / 2f : BodyWidth / 2f;
            float start = IsVertical(facing) ? feet.Y : (float)(feet.X - (15f / 48f));
            float center = (float)(start + half);
            return IsForward(facing)
                ? (float)((float)(center + half) + depth)
                : (float)((float)(center - half) - depth);
        }

        private static ActiveAttack Strike(TileVector feet, Facing facing)
        {
            var player = new PlayerCombat(CombatTestData.LoadCatalog());
            player.Tick(0f, new PlayerInput(facing.ToVector()), PlayerMetrics.HitboxAt(feet));
            return player.Tick(0.01f, new PlayerInput(primaryPressed: true), PlayerMetrics.HitboxAt(feet))
                .ActiveAttacks.Single();
        }

        /// <summary>Monstre d'une tuile, dans l'axe, dont le coin est à cette coordonnée le long de l'axe.</summary>
        private static TileRect MonsterAt(Facing facing, float corner, TileVector origin) => IsVertical(facing)
            ? TileRect.FromSize(origin.X - (MonsterSize / 2f), corner, MonsterSize, MonsterSize)
            : TileRect.FromSize(corner, origin.Y - (MonsterSize / 2f), MonsterSize, MonsterSize);

        private static IEnumerable<TileVector> PositionsAcrossTheMap()
        {
            for (int pixel = 1009; pixel < 8600; pixel += 293)
            {
                yield return new TileVector(pixel / 48f, (9600 - pixel) / 48f);
            }
        }

        private static bool IsVertical(Facing facing) => facing == Facing.Up || facing == Facing.Down;

        private static bool IsForward(Facing facing) => facing == Facing.Up || facing == Facing.Right;

        /// <summary>Flottant positif voisin, à ce nombre de pas.</summary>
        private static float Step(float value, int steps) =>
            BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value) + steps);
    }
}
