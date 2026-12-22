using System;
using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Items;

namespace RpgEmpire.Tests.EditMode.Items
{
    public sealed class EquipmentTests
    {
        [Test]
        public void EachStyleAndTheOutfitHaveTheirOwnSlot()
        {
            var ids = new[] { "lance-acier", "epee-fer", "arc-bois", "bouclier-fer", "fleche-fer", "armure-fer" };
            var inventory = TestItems.InventoryWith();

            foreach (var id in ids)
            {
                inventory.Add(id, 1);
                Assert.That(inventory.Equip(id), Is.EqualTo(EquipResult.Equipped));
            }

            Assert.That(ids, Has.All.Matches<string>(inventory.IsEquipped));
        }

        [Test]
        public void EquippingReplacesTheItemOfTheSameSlot()
        {
            var inventory = TestItems.InventoryWith(("epee-fer", 1), ("epee-acier", 1));
            inventory.Equip("epee-fer");
            var changes = new List<EquipmentChange>();
            inventory.EquipmentChanged += changes.Add;

            inventory.Equip("epee-acier");

            Assert.That(inventory.GetEquipped(EquipmentSlot.Sword)!.Id, Is.EqualTo("epee-acier"));
            Assert.That(inventory.IsEquipped("epee-fer"), Is.False);
            Assert.That(inventory.Count("epee-fer"), Is.EqualTo(1));
            Assert.That(changes, Is.EqualTo(new[] { new EquipmentChange(EquipmentSlot.Sword, "epee-fer", "epee-acier") }));
        }

        [Test]
        public void EquipReportsWhyItDoesNothing()
        {
            var inventory = TestItems.InventoryWith(("epee-fer", 1), ("potion", 1));
            inventory.Equip("epee-fer");
            inventory.EquipmentChanged += _ => Assert.Fail("Aucun changement attendu.");

            Assert.That(inventory.Equip("epee-fer"), Is.EqualTo(EquipResult.AlreadyEquipped));
            Assert.That(inventory.Equip("epee-acier"), Is.EqualTo(EquipResult.NotOwned));
            Assert.That(inventory.Equip("inconnu"), Is.EqualTo(EquipResult.NotOwned));
            Assert.That(inventory.Equip("potion"), Is.EqualTo(EquipResult.NotEquippable));
            Assert.That(inventory.Unequip(EquipmentSlot.Bow), Is.False);
        }

        [Test]
        public void ToggleEquipsThenUnequips()
        {
            var inventory = TestItems.InventoryWith(("armure-fer", 1));

            Assert.That(inventory.ToggleEquipped("armure-fer"), Is.EqualTo(EquipResult.Equipped));
            Assert.That(inventory.ToggleEquipped("armure-fer"), Is.EqualTo(EquipResult.Unequipped));
            Assert.That(inventory.GetEquipped(EquipmentSlot.Outfit), Is.Null);
            Assert.That(inventory.ToggleEquipped("armure-acier"), Is.EqualTo(EquipResult.NotOwned));
        }

        [Test]
        public void LosingTheLastCopyUnequipsIt()
        {
            var inventory = TestItems.InventoryWith(("epee-acier", 2));
            inventory.Equip("epee-acier");
            var changes = new List<EquipmentChange>();
            inventory.EquipmentChanged += changes.Add;

            inventory.TryRemove("epee-acier", 1);
            Assert.That(inventory.IsEquipped("epee-acier"), Is.True);
            Assert.That(changes, Is.Empty);

            inventory.TryRemove("epee-acier", 1);
            Assert.That(inventory.IsEquipped("epee-acier"), Is.False);
            Assert.That(inventory.GetDamageBonus(ItemStyle.Sword), Is.Zero);
            Assert.That(changes, Is.EqualTo(new[] { new EquipmentChange(EquipmentSlot.Sword, "epee-acier", null) }));

            inventory.Add("epee-acier", 1);
            Assert.That(inventory.IsEquipped("epee-acier"), Is.False);
        }

        [TestCase("lance-ferite", ItemStyle.Spear, 0)]
        [TestCase("lance-acier", ItemStyle.Spear, 5)]
        [TestCase("lance-carbone", ItemStyle.Spear, 10)]
        [TestCase("epee-fer", ItemStyle.Sword, 0)]
        [TestCase("epee-carbone", ItemStyle.Sword, 10)]
        [TestCase("arc-bois", ItemStyle.Bow, 0)]
        [TestCase("arc-fer", ItemStyle.Bow, 5)]
        [TestCase("fleche-carbone", ItemStyle.Bow, 10)]
        [TestCase("epee-carbone", ItemStyle.Spear, 0)]
        [TestCase("bouclier-carbone", ItemStyle.Shield, 0)]
        [TestCase("fleche-carbone", ItemStyle.Quiver, 0)]
        public void DamageBonusDependsOnTierAndAttackStyle(string id, ItemStyle attack, int expected)
        {
            var inventory = TestItems.InventoryWith((id, 1));
            Assert.That(inventory.GetDamageBonus(attack), Is.Zero);

            inventory.Equip(id);

            Assert.That(inventory.GetDamageBonus(attack), Is.EqualTo(expected));
        }

        [Test]
        public void BowAndArrowsAddUp()
        {
            var inventory = TestItems.InventoryWith(("arc-fer", 1), ("fleche-carbone", 1));
            inventory.Equip("arc-fer");
            inventory.Equip("fleche-carbone");

            Assert.That(inventory.GetDamageBonus(ItemStyle.Bow), Is.EqualTo(15));
        }

        [TestCase(null, 60)]
        [TestCase("bouclier-bois", 60)]
        [TestCase("bouclier-fer", 75)]
        [TestCase("bouclier-carbone", 90)]
        public void ShieldSetsTheBlock(string id, int expected)
        {
            var inventory = TestItems.InventoryWith();
            EquipNew(inventory, id);

            Assert.That(inventory.BlockPercent, Is.EqualTo(expected));
        }

        [TestCase(null, 0)]
        [TestCase("armure-fer", 10)]
        [TestCase("armure-acier", 20)]
        [TestCase("armure-carbone", 30)]
        public void OutfitReducesDamage(string id, int expected)
        {
            var inventory = TestItems.InventoryWith();
            EquipNew(inventory, id);

            Assert.That(inventory.ArmorReductionPercent, Is.EqualTo(expected));
        }

        [TestCase(-1)]
        [TestCase(4)]
        public void RulesRejectUnknownTiers(int tier)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => EquipmentRules.DamageBonus(tier));
        }

        private static void EquipNew(Inventory inventory, string id)
        {
            if (id != null)
            {
                inventory.Add(id, 1);
                inventory.Equip(id);
            }
        }
    }
}
