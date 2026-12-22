using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Items;

namespace RpgEmpire.Domain.Shop
{
    /// <summary>
    /// Boutique au stock illimité. Elle agit directement sur l'inventaire du joueur et ne garde aucune copie.
    /// </summary>
    public sealed class ItemShop
    {
        public const int ResalePercent = 50;

        private readonly Inventory _inventory;
        private readonly HashSet<string> _articleIds = new HashSet<string>(StringComparer.Ordinal);

        /// <exception cref="ArgumentException">Article inconnu, en double ou sans prix, ou monnaie absente du catalogue.</exception>
        public ItemShop(Inventory inventory, IEnumerable<string> articleIds)
        {
            _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            if (articleIds == null)
            {
                throw new ArgumentNullException(nameof(articleIds));
            }

            _inventory.Catalog.Get(ItemIds.AstralCoin);

            var articles = new List<ItemDefinition>();
            foreach (var id in articleIds)
            {
                var item = _inventory.Catalog.Get(id);
                if (item.Value == 0 || id == ItemIds.AstralCoin)
                {
                    throw new ArgumentException($"L'article « {id} » n'a pas de prix.", nameof(articleIds));
                }

                if (!_articleIds.Add(id))
                {
                    throw new ArgumentException($"Article « {id} » en double.", nameof(articleIds));
                }

                articles.Add(item);
            }

            Articles = articles.AsReadOnly();
        }

        /// <summary>Articles proposés à l'achat, dans l'ordre des données.</summary>
        public IReadOnlyList<ItemDefinition> Articles { get; }

        /// <summary>Prix de reprise d'un exemplaire, arrondi à l'inférieur ; 0 si l'objet ne se vend pas.</summary>
        public static int GetResalePrice(ItemDefinition item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            return item.Id == ItemIds.AstralCoin ? 0 : (int)((long)item.Value * ResalePercent / 100);
        }

        public ShopResult Buy(string itemId, int quantity = 1)
        {
            RequirePositive(quantity);
            if (itemId == null || !_articleIds.Contains(itemId))
            {
                return ShopResult.Refuse(ShopRefusal.NotForSale);
            }

            var price = (long)_inventory.Catalog.Get(itemId).Value * quantity;
            if (price > _inventory.Money)
            {
                return ShopResult.Refuse(ShopRefusal.NotEnoughMoney);
            }

            return Exchange(ItemIds.AstralCoin, (int)price, itemId, quantity, (int)price);
        }

        /// <summary>
        /// Reprend n'importe quel objet possédé qui a un prix, même absent des articles.
        /// Le prix est arrondi par exemplaire : vendre en lot ou un par un rapporte autant.
        /// </summary>
        public ShopResult Sell(string itemId, int quantity = 1)
        {
            RequirePositive(quantity);
            if (_inventory.Count(itemId) < quantity)
            {
                return ShopResult.Refuse(ShopRefusal.NotOwned);
            }

            var unitPrice = GetResalePrice(_inventory.Catalog.Get(itemId));
            if (unitPrice == 0)
            {
                return ShopResult.Refuse(ShopRefusal.NotSellable);
            }

            var gain = (long)unitPrice * quantity;
            return gain > ItemLimits.MaxQuantity
                ? ShopResult.Refuse(ShopRefusal.StackFull)
                : Exchange(itemId, quantity, ItemIds.AstralCoin, (int)gain, (int)gain);
        }

        // Quantité vendue et argent déjà vérifiés : l'échange ne peut plus échouer que faute de place.
        private ShopResult Exchange(string removedId, int removedQuantity, string addedId, int addedQuantity, int amount)
        {
            return _inventory.TryExchange(removedId, removedQuantity, addedId, addedQuantity)
                ? ShopResult.Accept(amount)
                : ShopResult.Refuse(ShopRefusal.StackFull);
        }

        private static void RequirePositive(int quantity)
        {
            if (quantity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "La quantité doit être positive.");
            }
        }
    }
}
