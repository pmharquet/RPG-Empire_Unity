using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Items;

namespace RpgEmpire.Tests.EditMode.Items
{
    public sealed class InventoryTests
    {
        [Test]
        public void HasTheSixCategoriesInDisplayOrder()
        {
            Assert.That(Enum.GetValues(typeof(ItemCategory)), Is.EqualTo(new[]
            {
                ItemCategory.Weapon, ItemCategory.Outfit, ItemCategory.Consumable,
                ItemCategory.Tool, ItemCategory.Quest, ItemCategory.Misc
            }));
        }

        [Test]
        public void LootIsAddedAndStacked()
        {
            var inventory = TestItems.InventoryWith();

            inventory.Add("peau-gobelin", 1);
            inventory.Add("peau-gobelin", 2);

            Assert.That(inventory.Count("peau-gobelin"), Is.EqualTo(3));
            Assert.That(inventory.GetStacks(ItemCategory.Misc).Single().Quantity, Is.EqualTo(3));
        }

        [Test]
        public void CountIsZeroForAbsentOrUnknownItems()
        {
            var inventory = TestItems.InventoryWith();

            Assert.That(inventory.Count("potion"), Is.Zero);
            Assert.That(inventory.Count("inconnu"), Is.Zero);
            Assert.That(inventory.Count(null!), Is.Zero);
        }

