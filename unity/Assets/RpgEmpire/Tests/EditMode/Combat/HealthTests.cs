using System;
using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;

namespace RpgEmpire.Tests.EditMode.Combat
{
    public sealed class HealthTests
    {
        private Health health = null!;
        private List<string> events = null!;

        [SetUp]
        public void SetUp()
        {
            health = new Health(100);
            events = new List<string>();
            health.Damaged += amount => events.Add("dégâts " + amount);
            health.Healed += amount => events.Add("soin " + amount);
            health.Died += () => events.Add("mort");
        }

        [Test]
        public void DamageAndHealReportRealAmounts()
        {
            Assert.That(health.TakeDamage(30), Is.EqualTo(30));
            Assert.That(health.Heal(50), Is.EqualTo(30));
            Assert.That(health.Heal(10), Is.EqualTo(0));
            Assert.That(health.Current, Is.EqualTo(100));
            Assert.That(events, Is.EqualTo(new[] { "dégâts 30", "soin 30" }));
        }

        [Test]
        public void DeathIsAnnouncedOnce()
        {
            Assert.That(health.TakeDamage(250), Is.EqualTo(100));
            Assert.That(health.TakeDamage(10), Is.EqualTo(0));
            Assert.That(health.Heal(10), Is.EqualTo(0));
            Assert.That(health.IsDead, Is.True);
            Assert.That(events, Is.EqualTo(new[] { "dégâts 100", "mort" }));
        }

        [Test]
        public void ReviveRestoresEverythingAndAllowsAnotherDeath()
        {
            health.TakeDamage(100);
            health.Revive();
            Assert.That(health.Current, Is.EqualTo(100));
            health.TakeDamage(100);
            Assert.That(events, Is.EqualTo(new[] { "dégâts 100", "mort", "soin 100", "dégâts 100", "mort" }));
        }

        [Test]
        public void ReviveDuringDeathDoesNotLoseTheRevival()
        {
            health.Died += health.Revive;
            health.TakeDamage(100);
            Assert.That(health.Current, Is.EqualTo(100));
        }

        [Test]
        public void ZeroDamageRaisesNothing()
        {
            Assert.That(health.TakeDamage(0), Is.EqualTo(0));
            Assert.That(events, Is.Empty);
        }

        [Test]
        public void InvalidValuesAreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => health.TakeDamage(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => health.Heal(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Health(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new Health(100, 101));
        }
    }
}
