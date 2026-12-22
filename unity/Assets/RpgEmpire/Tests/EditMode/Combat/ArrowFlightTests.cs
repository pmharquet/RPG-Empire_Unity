using System;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.Combat
{
    public sealed class ArrowFlightTests
    {
        private static readonly ArrowTarget[] NoTarget = new ArrowTarget[0];
        private ProjectileDefinition definition = null!;

        [SetUp]
        public void SetUp() => definition = CombatTestData.LoadCatalog().GetAttack("BOW_SHOOT1").Projectile!;

        [TestCase(Facing.Up, 0f, 8f)]
        [TestCase(Facing.Down, 0f, -8f)]
        [TestCase(Facing.Left, -8f, 0f)]
        [TestCase(Facing.Right, 8f, 0f)]
        public void StopsAtMaximumRange(Facing facing, float x, float y)
        {
            var arrow = Shoot(facing);
            Assert.That(arrow.Advance(0.25f, NoTarget), Is.EqualTo(ArrowStatus.Flying));
            Assert.That(arrow.Travelled, Is.EqualTo(4f).Within(CombatTestData.Tolerance));
            Assert.That(arrow.Advance(10f, NoTarget), Is.EqualTo(ArrowStatus.OutOfRange));
            Assert.That(arrow.Position, Is.EqualTo(new TileVector(x, y)));
            Assert.Throws<InvalidOperationException>(() => arrow.Advance(0.1f, NoTarget));
        }

        [TestCase(Facing.Up)]
        [TestCase(Facing.Down)]
        [TestCase(Facing.Left)]
        [TestCase(Facing.Right)]
        public void HitsTheNearestTargetWhateverTheListOrder(Facing facing)
        {
            var arrow = Shoot(facing);
            var targets = new[] { Target(1, facing, 5f), Target(2, facing, 3f), Target(3, facing, 4.5f) };
            Assert.That(arrow.Advance(1f, targets), Is.EqualTo(ArrowStatus.HitTarget));
            Assert.That(arrow.HitTargetId, Is.EqualTo(2));
            // Bord avant à 2,5 tuiles, moins le rayon.
            Assert.That(arrow.Travelled, Is.EqualTo(2.4f).Within(CombatTestData.Tolerance));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void NeverPassesThroughAThinTarget(int fps)
        {
            var arrow = Shoot(Facing.Right);
            var targets = new[] { new ArrowTarget(7, TileRect.FromSize(5.01f, -0.5f, 0.02f, 1f)) };
            while (arrow.Status == ArrowStatus.Flying) arrow.Advance(1f / fps, targets);
            Assert.That(arrow.HitTargetId, Is.EqualTo(7));
            Assert.That(arrow.Travelled, Is.EqualTo(4.91f).Within(CombatTestData.Tolerance));
        }

        [TestCase(0.59f, true)]
        [TestCase(0.61f, false)]
        [TestCase(-0.59f, true)]
        [TestCase(-0.61f, false)]
        public void LateralReachIsTheRadius(float offset, bool expected)
        {
            var arrow = Shoot(Facing.Right);
            arrow.Advance(1f, new[] { new ArrowTarget(1, TileRect.FromCenter(new TileVector(3f, offset), 1f, 1f)) });
            Assert.That(arrow.HitTargetId.HasValue, Is.EqualTo(expected));
        }

        [Test]
        public void IgnoresTargetsBehindOrOutOfRange()
        {
            var arrow = Shoot(Facing.Right);
            var targets = new[] { Target(1, Facing.Right, -2f), Target(2, Facing.Right, 8.7f) };
            Assert.That(arrow.Advance(1f, targets), Is.EqualTo(ArrowStatus.OutOfRange));
            Assert.That(arrow.HitTargetId, Is.Null);
        }

        [Test]
        public void HitsATargetInContactWithTheShooter()
        {
            var arrow = Shoot(Facing.Right);
            Assert.That(arrow.Advance(0.01f, new[] { Target(1, Facing.Right, 0.4f) }), Is.EqualTo(ArrowStatus.HitTarget));
            Assert.That(arrow.Travelled, Is.EqualTo(0f));
        }

        [TestCase(2f, ArrowStatus.HitObstacle, 2f)]
        [TestCase(4f, ArrowStatus.HitTarget, 2.4f)]
        public void FirstOfWallAndTargetStopsTheArrow(float wall, ArrowStatus expected, float travelled)
        {
            var arrow = Shoot(Facing.Right);
            Assert.That(arrow.Advance(1f, new[] { Target(1, Facing.Right, 3f) }, new Wall(wall)), Is.EqualTo(expected));
            Assert.That(arrow.Travelled, Is.EqualTo(travelled).Within(CombatTestData.Tolerance));
            Assert.That(arrow.HitTargetId.HasValue, Is.EqualTo(expected == ArrowStatus.HitTarget));
        }

        [Test]
        public void WaitsForItsLaunchDelay()
        {
            var arrow = new ArrowFlight(TileVector.Zero, Facing.Right, definition, 12, 0.1);
            arrow.Advance(0.05f, NoTarget);
            Assert.That(arrow.Travelled, Is.EqualTo(0f));
            arrow.Advance(0.1f, NoTarget);
            Assert.That(arrow.Travelled, Is.EqualTo(0.8f).Within(CombatTestData.Tolerance));
        }

        private ArrowFlight Shoot(Facing facing) => new ArrowFlight(TileVector.Zero, facing, definition, 12);

        private static ArrowTarget Target(int id, Facing facing, float distance)
            => new ArrowTarget(id, TileRect.FromCenter(facing.ToVector() * distance, 1f, 1f));

        /// <summary>Mur vertical à l'abscisse donnée, pour une flèche vers la droite.</summary>
        private sealed class Wall : IArrowObstacles
        {
            private readonly float x;

            public Wall(float x) => this.x = x;

            public bool TryGetContact(TileVector from, TileVector to, float radius, out float distance)
            {
                distance = x - from.X;
                return from.X <= x && to.X >= x;
            }
        }
    }
}
