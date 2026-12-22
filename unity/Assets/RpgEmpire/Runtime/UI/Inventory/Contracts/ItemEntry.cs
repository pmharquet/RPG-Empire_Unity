using System;
using RpgEmpire.Domain.Items;

namespace RpgEmpire.Runtime.UI.Inventory.Contracts
{
    /// <summary>Instantané d'un objet possédé ou d'un article en vente.</summary>
    public sealed class ItemEntry
    {
        public ItemEntry(
            string id,
            string name,
            string description,
            ItemCategory category,
            int quantity,
            int buyPrice = 0,
            int resalePrice = 0,
            ItemEffect effect = default,
            bool isEquippable = false,
            bool isEquipped = false)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? id;
            Description = description ?? string.Empty;
            Category = category;
            Quantity = quantity;
            BuyPrice = buyPrice;
            ResalePrice = resalePrice;
            Effect = effect;
            IsEquippable = isEquippable;
            IsEquipped = isEquipped;
        }

        public string Id { get; }

        public string Name { get; }

        public string Description { get; }

        public ItemCategory Category { get; }

        /// <summary>Sans signification pour un article de la boutique, au stock illimité.</summary>
        public int Quantity { get; }

        public int BuyPrice { get; }

        /// <summary>Prix de revente calculé par le domaine ; 0 si l'objet est invendable.</summary>
        public int ResalePrice { get; }

        public ItemEffect Effect { get; }

        public bool IsEquippable { get; }

        public bool IsEquipped { get; }
    }
}
