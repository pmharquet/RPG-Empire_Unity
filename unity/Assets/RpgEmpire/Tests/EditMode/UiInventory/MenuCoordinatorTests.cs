using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Shop;

namespace RpgEmpire.Tests.EditMode.UiInventory
{
    public sealed class MenuCoordinatorTests
    {
        private UiScreenStack _screens = null!;
        private MenuCoordinator _menus = null!;

        [SetUp]
        public void SetUp()
        {
            var game = new FakeGame();
            _screens = new UiScreenStack();
            _menus = new MenuCoordinator(
                new InventoryPresenter(_screens, game, game), new ShopPresenter(_screens, game, game, game));
        }

        [TearDown]
        public void TearDown() => _menus.Dispose();

        [Test]
        public void InventoryKey_ClosesTheInventory()
        {
            _menus.Inventory.Open();
            _screens.EndFrame();

            Press(UiAction.Inventory);

            Assert.IsFalse(_menus.Inventory.IsOpen);
        }

        [Test]
        public void NextTabKey_InShop_OpensSellTab_AndNotTheInventory()
        {
            _menus.OpenShop();
            _screens.EndFrame();

            Press(UiAction.NextTab);
            Assert.IsFalse(_menus.Inventory.IsOpen);
            Assert.AreEqual(ShopTab.Sell, _menus.Shop.Tab);

            Press(UiAction.Interact);
            Assert.IsFalse(_menus.Shop.IsOpen);
        }

        [Test]
        public void KeyThatOpenedTheShop_DoesNotCloseIt()
        {
            _menus.OpenShop();

            Press(UiAction.Interact);
            Assert.IsTrue(_menus.Shop.IsOpen);

            Press(UiAction.Interact);
            Assert.IsFalse(_menus.Shop.IsOpen);
        }

        [Test]
        public void OpenShop_ReplacesTheInventory()
        {
            _menus.Inventory.Open();

            _menus.OpenShop();

            Assert.IsFalse(_menus.Inventory.IsOpen);
            Assert.AreSame(_menus.Shop, _screens.Current);
        }

        [Test]
        public void GameplayInput_IsBlockedUntilTheFrameAfterClosing()
        {
            _menus.OpenShop();
            _screens.EndFrame();
            Assert.IsFalse(_screens.GameplayInputEnabled);

            _menus.Shop.Close();
            Assert.IsFalse(_screens.GameplayInputEnabled);

            _screens.EndFrame();
            Assert.IsTrue(_screens.GameplayInputEnabled);
        }

        [Test]
        public void CloseAll_ReleasesGameplayInputAtOnce()
        {
            _menus.OpenShop();

            _screens.CloseAll();

            Assert.IsFalse(_menus.Shop.IsOpen);
            Assert.IsTrue(_screens.GameplayInputEnabled);
        }

        [Test]
        public void Dispose_LeavesNoScreenOpen()
        {
            _menus.OpenShop();

            _menus.Dispose();

            Assert.IsNull(_screens.Current);
        }

        private void Press(UiAction action)
        {
            _screens.Handle(action);
            _screens.EndFrame();
        }
    }
}
