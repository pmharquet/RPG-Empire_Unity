namespace RpgEmpire.Domain.Shop
{
    /// <summary>Issue d'un achat ou d'une vente.</summary>
    public readonly struct ShopResult
    {
        private ShopResult(ShopRefusal refusal, int amount)
        {
            Refusal = refusal;
            Amount = amount;
        }

        public bool Success => Refusal == ShopRefusal.None;

        public ShopRefusal Refusal { get; }

        /// <summary>Pièces payées ou reçues ; 0 en cas de refus.</summary>
        public int Amount { get; }

        internal static ShopResult Accept(int amount) => new ShopResult(ShopRefusal.None, amount);

        internal static ShopResult Refuse(ShopRefusal refusal) => new ShopResult(refusal, 0);
    }
}
