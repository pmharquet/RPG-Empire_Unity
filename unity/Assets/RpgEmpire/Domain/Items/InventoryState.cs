using System.Collections.Generic;

namespace RpgEmpire.Domain.Items
{
    /// <summary>État sérialisable de l'inventaire, pour la sauvegarde.</summary>
    public sealed class InventoryState
    {
        public List<ItemStackState> Items { get; set; } = new List<ItemStackState>();

        public List<string> EquippedItemIds { get; set; } = new List<string>();
    }

    public sealed class ItemStackState
    {
        public string ItemId { get; set; } = "";

        public int Quantity { get; set; }
    }
}
