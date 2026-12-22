namespace RpgEmpire.Domain.Monsters
{
    public sealed class LootEntry
    {
        internal LootEntry(LootEntryData data, string monsterId)
        {
            ItemId = data.ItemId;
            Quantity = data.Quantity;
            Chance = data.Chance;
            DataCheck.That(!string.IsNullOrEmpty(ItemId), monsterId, "loot.itemId est vide");
            DataCheck.Positive(Quantity, monsterId, "loot.quantity");
            DataCheck.That(Chance > 0.0 && Chance <= 1.0, monsterId, "loot.chance doit être dans ]0 ; 1]");
        }

        public string ItemId { get; }

        public int Quantity { get; }

        /// <summary>Probabilité dans ]0 ; 1].</summary>
        public double Chance { get; }
    }
}
