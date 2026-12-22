using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Items;
using RpgEmpire.Runtime.UI.Inventory.Contracts;

namespace RpgEmpire.Tests.EditMode.UiInventory
{
    /// <summary>Domaine minimal en mémoire, partagé par l'inventaire et la boutique.</summary>
    internal sealed class FakeGame :
        IInventoryReader, IInventoryCommands, IShopCatalog, IShopCommands
    {
        public event Action? Changed;

        public List<ItemEntry> Owned { get; } = new List<ItemEntry>();

        public List<ItemEntry> ForSale { get; } = new List<ItemEntry>();

        public List<string> Calls { get; } = new List<string>();

        public CommandResult NextResult { get; set; } = CommandResult.Success;

        public int Coins { get; set; }

        public IReadOnlyList<ItemEntry> Items => Owned;

        public IReadOnlyList<ItemEntry> Articles => ForSale;

        public static ItemEntry Item(
            string id,
            ItemCategory category,
            int quantity = 1,
            int price = 0,
            ItemEffect effect = default,
            bool isEquipped = false)
        {
            bool isEquippable = category == ItemCategory.Weapon || category == ItemCategory.Outfit;
            return new ItemEntry(
                id, id, "Description", category, quantity, price, price / 2, effect, isEquippable, isEquipped);
        }

        public void AddWeapons(List<ItemEntry> target, int count, int price = 30)
        {
            for (int i = 0; i < count; i++)
            {
                target.Add(Item($"arme-{i}", ItemCategory.Weapon, 1, price));
            }
        }

        public void RaiseChanged() => Changed?.Invoke();

        public CommandResult Equip(string itemId) => Run("equip", itemId, () => SetEquipped(itemId, true));

        public CommandResult Unequip(string itemId) => Run("unequip", itemId, () => SetEquipped(itemId, false));

        public CommandResult Consume(string itemId) => Run("consume", itemId, () => AddQuantity(itemId, -1));

        public CommandResult Buy(string itemId)
        {
            ItemEntry article = ForSale.Single(item => item.Id == itemId);
            if (article.BuyPrice > Coins)
            {
                return CommandResult.NotEnoughCoins;
            }

            return Run("buy", itemId, () =>
            {
                Coins -= article.BuyPrice;
                if (Owned.All(item => item.Id != itemId))
                {
                    Owned.Add(article);
                }
                else
                {
                    AddQuantity(itemId, 1);
                }
            });
        }

        public CommandResult Sell(string itemId)
        {
            return Run("sell", itemId, () =>
            {
                Coins += Owned.Single(item => item.Id == itemId).ResalePrice;
                AddQuantity(itemId, -1);
            });
        }

        private CommandResult Run(string command, string itemId, Action apply)
        {
            Calls.Add($"{command} {itemId}");
            if (NextResult == CommandResult.Success)
            {
                apply();
                RaiseChanged();
            }

            return NextResult;
        }

        private void AddQuantity(string itemId, int delta)
        {
            Replace(itemId, item => item.Quantity + delta, item => item.IsEquipped);
        }

        private void SetEquipped(string itemId, bool isEquipped)
        {
            Replace(itemId, item => item.Quantity, _ => isEquipped);
        }

        private void Replace(string itemId, Func<ItemEntry, int> quantity, Func<ItemEntry, bool> isEquipped)
        {
            int index = Owned.FindIndex(item => item.Id == itemId);
            ItemEntry old = Owned[index];
            Owned[index] = new ItemEntry(
                old.Id, old.Name, old.Description, old.Category, quantity(old), old.BuyPrice, old.ResalePrice,
                old.Effect, old.IsEquippable, isEquipped(old));
        }
    }
}
