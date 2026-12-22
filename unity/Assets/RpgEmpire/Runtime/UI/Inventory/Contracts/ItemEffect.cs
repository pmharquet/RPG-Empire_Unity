namespace RpgEmpire.Runtime.UI.Inventory.Contracts
{
    public enum ItemEffectKind
    {
        None,
        DamageBonus,
        Heal,
        FrontalBlockPercent,
        DamageReductionPercent
    }

    /// <summary>Effet chiffré d'un objet ; sa mise en mots est faite par l'interface.</summary>
    public readonly struct ItemEffect
    {
        public ItemEffect(ItemEffectKind kind, int amount)
        {
            Kind = kind;
            Amount = amount;
        }

        public ItemEffectKind Kind { get; }

        public int Amount { get; }
    }
}
