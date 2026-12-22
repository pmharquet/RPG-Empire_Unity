using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;

namespace RpgEmpire.Tests.EditMode.Combat
{
    public sealed class CombatCatalogTests
    {
        [TestCase("ONE_SLASH1", "Fente tranchante droite", AttackKind.Melee, 0.3, 10, 1.0, 80f, 40f)]
        [TestCase("ONE_SLASH2", "Fente tranchante gauche", AttackKind.Melee, 0.3, 10, 1.0, 80f, 40f)]
        [TestCase("ONE_DODGE", "Blocage", AttackKind.Block, 0.3, 0, 1.0, 50f, 25f)]
        [TestCase("POL_SLASH1", "Coup tranchante", AttackKind.Melee, 0.3, 15, 1.0, 150f, 50f)]
        [TestCase("BOW_SHOOT1", "Tir à l'arc", AttackKind.Projectile, 1.08, 0, 2.2, 0f, 0f)]
        public void AttacksMatchTheInventory(string id, string name, AttackKind kind, double duration, int damage,
            double cooldown, float widthPixels, float heightPixels)
        {
            var attack = CombatTestData.LoadCatalog().GetAttack(id);
            Assert.That(attack.Name, Is.EqualTo(name));
            Assert.That(attack.Kind, Is.EqualTo(kind));
            Assert.That(attack.Duration, Is.EqualTo(duration));
            Assert.That(attack.Damage, Is.EqualTo(damage));
            Assert.That(attack.Cooldown, Is.EqualTo(cooldown));
            Assert.That(attack.HitboxWidth * 48f, Is.EqualTo(widthPixels).Within(0.001f));
            Assert.That(attack.HitboxDepth * 48f, Is.EqualTo(heightPixels).Within(0.001f));
        }

        [Test]
        public void ArrowLeavesAtTheEndOfTheLongDraw()
        {
            var arrow = CombatTestData.LoadCatalog().GetAttack("BOW_SHOOT1").Projectile!;
            Assert.That(arrow.ReleaseTime, Is.EqualTo(0.88).Within(1e-9));
            Assert.That(arrow.Damage, Is.EqualTo(12));
            Assert.That(arrow.Range, Is.EqualTo(8f));
        }

        [Test]
        public void SetsAndToolsMatchTheInventory()
        {
            var catalog = CombatTestData.LoadCatalog();
            Assert.That(catalog.Sets.Select(set => set.Primary.Id + "+" + set.Secondary?.Id),
                Is.EqualTo(new[] { "SW01+SH01", "HB01+", "BO02+QV01" }));
            Assert.That(catalog.Tools.Count, Is.EqualTo(10));
            Assert.That(catalog.GetTool("SW01").Attacks.Select(attack => attack.Id),
                Is.EqualTo(new[] { "ONE_SLASH1", "ONE_SLASH2" }));
            Assert.That(catalog.GetTool("QV01").Attacks, Is.Empty);
            Assert.That(catalog.ComboWindow, Is.EqualTo(0.5));
            Assert.That(catalog.DefaultBlockPercent, Is.EqualTo(60));
        }

        [Test]
        public void InvalidDataIsRejected()
        {
            AssertRejected(data => data.Sets.Clear());
            AssertRejected(data => data.Sets[0].Primary = "XX99");
            AssertRejected(data => data.Tools[0].Attacks[0] = "XX99");
            AssertRejected(data => data.Tools[1].Id = data.Tools[0].Id);
            AssertRejected(data => data.Attacks[1].Id = data.Attacks[0].Id);
            AssertRejected(data => data.Attacks[0].Kind = AttackKind.None);
            AssertRejected(data => data.Attacks[0].DurationSeconds = 0d);
            AssertRejected(data => data.Attacks[4].Projectile = null);
            AssertRejected(data => data.Attacks[4].Projectile!.ReleaseFrame = 8);
            AssertRejected(data => data.Attacks[4].DurationSeconds = 1d);
            AssertRejected(data => data.Block.DefaultReductionPercent = 101);
        }

        private static void AssertRejected(Action<WeaponsData> corrupt)
        {
            var data = CombatTestData.LoadData();
            corrupt(data);
            Assert.Throws<ArgumentException>(() => new CombatCatalog(data));
        }
    }
}
