using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Items;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Inventory.Contracts;
using RpgEmpire.Runtime.UI.Shop;

namespace RpgEmpire.Tests.EditMode.UiInventory
{
    public sealed class ShopPresenterTests
    {
        private FakeGame _game = null!;
        private UiScreenStack _screens = null!;
        private ShopPresenter _presenter = null!;

        [SetUp]
        public void SetUp()
        {
            _game = new FakeGame { Coins = 100 };
            _screens = new UiScreenStack();
            _presenter = new ShopPresenter(_screens, _game, _game, _game);
        }

        [TearDown]
        public void TearDown() => _presenter.Dispose();

        [Test]
        public void Tabs_FollowSellAndBuyKeys()
        {
            _game.AddWeapons(_game.ForSale, 3);
            _presenter.Open();
            Assert.AreEqual(3, _presenter.Rows.Count);

            _presenter.Handle(UiAction.NextTab);
            Assert.AreEqual(ShopTab.Sell, _presenter.Tab);
            Assert.IsEmpty(_presenter.Rows);

            _presenter.Handle(UiAction.PreviousTab);
            Assert.AreEqual(ShopTab.Buy, _presenter.Tab);
            Assert.AreEqual(3, _presenter.Rows.Count);
        }

        [Test]
        public void EachTab_KeepsItsOwnPlace()
        {
            _game.AddWeapons(_game.ForSale, 15);
            _game.Owned.Add(FakeGame.Item("Potion", ItemCategory.Consumable, 2, 25));
            _presenter.Open();
            _presenter.SelectItem(14);
            Assert.AreEqual(5, _presenter.Browser.ScrollOffset, "10 lignes visibles");

            _presenter.SelectTab(ShopTab.Sell);
            Assert.AreEqual(ItemCategory.Weapon, _presenter.Browser.Category);
            Assert.AreEqual(BrowserFocus.Categories, _presenter.Browser.Focus);
            Assert.AreEqual(0, _presenter.Browser.ScrollOffset);

            _presenter.SelectCategory(ItemCategory.Consumable);
            _presenter.SelectItem(0);
            _presenter.SelectTab(ShopTab.Buy);
            Assert.AreEqual("arme-14", _presenter.Detail!.Name);
            Assert.AreEqual(5, _presenter.Browser.ScrollOffset);

            _presenter.SelectTab(ShopTab.Sell);
            Assert.AreEqual("Potion", _presenter.Detail!.Name);
        }

        [Test]
        public void BuyingAfterSelling_StartsFromThePlaceOfTheBuyTab()
        {
            _game.Owned.Add(FakeGame.Item("Potion", ItemCategory.Consumable, 2, 25));
            _game.ForSale.Add(FakeGame.Item("Potion", ItemCategory.Consumable, 1, 25));
            _presenter.Open();
            Press(
                UiAction.NextTab, UiAction.Down, UiAction.Down, UiAction.Right, UiAction.Use, UiAction.PreviousTab);
            Assert.AreEqual(ItemCategory.Weapon, _presenter.Browser.Category);

            Press(UiAction.Down, UiAction.Down, UiAction.Right, UiAction.Use);

            Assert.AreEqual(new[] { "sell Potion", "buy Potion" }, _game.Calls);
        }

        [Test]
        public void Reopening_StartsOnBuyTab()
        {
            _presenter.Open();
            _presenter.SelectTab(ShopTab.Sell);
            _presenter.Close();

            _presenter.Open();

            Assert.AreEqual(ShopTab.Buy, _presenter.Tab);
        }

        [Test]
        public void Reopening_KeepsThePlaceOfBothTabs()
        {
            _game.AddWeapons(_game.ForSale, 3);
            _game.Owned.Add(FakeGame.Item("Potion", ItemCategory.Consumable));
            _presenter.Open();
            _presenter.SelectItem(1);
            _presenter.SelectTab(ShopTab.Sell);
            _presenter.SelectCategory(ItemCategory.Consumable);
            _presenter.SelectItem(0);

            _presenter.Close();
            _presenter.Open();
            Assert.AreEqual("arme-1", _presenter.Detail!.Name);

            _presenter.SelectTab(ShopTab.Sell);
            Assert.AreEqual("Potion", _presenter.Detail!.Name);
        }

        [Test]
        public void Buy_SpendsCoins()
        {
            _game.AddWeapons(_game.ForSale, 1);
            OpenOnFirstItem();

            _presenter.Activate();

            Assert.AreEqual(70, _presenter.Coins);
            Assert.AreEqual(1, _game.Owned.Single().Quantity);
            Assert.IsEmpty(_presenter.Refusal);
        }

