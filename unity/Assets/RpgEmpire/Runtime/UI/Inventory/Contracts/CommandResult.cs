namespace RpgEmpire.Runtime.UI.Inventory.Contracts
{
    /// <summary>Réponse du domaine à une commande ; tout sauf <see cref="Success"/> est un refus.</summary>
    public enum CommandResult
    {
        Success,
        NotEnoughCoins,
        NotSellable,
        NotOwned,
        NotUsable,
        HealthFull,
        ItemEquipped,
        Refused
    }
}
