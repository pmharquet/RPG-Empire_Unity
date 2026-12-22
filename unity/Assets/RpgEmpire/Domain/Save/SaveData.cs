using System.Collections.Generic;

namespace RpgEmpire.Domain.Save
{
    /// <summary>
    /// État complet d'une partie, tel qu'il est écrit dans le fichier de sauvegarde. Un fichier incomplet peut laisser
    /// des références nulles : seul le résultat de <see cref="SaveValidator.Repair"/> garantit qu'elles sont remplies.
    /// </summary>
    public sealed class SaveData
    {
        /// <summary>Version du format. À incrémenter, avec une migration, à chaque changement incompatible.</summary>
        public const int CurrentVersion = 1;

        public int Version { get; set; } = CurrentVersion;
        public string PlayerId { get; set; } = null!;
        public string PlayerName { get; set; } = null!;
        public SavePosition Position { get; set; } = null!;

        /// <summary>Une valeur de <see cref="SaveFacing"/>.</summary>
        public string Facing { get; set; } = null!;

        public int Health { get; set; }
        public int MaxHealth { get; set; }

        /// <summary>Set d'armes équipé, de 1 à 3.</summary>
        public int WeaponSet { get; set; }

        public List<SaveItem> Inventory { get; set; } = null!;
        public List<SaveQuest> Quests { get; set; } = null!;

        /// <summary>Herbes cueillies qui repoussent. Une herbe absente de la liste est poussée.</summary>
        public List<SaveHerb> Herbs { get; set; } = null!;

        /// <summary>Moment du cycle jour/nuit dans [0 ; 1[, 0 = minuit.</summary>
        public float TimeOfDay { get; set; } = NewGame.TimeOfDay;

        public double PlayTimeSeconds { get; set; }
    }

    /// <summary>Position logique des pieds, en tuiles : X vers la droite, Line vers le haut depuis le bas de la carte.</summary>
    public sealed class SavePosition
    {
        public float X { get; set; }
        public float Line { get; set; }
    }

    public sealed class SaveItem
    {
        public string ItemId { get; set; } = null!;
        public int Quantity { get; set; }
        public bool Equipped { get; set; }
    }

    public sealed class SaveQuest
    {
        public int QuestId { get; set; }

        /// <summary>Une valeur de <see cref="SaveQuestState"/>.</summary>
        public string State { get; set; } = null!;

        public int Progress { get; set; }

        /// <summary>Nombre de fois où la quête a été rendue.</summary>
        public int TimesTurnedIn { get; set; }
    }

    public sealed class SaveHerb
    {
        /// <summary>Identifiant de l'emplacement sur la carte.</summary>
        public string HerbId { get; set; } = null!;

        public double RemainingSeconds { get; set; }
    }

    public static class SaveFacing
    {
        public const string Up = "up";
        public const string Down = "down";
        public const string Left = "left";
        public const string Right = "right";

        public static bool IsKnown(string value) =>
            value == Up || value == Down || value == Left || value == Right;
    }

    public static class SaveQuestState
    {
        public const string Available = "available";
        public const string Accepted = "accepted";
        public const string Ready = "ready";
        public const string Completed = "completed";

        public static bool IsKnown(string value) =>
            value == Available || value == Accepted || value == Ready || value == Completed;
    }
}
