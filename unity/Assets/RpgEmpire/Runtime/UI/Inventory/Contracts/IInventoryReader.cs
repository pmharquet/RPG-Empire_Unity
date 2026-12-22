using System;
using System.Collections.Generic;

namespace RpgEmpire.Runtime.UI.Inventory.Contracts
{
    /// <summary>
    /// Lecture de l'unique inventaire du joueur. L'inventaire et la boutique doivent recevoir
    /// la même instance (BUG-16).
    /// </summary>
    public interface IInventoryReader
    {
        /// <summary>Levé après toute modification des objets, de l'équipement ou du solde.</summary>
        event Action Changed;

        /// <summary>Quantité de pièces astrales.</summary>
        int Coins { get; }

        IReadOnlyList<ItemEntry> Items { get; }
    }
}
