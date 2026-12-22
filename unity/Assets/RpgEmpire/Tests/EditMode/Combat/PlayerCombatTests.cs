using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.Combat
{
    public sealed class PlayerCombatTests
    {
        // Pieds 24 px sous le centre du sprite, placé à l'origine.
        private static readonly TileRect Body = PlayerMetrics.HitboxAt(new TileVector(0f, -0.5f));
        private static readonly TileVector Right = new TileVector(1f, 0f);
        private static readonly PlayerInput Idle = default;
        private static readonly PlayerInput Primary = new PlayerInput(primaryPressed: true);
        private static readonly PlayerInput Secondary = new PlayerInput(secondaryPressed: true);

        private PlayerCombat player = null!;
        private List<string> started = null!;

        [SetUp]
        public void SetUp()
        {
            player = new PlayerCombat(CombatTestData.LoadCatalog());
            started = new List<string>();
        }

        [Test]
        public void StartsStandingFacingDownWithTheSword()
        {
            Assert.That(player.State, Is.EqualTo(PlayerState.Standing));
            Assert.That(player.Facing, Is.EqualTo(Facing.Down));
            Assert.That(player.Set.Primary.Id, Is.EqualTo("SW01"));
        }

        [TestCase(false, PlayerState.Walking, 3.125f)]
        [TestCase(true, PlayerState.Running, 6.25f)]
        public void FirstFrameMovesAtFullSpeed(bool run, PlayerState state, float speed)
        {
            var tick = Tick(0.1f, new PlayerInput(Right, run));
            Assert.That(player.State, Is.EqualTo(state));
            Assert.That(tick.Displacement.X, Is.EqualTo(speed * 0.1f).Within(CombatTestData.Tolerance));
            tick = Tick(0.1f, new PlayerInput(Right, !run));
            Assert.That(tick.Displacement.X, Is.EqualTo((9.375f - speed) * 0.1f).Within(CombatTestData.Tolerance));
        }

        [Test]
        public void DiagonalIsNotFasterAndFacesSideways()
        {
            var tick = Tick(1f, new PlayerInput(new TileVector(-1f, 1f)));
            Assert.That(tick.Displacement.Length, Is.EqualTo(3.125f).Within(CombatTestData.Tolerance));
            Assert.That(player.Facing, Is.EqualTo(Facing.Left));
            Tick(0.1f, Idle);
            Assert.That(player.State, Is.EqualTo(PlayerState.Standing));
            Assert.That(player.Facing, Is.EqualTo(Facing.Left));
        }

        [Test]
        public void AttackFreezesMovementThenGivesBackTheRestOfTheFrame()
        {
            var tick = Tick(0.2f, new PlayerInput(Right, primaryPressed: true));
            Assert.That(player.State, Is.EqualTo(PlayerState.Attacking));
            Assert.That(tick.Displacement, Is.EqualTo(TileVector.Zero));
            tick = Tick(0.2f, new PlayerInput(new TileVector(0f, 1f)));
            Assert.That(player.State, Is.EqualTo(PlayerState.Walking));
            Assert.That(player.Facing, Is.EqualTo(Facing.Up));
            Assert.That(tick.Displacement.Y, Is.EqualTo(0.3125f).Within(CombatTestData.Tolerance));
        }

        [Test]
        public void AttackUsesTheDirectionOfTheSameFrameAndKeepsIt()
        {
            Tick(0.1f, new PlayerInput(Right, primaryPressed: true));
            Tick(0.1f, new PlayerInput(new TileVector(-1f, 0f)));
            Assert.That(player.Facing, Is.EqualTo(Facing.Right));
            Assert.That(player.CurrentAttack!.Hitbox.X, Is.EqualTo(Body.Right).Within(CombatTestData.Tolerance));
        }

        [Test]
        public void SecondBlowIsQueuedDuringTheFirstAndExtraClicksAreIgnored()
        {
            for (var i = 0; i < 6; i++) Tick(0.1f, Primary);
            Assert.That(started, Is.EqualTo(new[] { "ONE_SLASH1", "ONE_SLASH2" }));
            Assert.That(player.State, Is.EqualTo(PlayerState.Standing));
        }

        [TestCase(0.1f, true)]
        [TestCase(0.49f, true)]
        [TestCase(0.5f, true)]
        [TestCase(0.51f, false)]
        public void SecondBlowIsPossibleHalfASecondAfterTheFirst(float delay, bool expected)
        {
            Tick(0.3f, Primary);
            Tick(delay, Idle);
            Tick(0.01f, Primary);
            Assert.That(started.Contains("ONE_SLASH2"), Is.EqualTo(expected));
        }

        [Test]
        public void ComboRestartsOnTheFirstBlowOnceRecharged()
        {
            Tick(0.3f, Primary);
            Tick(0.6f, Idle);
            Tick(0.05f, Primary);
            Assert.That(started.Count, Is.EqualTo(1));
            Tick(0.05f, Idle);
            Tick(0.1f, Primary);
            Assert.That(started, Is.EqualTo(new[] { "ONE_SLASH1", "ONE_SLASH1" }));
        }

        [Test]
        public void RechargeStartsWhenTheBlowIsQueued()
        {
            Tick(0.1f, Primary);
            Tick(0.1f, Primary);
            Assert.That(player.CooldownLeft("ONE_SLASH1"), Is.EqualTo(0.8).Within(1e-6));
            Assert.That(player.CooldownLeft("ONE_SLASH2"), Is.EqualTo(0.9).Within(1e-6));
        }

        [Test]
        public void ChangingSetCancelsAttackQueueAndCombo()
        {
            Tick(0.1f, Primary);
            Tick(0.1f, Primary);
            var tick = Tick(0.1f, new PlayerInput(selectedSet: 1));
            Assert.That(player.State, Is.EqualTo(PlayerState.Standing));
            Assert.That(tick.ActiveAttacks, Is.Empty);
            Tick(1f, Primary);
            Tick(1f, new PlayerInput(selectedSet: 0));
            Tick(0.1f, Primary);
            Assert.That(started, Is.EqualTo(new[] { "ONE_SLASH1", "POL_SLASH1", "ONE_SLASH1" }));
        }

        [Test]
        public void SelectingTheCurrentSetChangesNothing()
        {
            Tick(0.1f, Primary);
            Tick(0.1f, new PlayerInput(selectedSet: 0));
            Assert.That(player.State, Is.EqualTo(PlayerState.Attacking));
            Assert.Throws<ArgumentOutOfRangeException>(() => Tick(0.1f, new PlayerInput(selectedSet: 3)));
        }

        [TestCase(1)]
        [TestCase(2)]
        public void SecondaryDoesNothingWithoutAShield(int set)
        {
            Tick(0.1f, new PlayerInput(selectedSet: set, secondaryPressed: true));
            Assert.That(started, Is.Empty);
        }

        [Test]
        public void SecondaryIsRefusedDuringAnAttackAndWhileRecharging()
        {
            Tick(0.1f, Primary);
            Tick(0.3f, Secondary);
            Assert.That(started, Is.EqualTo(new[] { "ONE_SLASH1" }));
            Tick(0.3f, Secondary);
            Tick(0.3f, Secondary);
            Assert.That(started, Is.EqualTo(new[] { "ONE_SLASH1", "ONE_DODGE" }));
        }

        [Test]
        public void BlockReducesFrontalDamageOnlyWhileItLasts()
        {
            var front = new TileVector(0f, -1f);
            Assert.That(player.ReduceDamage(45, TileVector.Zero, front), Is.EqualTo(45));
            Tick(0.1f, Secondary);
            Assert.That(player.IsBlocking, Is.True);
            Assert.That(player.ReduceDamage(45, TileVector.Zero, front), Is.EqualTo(18));
            Assert.That(player.ReduceDamage(45, TileVector.Zero, new TileVector(0f, 1f)), Is.EqualTo(45));
            player.Modifiers = new CombatModifiers(blockPercent: 90, armorPercent: 20);
            Assert.That(player.ReduceDamage(100, TileVector.Zero, front), Is.EqualTo(8));
            Tick(0.2f, Idle);
            Assert.That(player.IsBlocking, Is.False);
            Assert.That(player.ReduceDamage(100, TileVector.Zero, front), Is.EqualTo(80));
        }

        [Test]
        public void BlockNeverHits()
        {
            var tick = Tick(0.1f, Secondary);
            Assert.That(tick.ActiveAttacks.Single().TryHit(1, Body), Is.False);
            Assert.That(tick.ActiveAttacks.Single().TryHit(1, TileRect.FromSize(-5f, -5f, 10f, 10f)), Is.False);
        }

        [Test]
        public void EachTargetIsHitOncePerAttack()
        {
            var near = TileRect.FromSize(-0.5f, -1.2f, 0.6f, 0.6f);
            var circle = new TileCircle(new TileVector(0.3f, -1f), 0.2f);
            var first = Tick(0.1f, Primary).ActiveAttacks.Single();
            Assert.That(first.TryHit(1, near), Is.True);
            Assert.That(first.TryHit(1, near), Is.False);
            Assert.That(first.TryHit(2, circle), Is.True);
            Assert.That(first.TryHit(2, circle), Is.False);
            Assert.That(first.TryHit(3, TileRect.FromSize(5f, 5f, 1f, 1f)), Is.False);
            Assert.That(Tick(0.1f, Primary).ActiveAttacks.Single(), Is.SameAs(first));
            var second = Tick(0.2f, Idle).ActiveAttacks.Last();
            Assert.That(second.Definition.Id, Is.EqualTo("ONE_SLASH2"));
            Assert.That(second.TryHit(1, near), Is.True);
        }

        [Test]
        public void EquipmentRaisesDamageOfItsOwnStyle()
        {
            player.Modifiers = new CombatModifiers(oneHandedBonus: 5, polearmBonus: 10, bowBonus: 5, arrowBonus: 10);
            Assert.That(Tick(0.1f, Primary).ActiveAttacks.Single().Damage, Is.EqualTo(15));
            Tick(0.1f, new PlayerInput(primaryPressed: true, selectedSet: 1));
            Assert.That(player.CurrentAttack!.Damage, Is.EqualTo(25));
            var tick = Tick(1f, new PlayerInput(primaryPressed: true, selectedSet: 2));
            Assert.That(tick.ReleasedArrows.Single().Damage, Is.EqualTo(27));
            Assert.That(tick.ActiveAttacks.Single().TryHit(1, TileRect.FromSize(-5f, -5f, 10f, 10f)), Is.False);
        }

        [Test]
        public void ArrowLeavesAtTheReleaseFrameOnly()
        {
            var tick = Tick(0.87f, new PlayerInput(primaryPressed: true, selectedSet: 2));
            Assert.That(tick.ReleasedArrows, Is.Empty);
            tick = Tick(0.02f, Idle);
            var arrow = tick.ReleasedArrows.Single();
            Assert.That(arrow.Origin.Y, Is.EqualTo(Body.Y).Within(CombatTestData.Tolerance));
            arrow.Advance(0.02f, new ArrowTarget[0]);
            Assert.That(arrow.Travelled, Is.EqualTo(0.16f).Within(0.001f));
            Assert.That(Tick(0.3f, Idle).ReleasedArrows, Is.Empty);
        }

        [Test]
        public void ChangingSetBeforeTheReleaseCancelsTheArrow()
        {
            Tick(0.8f, new PlayerInput(primaryPressed: true, selectedSet: 2));
            Assert.That(Tick(1f, new PlayerInput(selectedSet: 0)).ReleasedArrows, Is.Empty);
        }

        [Test]
        public void OpenInterfaceBlocksEveryInputButLetsTheAttackFinish()
        {
            var everything = new PlayerInput(Right, true, true, true, 1, true);
            var tick = Tick(0.1f, everything);
            Assert.That(tick.Displacement, Is.EqualTo(TileVector.Zero));
            Assert.That(player.State, Is.EqualTo(PlayerState.Standing));
            Assert.That(player.Facing, Is.EqualTo(Facing.Down));
            Assert.That(player.SetIndex, Is.EqualTo(0));
            Assert.That(started, Is.Empty);

            Tick(0.1f, Primary);
            Tick(0.1f, everything);
            Assert.That(player.State, Is.EqualTo(PlayerState.Attacking));
            Tick(0.2f, everything);
            Assert.That(player.State, Is.EqualTo(PlayerState.Standing));
            Assert.That(started, Is.EqualTo(new[] { "ONE_SLASH1" }));
        }

        [Test]
        public void ResetRestoresTheInitialState()
        {
            Tick(0.1f, new PlayerInput(Right, primaryPressed: true, selectedSet: 1));
            player.Reset();
            StartsStandingFacingDownWithTheSword();
            Assert.That(player.CurrentAttack, Is.Null);
            Assert.That(player.CooldownLeft("POL_SLASH1"), Is.EqualTo(0d));
        }

        [TestCase(-0.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void InvalidDeltaIsRejected(float delta)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Tick(delta, Idle));
        }

        private PlayerTick Tick(float delta, PlayerInput input)
        {
            var tick = player.Tick(delta, input, Body);
            started.AddRange(tick.StartedAttacks.Select(attack => attack.Definition.Id));
            return tick;
        }
    }
}
