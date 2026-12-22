namespace RpgEmpire.Runtime.UI.Inventory.Contracts
{
    public interface IInventoryCommands
    {
        /// <summary>Équipe l'objet et libère l'emplacement qu'il occupe (INV-05).</summary>
        CommandResult Equip(string itemId);

        CommandResult Unequip(string itemId);

        CommandResult Consume(string itemId);
    }
}
