namespace RpgEmpire.Domain.Items
{
    /// <summary>Ligne d'inventaire en lecture seule.</summary>
    public readonly struct ItemStack
    {
        public ItemStack(ItemDefinition item, int quantity, bool isEquipped)
        {
            Item = item;
            Quantity = quantity;
            IsEquipped = isEquipped;
        }

        public ItemDefinition Item { get; }

        public int Quantity { get; }

        public bool IsEquipped { get; }
    }
}
