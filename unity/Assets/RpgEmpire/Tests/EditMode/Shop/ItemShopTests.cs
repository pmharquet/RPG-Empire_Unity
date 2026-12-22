using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Shop;
using RpgEmpire.Tests.EditMode.Items;

namespace RpgEmpire.Tests.EditMode.Shop
{
    public sealed class ItemShopTests
    {
        [Test]
        public void BuyingPaysThePriceAndAddsTheItem()
        {
            var inventory = TestItems.InventoryWith(("piece-astrale", 100));

            var result = Shop(inventory).Buy("epee-acier");

            Assert.That(result.Success, Is.True);
            Assert.That(result.Amount, Is.EqualTo(30));
            Assert.That(inventory.Money, Is.EqualTo(70));
            Assert.That(inventory.Count("epee-acier"), Is.EqualTo(1));
        }

        [Test]
        public void BuyingIsAllowedWithTheExactPrice()
        {
            var inventory = TestItems.InventoryWith(("piece-astrale", 30));

            Assert.That(Shop(inventory).Buy("epee-acier").Success, Is.True);
            Assert.That(inventory.Money, Is.Zero);
        }

        [Test]
        public void StockIsUnlimited()
        {
            var inventory = TestItems.InventoryWith(("piece-astrale", 2500));
            var shop = Shop(inventory);

            for (var i = 0; i < 100; i++)
            {
                Assert.That(shop.Buy("potion").Success, Is.True);
            }

            Assert.That(inventory.Count("potion"), Is.EqualTo(100));
            Assert.That(inventory.Money, Is.Zero);
        }

        [TestCase("epee-acier", 1, ShopRefusal.NotEnoughMoney)]
        [TestCase("potion", 2, ShopRefusal.NotEnoughMoney)]
        [TestCase("relique", 2, ShopRefusal.NotEnoughMoney)]
        [TestCase("hache", 1, ShopRefusal.NotForSale)]
        [TestCase("inconnu", 1, ShopRefusal.NotForSale)]
        [TestCase(null, 1, ShopRefusal.NotForSale)]
        public void RefusedPurchaseChangesNothing(string id, int quantity, ShopRefusal expected)
        {
            var inventory = TestItems.InventoryWith(("piece-astrale", 29));

            var result = Shop(inventory).Buy(id, quantity);

            Assert.That(result.Success, Is.False);
            Assert.That(result.Refusal, Is.EqualTo(expected));
            Assert.That(result.Amount, Is.Zero);
            Assert.That(inventory.Money, Is.EqualTo(29));
            Assert.That(inventory.Count(id), Is.Zero);
        }

        [TestCase("epee-acier", 1, 15)]
        [TestCase("potion", 1, 12)]
        [TestCase("potion", 3, 36)]
        [TestCase("hache", 1, 15)]
        public void SellingGivesHalfTheValueRoundedDownPerItem(string id, int quantity, int expected)
        {
            var inventory = TestItems.InventoryWith((id, 3));

            var result = Shop(inventory).Sell(id, quantity);

            Assert.That(result.Success, Is.True);
            Assert.That(result.Amount, Is.EqualTo(expected));
            Assert.That(inventory.Money, Is.EqualTo(expected));
            Assert.That(inventory.Count(id), Is.EqualTo(3 - quantity));
        }

        [TestCase("potion", 1, ShopRefusal.NotOwned)]
        [TestCase("boeuf", 3, ShopRefusal.NotOwned)]
        [TestCase("inconnu", 1, ShopRefusal.NotOwned)]
        [TestCase(null, 1, ShopRefusal.NotOwned)]
        [TestCase("peau-gobelin", 1, ShopRefusal.NotSellable)]
        [TestCase("piece-astrale", 1, ShopRefusal.NotSellable)]
        [TestCase("bricole", 1, ShopRefusal.NotSellable)]
        [TestCase("relique", 3, ShopRefusal.StackFull)]
        public void RefusedSaleChangesNothing(string id, int quantity, ShopRefusal expected)
        {
            var inventory = TestItems.InventoryWith(
                ("piece-astrale", 5), ("boeuf", 2), ("peau-gobelin", 2), ("bricole", 2), ("relique", 3));
            var before = inventory.Count(id);

            var result = Shop(inventory).Sell(id, quantity);

            Assert.That(result.Refusal, Is.EqualTo(expected));
            Assert.That(inventory.Count(id), Is.EqualTo(before));
            Assert.That(inventory.Money, Is.EqualTo(5));
        }

