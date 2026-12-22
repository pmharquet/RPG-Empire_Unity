namespace RpgEmpire.Domain.Items
{
    /// <summary>Limites communes à l'inventaire, à la boutique et à la sauvegarde.</summary>
    public static class ItemLimits
    {
        /// <summary>Plus grande pile possible. Une limite plus basse ferait disparaître des objets à la sauvegarde.</summary>
        public const int MaxQuantity = int.MaxValue;
    }
}
