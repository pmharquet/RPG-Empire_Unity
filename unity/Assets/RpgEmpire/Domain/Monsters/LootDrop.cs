namespace RpgEmpire.Domain.Monsters
{
    /// <summary>Objet effectivement lâché.</summary>
    public readonly struct LootDrop
    {
        public LootDrop(string itemId, int quantity)
        {
            ItemId = itemId;
            Quantity = quantity;
        }

        public string ItemId { get; }

        public int Quantity { get; }
    }
}