        [Test]
        public void Buy_AcceptsExactBalance()
        {
            _game.Coins = 30;
            _game.AddWeapons(_game.ForSale, 1);
            OpenOnFirstItem();

            _presenter.Activate();

            Assert.AreEqual(0, _presenter.Coins);
            Assert.IsEmpty(_presenter.Refusal);
        }

        [Test]
        public void Buy_WithInsufficientBalance_ExplainsWhatIsMissing()
        {
            _game.Coins = 18;
            _game.AddWeapons(_game.ForSale, 1);
            OpenOnFirstItem();

            _presenter.Activate();

            Assert.AreEqual("Pas assez de pièces : il en manque 12.", _presenter.Refusal);
            Assert.AreEqual(18, _presenter.Coins);
            Assert.IsEmpty(_game.Owned);
        }

        [TestCase(1, 0)]
        [TestCase(2, 1)]
        [TestCase(5, 2)]
        [TestCase(6, 3)]
        public void EveryFullDoubleClick_Buys(int clicks, int bought)
        {
            _game.AddWeapons(_game.ForSale, 1);
            _presenter.Open();

            ClickQuickly(clicks);

            Assert.AreEqual(100 - (30 * bought), _presenter.Coins);
            Assert.AreEqual(Enumerable.Repeat("buy arme-0", bought), _game.Calls);
        }

        [Test]
        public void QuickClicks_StopAtTheEndOfTheStack()
        {
            _game.AddWeapons(_game.Owned, 2);
            _presenter.Open();
            _presenter.SelectTab(ShopTab.Sell);

            ClickQuickly(6);
            Assert.AreEqual(new[] { "sell arme-0" }, _game.Calls, "arme-1 a pris la place d'arme-0");

            ClickQuickly(2);
            Assert.AreEqual(new[] { "sell arme-0", "sell arme-1" }, _game.Calls);
        }

        [Test]
        public void Sell_ShowsAndPaysResalePrice()
        {
            _game.AddWeapons(_game.Owned, 1);
            _presenter.Open();
            _presenter.SelectTab(ShopTab.Sell);
            _presenter.SelectItem(0);
            Assert.AreEqual(15, _presenter.Detail!.Value);

            _presenter.Activate();

            Assert.AreEqual(115, _presenter.Coins);
            Assert.IsEmpty(_presenter.Rows);
            Assert.AreEqual(BrowserFocus.Categories, _presenter.Browser.Focus);
        }

        [Test]
        public void SellingFirstItem_ShowsTheOneTakingItsPlace()
        {
            _game.AddWeapons(_game.Owned, 2);
            _presenter.Open();
            _presenter.SelectTab(ShopTab.Sell);
            _presenter.SelectItem(0);
            string? shown = null;
            _presenter.Changed += () => shown = _presenter.Detail?.Name;

            _presenter.Activate();

            Assert.AreEqual(0, _presenter.Browser.SelectedIndex);
            Assert.AreEqual("arme-1", shown);
        }

        [Test]
        public void Sell_RefusesWorthlessItem()
        {
            _game.Owned.Add(FakeGame.Item("Relique", ItemCategory.Weapon));
            _presenter.Open();
            _presenter.SelectTab(ShopTab.Sell);
            _presenter.SelectItem(0);

            _presenter.Activate();

            Assert.AreEqual("Cet objet ne se vend pas.", _presenter.Refusal);
            Assert.IsEmpty(_game.Calls);
        }

        [Test]
        public void BuyingAfterSelling_KeepsBothTransactions()
        {
            _game.AddWeapons(_game.Owned, 1);
            _game.ForSale.Add(FakeGame.Item("Potion", ItemCategory.Weapon, 1, 25));
            using (var inventory = new InventoryPresenter(_screens, _game, _game))
            {
                _presenter.Open();
                _presenter.SelectTab(ShopTab.Sell);
                _presenter.SelectItem(0);
                _presenter.Activate();
                _presenter.SelectTab(ShopTab.Buy);
                _presenter.SelectItem(0);
                _presenter.Activate();
                _presenter.Close();
                inventory.Open();

                Assert.AreEqual(100 + 15 - 25, inventory.Coins);
                Assert.AreEqual(new[] { "Potion (x1)" }, inventory.Rows.Select(row => row.Label).ToArray());
            }
        }

        /// <summary>Une série de clics rapprochés sur la première ligne, numérotés comme par UI Toolkit.</summary>
        private void ClickQuickly(int clicks)
        {
            for (int count = 1; count <= clicks; count++)
            {
                _presenter.ClickItem(_presenter.Rows[0].Index, count);
            }
        }

        private void Press(params UiAction[] keys)
        {
            foreach (UiAction key in keys)
            {
                _presenter.Handle(key);
            }
        }

        private void OpenOnFirstItem()
        {
            _presenter.Open();
            _presenter.SelectItem(0);
        }
    }
}