        [Test]
        public void FullStacksAreRefusedOnBothSides()
        {
            var inventory = TestItems.InventoryWith(("piece-astrale", int.MaxValue), ("potion", int.MaxValue));
            var shop = Shop(inventory);

            Assert.That(shop.Buy("potion").Refusal, Is.EqualTo(ShopRefusal.StackFull));
            Assert.That(shop.Sell("potion").Refusal, Is.EqualTo(ShopRefusal.StackFull));
            Assert.That(inventory.Money, Is.EqualTo(int.MaxValue));
            Assert.That(inventory.Count("potion"), Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void SaleBeyondTheLargestPurseKeepsTheItem()
        {
            var inventory = TestItems.InventoryWith(("piece-astrale", ItemLimits.MaxQuantity - 5), ("potion", 1));

            Assert.That(Shop(inventory).Sell("potion").Refusal, Is.EqualTo(ShopRefusal.StackFull));

            Assert.That(inventory.Money, Is.EqualTo(ItemLimits.MaxQuantity - 5));
            Assert.That(inventory.Count("potion"), Is.EqualTo(1));
        }

        [Test]
        public void BuyingAfterSellingKeepsTheSale()
        {
            var inventory = TestItems.InventoryWith(("epee-acier", 2));
            var shop = Shop(inventory);

            shop.Sell("epee-acier", 2);
            shop.Buy("potion");

            Assert.That(inventory.Count("epee-acier"), Is.Zero);
            Assert.That(inventory.Count("potion"), Is.EqualTo(1));
            Assert.That(inventory.Money, Is.EqualTo(5));
        }

        [Test]
        public void SellingTheLastEquippedCopyUnequipsIt()
        {
            var inventory = TestItems.InventoryWith(("bouclier-carbone", 2));
            inventory.Equip("bouclier-carbone");
            var shop = Shop(inventory);

            shop.Sell("bouclier-carbone");
            Assert.That(inventory.BlockPercent, Is.EqualTo(90));

            shop.Sell("bouclier-carbone");
            Assert.That(inventory.GetEquipped(EquipmentSlot.Shield), Is.Null);
            Assert.That(inventory.BlockPercent, Is.EqualTo(60));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void NonPositiveQuantityIsAProgrammingError(int quantity)
        {
            var shop = Shop(TestItems.InventoryWith(("potion", 1), ("piece-astrale", 100)));

            Assert.Throws<ArgumentOutOfRangeException>(() => shop.Buy("potion", quantity));
            Assert.Throws<ArgumentOutOfRangeException>(() => shop.Sell("potion", quantity));
        }

        [Test]
        public void ArticlesKeepTheirOrder()
        {
            Assert.That(Shop(TestItems.InventoryWith()).Articles.Select(a => a.Id),
                Is.EqualTo(new[] { "potion", "epee-acier", "relique" }));
        }

        [TestCase("inconnu")]
        [TestCase("peau-gobelin")]
        [TestCase("piece-astrale")]
        public void InvalidArticleIsRejected(string id)
        {
            Assert.Throws<ArgumentException>(() => new ItemShop(TestItems.InventoryWith(), new[] { id }));
        }

        [Test]
        public void DuplicateArticleIsRejected()
        {
            Assert.Throws<ArgumentException>(() => new ItemShop(TestItems.InventoryWith(), new[] { "potion", "potion" }));
        }

        private static ItemShop Shop(Inventory inventory)
        {
            return new ItemShop(inventory, new[] { "potion", "epee-acier", "relique" });
        }
    }
}