        [Test]
        public void AddRejectsUnknownItemsAndNegativeQuantities()
        {
            var inventory = TestItems.InventoryWith();

            Assert.Throws<ArgumentException>(() => inventory.Add("inconnu", 1));
            Assert.Throws<ArgumentException>(() => inventory.Add(null!, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => inventory.Add("potion", -1));
        }

        [Test]
        public void AddStopsAtTheLargestStack()
        {
            var inventory = TestItems.InventoryWith(("potion", ItemLimits.MaxQuantity - 2));

            inventory.Add("potion", 5);
            Assert.That(inventory.Count("potion"), Is.EqualTo(ItemLimits.MaxQuantity));

            inventory.Add("potion", int.MaxValue);
            Assert.That(inventory.Count("potion"), Is.EqualTo(ItemLimits.MaxQuantity));
        }

        [Test]
        public void ZeroQuantityChangesNothing()
        {
            var inventory = TestItems.InventoryWith();
            inventory.QuantityChanged += _ => Assert.Fail("Aucun changement attendu.");

            inventory.Add("potion", 0);

            Assert.That(inventory.TryRemove("potion", 0), Is.True);
            Assert.That(inventory.GetStacks(ItemCategory.Consumable), Is.Empty);
        }

        [Test]
        public void RemoveIsAllOrNothing()
        {
            var inventory = TestItems.InventoryWith(("potion", 2));

            Assert.That(inventory.TryRemove("potion", 3), Is.False);
            Assert.That(inventory.Count("potion"), Is.EqualTo(2));
            Assert.That(inventory.TryRemove("inconnu", 1), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => inventory.TryRemove("potion", -1));
        }

        [Test]
        public void EmptyStackDisappears()
        {
            var inventory = TestItems.InventoryWith(("potion", 1), ("boeuf", 1));

            Assert.That(inventory.TryRemove("potion", 1), Is.True);
            Assert.That(inventory.GetStacks(ItemCategory.Consumable).Select(s => s.Item.Id), Is.EqualTo(new[] { "boeuf" }));
            Assert.That(inventory.ExportState().Items.Select(s => s.ItemId), Is.EqualTo(new[] { "boeuf" }));
        }

        [Test]
        public void StacksAreFilteredByCategoryInTheOrderTheyWereObtained()
        {
            var inventory = TestItems.InventoryWith(("epee-fer", 1), ("poulet", 1), ("lance-acier", 1), ("lance-ferite", 2));
            inventory.Equip("lance-acier");

            var weapons = inventory.GetStacks(ItemCategory.Weapon);

            Assert.That(weapons.Select(s => s.Item.Id), Is.EqualTo(new[] { "epee-fer", "lance-acier", "lance-ferite" }));
            Assert.That(weapons.Select(s => s.IsEquipped), Is.EqualTo(new[] { false, true, false }));
            Assert.That(inventory.GetStacks(ItemCategory.Outfit), Is.Empty);
        }

        [Test]
        public void StackKeepsItsPlaceUntilItRunsOut()
        {
            var inventory = TestItems.InventoryWith(("potion", 1), ("boeuf", 2), ("poulet", 1));

            inventory.Add("potion", 1);
            inventory.TryRemove("boeuf", 1);
            Assert.That(inventory.Stacks.Select(s => s.Item.Id), Is.EqualTo(new[] { "potion", "boeuf", "poulet" }));

            inventory.TryRemove("potion", 2);
            inventory.Add("potion", 1);
            Assert.That(inventory.Stacks.Select(s => s.Item.Id), Is.EqualTo(new[] { "boeuf", "poulet", "potion" }));
        }

        [Test]
        public void MoneyIsTheAstralCoinItem()
        {
            var inventory = TestItems.InventoryWith();
            Assert.That(inventory.Money, Is.Zero);

            inventory.Add("piece-astrale", 150);

            Assert.That(inventory.Money, Is.EqualTo(150));
        }

        [Test]
        public void QuantityEventCarriesBeforeAndAfter()
        {
            var inventory = TestItems.InventoryWith(("potion", 2));
            var changes = new List<ItemQuantityChange>();
            inventory.QuantityChanged += changes.Add;

            inventory.Add("potion", 3);
            inventory.TryRemove("potion", 5);
            inventory.TryRemove("potion", 1);

            Assert.That(changes, Is.EqualTo(new[]
            {
                new ItemQuantityChange("potion", 2, 5),
                new ItemQuantityChange("potion", 5, 0)
            }));
        }

        [Test]
        public void ExchangeIsCompleteWhenEventsAreRaised()
        {
            var inventory = TestItems.InventoryWith(("piece-astrale", 30));
            var seen = new List<(int Money, int Axes)>();
            inventory.QuantityChanged += _ => seen.Add((inventory.Money, inventory.Count("hache")));

            Assert.That(inventory.TryExchange("piece-astrale", 30, "hache", 1), Is.True);

            Assert.That(seen, Is.EqualTo(new[] { (0, 1), (0, 1) }));
        }

        [Test]
        public void FailedExchangeChangesNothing()
        {
            var inventory = TestItems.InventoryWith(("piece-astrale", 30), ("hache", int.MaxValue));

            Assert.That(inventory.TryExchange("piece-astrale", 31, "pioche", 1), Is.False);
            Assert.That(inventory.TryExchange("piece-astrale", 30, "hache", 1), Is.False);
            Assert.Throws<ArgumentException>(() => inventory.TryExchange("piece-astrale", 1, "inconnu", 1));
            Assert.Throws<ArgumentException>(() => inventory.TryExchange("piece-astrale", 1, "piece-astrale", 1));

            Assert.That(inventory.Money, Is.EqualTo(30));
            Assert.That(inventory.Count("pioche"), Is.Zero);
            Assert.That(inventory.Count("hache"), Is.EqualTo(int.MaxValue));
        }

        [TestCase("potion", 50)]
        [TestCase("boeuf", 20)]
        [TestCase("porc", 15)]
        [TestCase("poulet", 10)]
        public void ConsumingUsesOneItemAndReturnsItsHealing(string id, int expected)
        {
            var inventory = TestItems.InventoryWith((id, 2));

            Assert.That(inventory.TryConsume(id, out var heal), Is.True);

            Assert.That(heal, Is.EqualTo(expected));
            Assert.That(inventory.Count(id), Is.EqualTo(1));
        }

        [TestCase("potion")]
        [TestCase("hache")]
        [TestCase("inconnu")]
        [TestCase(null)]
        public void ConsumingFailsWithoutAnOwnedConsumable(string id)
        {
            var inventory = TestItems.InventoryWith(("hache", 1));

            Assert.That(inventory.TryConsume(id, out var heal), Is.False);

            Assert.That(heal, Is.Zero);
            Assert.That(inventory.Count("hache"), Is.EqualTo(1));
        }
    }
}
