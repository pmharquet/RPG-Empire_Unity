namespace RpgEmpire.Domain.Items
{
    public readonly struct EquipmentChange
    {
        public EquipmentChange(EquipmentSlot slot, string? previousItemId, string? currentItemId)
        {
            Slot = slot;
            PreviousItemId = previousItemId;
            CurrentItemId = currentItemId;
        }

        public EquipmentSlot Slot { get; }

        /// <summary>Null si l'emplacement était vide.</summary>
        public string? PreviousItemId { get; }

        /// <summary>Null si l'emplacement est maintenant vide.</summary>
        public string? CurrentItemId { get; }
    }
}
