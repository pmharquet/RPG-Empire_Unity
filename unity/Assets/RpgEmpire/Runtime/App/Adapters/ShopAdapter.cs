using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Shop;
using RpgEmpire.Runtime.UI.Inventory.Contracts;

namespace RpgEmpire.Runtime.App.Adapters
{
    public sealed class ShopAdapter : IShopCatalog, IShopCommands
    {
        private readonly ItemShop _shop;

        public ShopAdapter(ItemShop shop)
        {
            _shop = shop ?? throw new ArgumentNullException(nameof(shop));
            Articles = shop.Articles.Select(item => ItemEntries.Create(item, 1, false)).ToList();
        }

        public IReadOnlyList<ItemEntry> Articles { get; }

        public CommandResult Buy(string itemId) => ToCommandResult(_shop.Buy(itemId).Refusal);

        public CommandResult Sell(string itemId) => ToCommandResult(_shop.Sell(itemId).Refusal);

        private static CommandResult ToCommandResult(ShopRefusal refusal)
        {
            switch (refusal)
            {
                case ShopRefusal.None: return CommandResult.Success;
                case ShopRefusal.NotEnoughMoney: return CommandResult.NotEnoughCoins;
                case ShopRefusal.NotOwned: return CommandResult.NotOwned;
                case ShopRefusal.NotSellable: return CommandResult.NotSellable;
                default: return CommandResult.Refused;
            }
        }
    }
}
