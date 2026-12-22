using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Combat;

namespace RpgEmpire.Domain.Save
{
    /// <summary>État de départ. Chaque appel construit une partie neuve : rien n'est partagé avec la précédente.</summary>
    public static class NewGame
    {
        public const int MaxHealth = 100;
        public const int WeaponSet = 1;

        /// <summary>9 h, comme <c>GameClock.DefaultStartHour</c>.</summary>
        public const float TimeOfDay = 9f / 24f;

        private const float PixelsPerTile = 48f;

        /// <summary>Pieds du joueur au Port. Le jeu Java place le centre du sprite en (8300, 2530), 24 px plus haut.</summary>
        public static SavePosition SpawnPosition =>
            new SavePosition { X = 8300f / PixelsPerTile, Line = (2530f / PixelsPerTile) - PlayerMetrics.FeetToCenter };

        /// <param name="playerName">Nom saisi au menu, déjà vérifié non vide par l'interface.</param>
        /// <param name="playerId">Identifiant de la partie.</param>
        /// <param name="start">Contenu de départ, jamais modifié.</param>
        /// <param name="catalog">Quêtes à inscrire.</param>
        public static SaveData Create(string playerName, Guid playerId, NewGameData start, SaveCatalog catalog)
        {
            if (start == null) throw new ArgumentNullException(nameof(start));
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));

            var inventory = new List<SaveItem>();
            foreach (var item in start.Inventory)
            {
                inventory.Add(new SaveItem { ItemId = item.ItemId, Quantity = item.Quantity, Equipped = item.Equipped });
            }

            var quests = new List<SaveQuest>();
            foreach (var id in catalog.QuestIds)
            {
                quests.Add(new SaveQuest { QuestId = id, State = SaveQuestState.Available });
            }

            return new SaveData
            {
                PlayerId = playerId.ToString("D"),
                PlayerName = playerName,
                Position = SpawnPosition,
                Facing = SaveFacing.Down,
                Health = MaxHealth,
                MaxHealth = MaxHealth,
                WeaponSet = WeaponSet,
                Inventory = inventory,
                Quests = quests,
                Herbs = new List<SaveHerb>(),
                TimeOfDay = TimeOfDay,
                PlayTimeSeconds = 0d,
            };
        }
    }
}
