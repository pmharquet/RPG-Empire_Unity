using System.Collections.Generic;

namespace RpgEmpire.Domain.Save
{
    /// <summary>Contenu de <c>Data/new-game.json</c> : ce que le joueur possède au départ.</summary>
    public sealed class NewGameData
    {
        public int SchemaVersion { get; set; }

        public List<SaveItem> Inventory { get; set; } = new List<SaveItem>();
    }
}
