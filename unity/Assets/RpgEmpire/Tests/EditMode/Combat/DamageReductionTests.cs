using System;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.Combat
{
    public sealed class DamageReductionTests
    {
        [TestCase(45, 0, 0, 45)]
        [TestCase(45, 60, 0, 18)]
        [TestCase(45, 75, 0, 11)]
        [TestCase(45, 90, 0, 5)]
        [TestCase(15, 0, 10, 14)]
        [TestCase(20, 60, 30, 6)]
        [TestCase(20, 100, 0, 0)]
        [TestCase(0, 60, 10, 0)]
        public void ReductionsMultiplyAndRoundToNearest(int damage, int block, int armor, int expected)
        {
            Assert.That(DamageReduction.Apply(damage, block, armor), Is.EqualTo(expected));
        }

        [TestCase(1f, 0f, true)]
        [TestCase(1f, 0.99f, true)]
        [TestCase(1f, 1f, true)]
        [TestCase(1f, -1f, true)]
        [TestCase(1f, 1.05f, false)]
        [TestCase(0f, 1f, false)]
        [TestCase(-1f, 0f, false)]
        [TestCase(0f, 0f, true)]
        public void FrontIsAConeAroundTheFacing(float x, float y, bool expected)
        {
            var defender = new TileVector(10f, 20f);
            var attacker = defender + new TileVector(x, y);
            Assert.That(DamageReduction.IsFrontal(Facing.Right, defender, attacker, 45f), Is.EqualTo(expected));
        }

        [Test]
        public void DefaultModifiersAreNeutral()
        {
            var none = default(CombatModifiers);
            Assert.That(none.DamageBonus(WeaponStyle.OneHanded), Is.EqualTo(0));
            Assert.That(none.BlockPercent, Is.Null);
            Assert.That(none.ArmorPercent, Is.EqualTo(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CombatModifiers(armorPercent: 101));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CombatModifiers(blockPercent: -1));
        }
    }
}
