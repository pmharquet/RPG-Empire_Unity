namespace RpgEmpire.Runtime.Data
{
    /// <summary>Textes JSON de Data/, fournis par l'appelant. Tous sont obligatoires.</summary>
    public sealed class GameDataSources
    {
        /// <summary>items.json</summary>
        public string? Items { get; set; }

        /// <summary>shop.json</summary>
        public string? Shop { get; set; }

        /// <summary>quests.json</summary>
        public string? Quests { get; set; }

        /// <summary>new-game.json</summary>
        public string? NewGame { get; set; }

        /// <summary>npcs.json</summary>
        public string? Npcs { get; set; }

        /// <summary>monsters.json</summary>
        public string? Monsters { get; set; }

        /// <summary>herbs.json</summary>
        public string? Herbs { get; set; }

        /// <summary>dialogues.json</summary>
        public string? Dialogues { get; set; }

        /// <summary>weapons.json</summary>
        public string? Weapons { get; set; }
    }
}
