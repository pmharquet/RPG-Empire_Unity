using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Items;

namespace RpgEmpire.Tests.EditMode.Items
{
    public sealed class InventoryStateTests
    {
        [Test]
        public void RoundTripKeepsQuantitiesAndEquipment()
        {
            var source = TestItems.InventoryWith(("piece-astrale", 150), ("epee-acier", 2), ("armure-fer", 1), ("boeuf", 3));
            source.Equip("epee-acier");
            source.Equip("armure-fer");
            var target = TestItems.InventoryWith(("epee-fer", 1), ("potion", 9));
            target.Equip("epee-fer");

            var ignored = target.RestoreState(source.ExportState());

            Assert.That(ignored, Is.Empty);
            Assert.That(target.Money, Is.EqualTo(150));
            Assert.That(target.Count("epee-acier"), Is.EqualTo(2));
            Assert.That(target.Count("boeuf"), Is.EqualTo(3));
            Assert.That(target.Count("potion"), Is.Zero);
            Assert.That(target.IsEquipped("epee-acier"), Is.True);
            Assert.That(target.IsEquipped("armure-fer"), Is.True);
        }

        [Test]
        public void RoundTripKeepsTheOrderItemsWereObtained()
        {
            var source = TestItems.InventoryWith(("poulet", 1), ("epee-fer", 1), ("potion", 2));
            var target = TestItems.InventoryWith(("potion", 2), ("boeuf", 1), ("poulet", 1));

            target.RestoreState(source.ExportState());

            Assert.That(target.Stacks.Select(s => s.Item.Id), Is.EqualTo(new[] { "poulet", "epee-fer", "potion" }));
        }

        /// <summary>Les sauvegardes d'avant rangeaient les objets dans l'ordre du catalogue.</summary>
        [Test]
        public void OlderSaveKeepsItsListAndNewItemsComeLast()
        {
            var inventory = TestItems.InventoryWith();
            var ignored = inventory.RestoreState(
                State(new[] { "epee-fer" }, ("piece-astrale", 150), ("boeuf", 3), ("epee-fer", 1)));

            inventory.Add("potion", 1);

            Assert.That(ignored, Is.Empty);
            Assert.That(inventory.IsEquipped("epee-fer"), Is.True);
            Assert.That(
                inventory.Stacks.Select(s => (s.Item.Id, s.Quantity)),
                Is.EqualTo(new[] { ("piece-astrale", 150), ("boeuf", 3), ("epee-fer", 1), ("potion", 1) }));
        }

        [Test]
        public void ExportIsASnapshot()
        {
            var inventory = TestItems.InventoryWith(("potion", 1));
            var state = inventory.ExportState();

            inventory.Add("potion", 5);
            state.Items[0].Quantity = 99;

            Assert.That(inventory.Count("potion"), Is.EqualTo(6));
        }

        [Test]
        public void RestoreRaisesOnlyTheRealDifferencesOnceApplied()
        {
            var inventory = TestItems.InventoryWith(("potion", 1), ("boeuf", 2), ("epee-fer", 1));
            inventory.Equip("epee-fer");
            var quantities = new List<ItemQuantityChange>();
            var equipment = new List<EquipmentChange>();
            inventory.QuantityChanged += change =>
            {
                quantities.Add(change);
                Assert.That(inventory.IsEquipped("epee-acier"), Is.True);
            };
            inventory.EquipmentChanged += equipment.Add;

            inventory.RestoreState(State(new[] { "epee-acier" }, ("potion", 1), ("boeuf", 5), ("epee-acier", 1)));

            Assert.That(quantities, Is.EquivalentTo(new[]
            {
                new ItemQuantityChange("boeuf", 2, 5),
                new ItemQuantityChange("epee-fer", 1, 0),
                new ItemQuantityChange("epee-acier", 0, 1)
            }));
            Assert.That(equipment, Is.EqualTo(new[] { new EquipmentChange(EquipmentSlot.Sword, "epee-fer", "epee-acier") }));
        }

        [Test]
        public void InvalidEntriesAreIgnoredAndReported()
        {
            var inventory = TestItems.InventoryWith();
            var state = State(
                new[] { "epee-fer", "epee-acier", "armure-fer", "potion", "inconnu", null! },
                ("potion", 2), ("potion", 7), ("boeuf", 0), ("porc", -4), ("inconnu", 1), (null!, 1), ("epee-fer", 1), ("epee-acier", 1));
            state.Items.Add(null!);

            var ignored = inventory.RestoreState(state);

            Assert.That(ignored.Count, Is.EqualTo(11));
            Assert.That(inventory.ExportState().Items.Select(s => (s.ItemId, s.Quantity)),
                Is.EqualTo(new[] { ("potion", 2), ("epee-fer", 1), ("epee-acier", 1) }));
            Assert.That(inventory.ExportState().EquippedItemIds, Is.EqualTo(new[] { "epee-fer" }));
        }

        [Test]
        public void MissingListsMeanAnEmptyInventory()
        {
            var inventory = TestItems.InventoryWith(("potion", 1));

            Assert.That(inventory.RestoreState(new InventoryState { Items = null!, EquippedItemIds = null! }), Is.Empty);
            Assert.That(inventory.ExportState().Items, Is.Empty);
            Assert.Throws<ArgumentNullException>(() => inventory.RestoreState(null!));
        }

        private static InventoryState State(string[] equipped, params (string Id, int Quantity)[] stacks)
        {
            return new InventoryState
            {
                Items = stacks.Select(s => new ItemStackState { ItemId = s.Id, Quantity = s.Quantity }).ToList(),
                EquippedItemIds = equipped.ToList()
            };
        }
    }
}
