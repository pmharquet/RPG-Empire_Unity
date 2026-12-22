using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Monsters;

namespace RpgEmpire.Tests.EditMode.Monsters
{
    public sealed class MonsterCatalogTests
    {
        private const float PixelsPerTile = 48f;

        // Valeurs de l'inventaire (MOB-01), en pixels ; Lucas à 45 dégâts selon les règles retenues.
        [TestCase("goblin", 50, 150, MonsterBehaviour.Pursue, 48)]
        [TestCase("ogre", 60, 250, MonsterBehaviour.Pursue, 48)]
        [TestCase("orc", 70, 350, MonsterBehaviour.Pursue, 48)]
        [TestCase("lucas", 200, 400, MonsterBehaviour.Pursue, 48)]
        [TestCase("rabbit", 40, 250, MonsterBehaviour.Wander, 32)]
        [TestCase("rabbit-horned", 40, 350, MonsterBehaviour.Flee, 32)]
        public void DefinitionsMatchTheInventory(string id, int health, float speedPixels, MonsterBehaviour behaviour, float boxHeightPixels)
        {
            MonsterDefinition definition = MonsterTestKit.LoadCatalog().Get(id);

            Assert.That(definition.MaxHealth, Is.EqualTo(health));
            Assert.That(definition.Speed * PixelsPerTile, Is.EqualTo(speedPixels).Within(0.01f));
            Assert.That(definition.Behaviour, Is.EqualTo(behaviour));
            Assert.That(definition.BoxSize.X * PixelsPerTile, Is.EqualTo(32f).Within(0.01f));
            Assert.That(definition.BoxSize.Y * PixelsPerTile, Is.EqualTo(boxHeightPixels).Within(0.01f));
        }

        [TestCase("goblin", 10, 2f, 50)]
        [TestCase("ogre", 15, 2f, 50)]
        [TestCase("orc", 20, 2f, 50)]
        [TestCase("lucas", 45, 1f, 80)]
        public void AttacksMatchTheInventory(string id, int damage, float cooldown, float rangePixels)
        {
            MonsterAttackDefinition attack = MonsterTestKit.LoadCatalog().Get(id).Attack!;

            Assert.That(attack.Damage, Is.EqualTo(damage));
            Assert.That(attack.CooldownSeconds, Is.EqualTo(cooldown));
            Assert.That(attack.DurationSeconds, Is.EqualTo(0.5f));
            Assert.That(attack.Range * PixelsPerTile, Is.EqualTo(rangePixels).Within(0.01f));
        }

        [Test]
        public void ThresholdsMatchTheInventory()
        {
            MonsterAiSettings ai = MonsterTestKit.LoadCatalog().Ai;

            Assert.That(ai.AggroRadius * PixelsPerTile, Is.EqualTo(300f).Within(0.01f));
            Assert.That(ai.LeashRadius * PixelsPerTile, Is.EqualTo(500f).Within(0.01f));
            Assert.That(ai.StopDistance * PixelsPerTile, Is.EqualTo(20f).Within(0.01f));
            Assert.That(ai.WanderRadius * PixelsPerTile, Is.EqualTo(240f).Within(0.01f));
            Assert.That(ai.FleeDistance * PixelsPerTile, Is.EqualTo(288f).Within(0.01f));
            Assert.That(ai.RespawnSeconds, Is.EqualTo(120f));
            Assert.That(ai.ActiveMargin, Is.EqualTo(3f));
        }

        [TestCase("goblin", "peau-gobelin")]
        [TestCase("ogre", "peau-ogre")]
        [TestCase("orc", "peau-orc")]
        [TestCase("lucas", "peau-lucas")]
        [TestCase("rabbit", "peau-lapin")]
        [TestCase("rabbit-horned", "peau-lapin-cornu")]
        public void EveryMonsterAlwaysDropsItsSkin(string id, string itemId)
        {
            LootEntry skin = MonsterTestKit.LoadCatalog().Get(id).Loot.Single(entry => entry.ItemId == itemId);

            Assert.That(skin.Chance, Is.EqualTo(1.0));
            Assert.That(skin.Quantity, Is.EqualTo(1));
        }

        [Test]
        public void HoldsExactlySixTypesAndIgnoresCase()
        {
            MonsterCatalog catalog = MonsterTestKit.LoadCatalog();

            Assert.That(catalog.All.Count, Is.EqualTo(6));
            Assert.That(catalog.Get("Rabbit-Horned").Id, Is.EqualTo("rabbit-horned"));
            Assert.That(catalog.TryGet("dragon", out _), Is.False);
            Assert.Throws<KeyNotFoundException>(() => catalog.Get("dragon"));
        }

        [Test]
        public void RejectsInconsistentData()
        {
            AssertRejected(data => data.Monsters.Add(data.Monsters[0]));
            AssertRejected(data => data.Monsters[0].Behaviour = "sleep");
            AssertRejected(data => data.Monsters[0].Attack = null);
            AssertRejected(data => data.Monsters[4].Attack = data.Monsters[0].Attack);
            AssertRejected(data => data.Monsters[0].Speed = 0f);
            AssertRejected(data => data.Monsters[0].Attack!.Range = 0.1f);
            AssertRejected(data => data.Monsters[0].Loot[1].Chance = 1.5);
            AssertRejected(data => data.Ai.LoseAggroRadius = data.Ai.AggroRadius);
            AssertRejected(data => data.Ai.ReturnStopRadius = data.Ai.LeashRadius);
        }

        private static void AssertRejected(Action<MonsterCatalogData> corrupt)
        {
            MonsterCatalogData data = MonsterTestKit.LoadData();
            corrupt(data);
            Assert.Throws<ArgumentException>(() => new MonsterCatalog(data));
        }
    }
}
