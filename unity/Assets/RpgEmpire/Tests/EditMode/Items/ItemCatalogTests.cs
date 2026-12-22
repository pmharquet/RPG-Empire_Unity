using System;
using NUnit.Framework;
using RpgEmpire.Domain.Items;

namespace RpgEmpire.Tests.EditMode.Items
{
    public sealed class ItemCatalogTests
    {
        [TestCase("lance-acier", EquipmentSlot.Spear)]
        [TestCase("epee-fer", EquipmentSlot.Sword)]
        [TestCase("arc-bois", EquipmentSlot.Bow)]
        [TestCase("bouclier-fer", EquipmentSlot.Shield)]
        [TestCase("fleche-carbone", EquipmentSlot.Quiver)]
        [TestCase("armure-fer", EquipmentSlot.Outfit)]
        [TestCase("potion", null)]
        [TestCase("hache", null)]
        public void SlotFollowsStyleAndCategory(string id, EquipmentSlot? expected)
        {
            Assert.That(TestItems.Catalog().Get(id).Slot, Is.EqualTo(expected));
        }

        [Test]
        public void UnknownItemIsReported()
        {
            var catalog = TestItems.Catalog();

            Assert.That(catalog.TryGet("inconnu", out _), Is.False);
            Assert.That(catalog.TryGet(null, out _), Is.False);
            Assert.Throws<ArgumentException>(() => catalog.Get("inconnu"));
        }

        [Test]
        public void DuplicateIdIsRejected()
        {
            var item = new ItemDefinition("hache", "Hache", ItemCategory.Tool);

            Assert.Throws<ArgumentException>(() => new ItemCatalog(new[] { item, item }));
        }

        [TestCase(ItemCategory.Weapon, ItemStyle.None, 1, 0, 0)]
        [TestCase(ItemCategory.Weapon, ItemStyle.Sword, 0, 0, 0)]
        [TestCase(ItemCategory.Weapon, ItemStyle.Sword, 4, 0, 0)]
        [TestCase(ItemCategory.Outfit, ItemStyle.None, 0, 0, 0)]
        [TestCase(ItemCategory.Outfit, ItemStyle.Shield, 1, 0, 0)]
        [TestCase(ItemCategory.Misc, ItemStyle.None, 1, 0, 0)]
        [TestCase(ItemCategory.Misc, ItemStyle.None, 0, -1, 0)]
        [TestCase(ItemCategory.Misc, ItemStyle.None, 0, 0, 5)]
        [TestCase(ItemCategory.Consumable, ItemStyle.None, 0, 0, 0)]
        [TestCase((ItemCategory)99, ItemStyle.None, 0, 0, 0)]
        public void InconsistentDefinitionIsRejected(ItemCategory category, ItemStyle style, int tier, int value, int heal)
        {
            Assert.Throws<ArgumentException>(() => new ItemDefinition("x", "X", category, style, tier, value, heal));
        }

        [TestCase(null, "X")]
        [TestCase(" ", "X")]
        [TestCase("x", null)]
        public void MissingIdOrNameIsRejected(string id, string name)
        {
            Assert.Throws<ArgumentException>(() => new ItemDefinition(id, name, ItemCategory.Misc));
        }
    }
}
