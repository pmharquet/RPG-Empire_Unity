using System;
using System.Collections.Generic;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Inventory.Contracts;

namespace RpgEmpire.Runtime.UI.Shop
{
    public enum ShopTab
    {
        Buy,
        Sell
    }

    public sealed class ShopPresenter : CatalogPresenter
    {
        public const int RowCount = 10;

        private readonly IShopCatalog _catalog;
        private readonly IShopCommands _commands;
        private readonly CatalogBrowser _buying = new CatalogBrowser(RowCount);
        private readonly CatalogBrowser _selling = new CatalogBrowser(RowCount);

        public ShopPresenter(
            UiScreenStack screens, IInventoryReader inventory, IShopCatalog catalog, IShopCommands commands)
            : base(screens, inventory)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        }

        /// <summary>F, par laquelle le marchand a été abordé.</summary>
        public override UiAction? ToggleAction => UiAction.Interact;

        public ShopTab Tab { get; private set; }

        /// <summary>Chaque onglet garde sa place, comme les deux écrans du Java.</summary>
        public override CatalogBrowser Browser => Tab == ShopTab.Buy ? _buying : _selling;

        protected override IReadOnlyList<ItemEntry> Source =>
            Tab == ShopTab.Buy ? _catalog.Articles : Inventory.Items;

        /// <summary>Change d'onglet et y retrouve la place quittée.</summary>
        public void SelectTab(ShopTab tab)
        {
            if (Tab != tab)
            {
                Tab = tab;
                Navigate(() => Browser.SetSource(Source));
            }
        }

        protected override void OnOpened()
        {
            Tab = ShopTab.Buy;
            base.OnOpened();
        }

        protected override bool HandleAction(UiAction action)
        {
            switch (action)
            {
                case UiAction.NextTab:
                    SelectTab(ShopTab.Sell);
                    return true;
                case UiAction.PreviousTab:
                    SelectTab(ShopTab.Buy);
                    return true;
                default:
                    return base.HandleAction(action);
            }
        }

        protected override CommandResult Execute(ItemEntry item)
        {
            if (Tab == ShopTab.Buy)
            {
                return _commands.Buy(item.Id);
            }

            return item.ResalePrice > 0 ? _commands.Sell(item.Id) : CommandResult.NotSellable;
        }

        protected override string DescribeRefusal(CommandResult result, ItemEntry item)
        {
            int missing = item.BuyPrice - Coins;
            return result == CommandResult.NotEnoughCoins && missing > 0
                ? $"Pas assez de pièces : il en manque {missing}."
                : base.DescribeRefusal(result, item);
        }

        protected override CatalogRow CreateRow(ItemEntry item, int index, bool isSelected) =>
            new CatalogRow(index, MenuTexts.NameWithQuantity(item), isSelected);

        protected override ItemDetail CreateDetail(ItemEntry item) =>
            new ItemDetail(
                item.Name,
                item.Description,
                Tab == ShopTab.Buy ? item.BuyPrice : item.ResalePrice,
                MenuTexts.Effect(item.Effect));
    }
}
