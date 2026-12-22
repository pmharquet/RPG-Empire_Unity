namespace RpgEmpire.Runtime.UI.Inventory.Contracts
{
    /// <summary>Transactions d'un exemplaire ; le domaine contrôle le solde et les prix.</summary>
    public interface IShopCommands
    {
        CommandResult Buy(string itemId);

        CommandResult Sell(string itemId);
    }
}
