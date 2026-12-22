using System.Collections.Generic;

namespace RpgEmpire.Runtime.UI.Inventory.Contracts
{
    public interface IShopCatalog
    {
        /// <summary>Articles en vente, dans l'ordre d'affichage (SHP-06).</summary>
        IReadOnlyList<ItemEntry> Articles { get; }
    }
}
