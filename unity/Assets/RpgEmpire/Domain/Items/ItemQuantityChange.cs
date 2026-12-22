namespace RpgEmpire.Domain.Items
{
    public readonly struct ItemQuantityChange
    {
        public ItemQuantityChange(string itemId, int previous, int current)
        {
            ItemId = itemId;
            Previous = previous;
            Current = current;
        }

        public string ItemId { get; }

        public int Previous { get; }

        public int Current { get; }
    }
}
