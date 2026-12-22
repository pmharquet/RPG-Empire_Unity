#nullable enable

using System.Collections.Generic;

namespace RpgEmpire.Domain.Dialogue
{
    public enum NpcRole
    {
        Villager,
        QuestGiver,
        Merchant
    }

    /// <summary>Contenu de Data/npcs.json.</summary>
    public sealed class NpcFile
    {
        public int Version { get; set; }
        public List<NpcDefinition> Npcs { get; set; } = new List<NpcDefinition>();
    }

    public sealed class NpcDefinition
    {
        public string Id { get; set; } = "";
        public string DisplayName { get; set; } = "";

        /// <summary>Position des pieds en tuiles : X vers la droite, Y vers le haut depuis le bas de la carte.</summary>
        public float X { get; set; }

        public float Y { get; set; }

        /// <summary>Chemin relatif au dossier assets/ du jeu Java.</summary>
        public string Image { get; set; } = "";

        public NpcRole Role { get; set; }
    }
}
