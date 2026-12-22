using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Session
{
    /// <summary>Données du jeu en lecture seule, partagées par toutes les parties.</summary>
    public sealed class GameDefinitions
    {
        public GameDefinitions(
            ItemCatalog items,
            QuestCatalog quests,
            CombatCatalog combat,
            DialogueCatalog dialogues,
            ZoneMap zones,
            IReadOnlyList<string> shopItemIds,
            NewGameData newGame)
        {
            Items = items ?? throw new ArgumentNullException(nameof(items));
            Quests = quests ?? throw new ArgumentNullException(nameof(quests));
            Combat = combat ?? throw new ArgumentNullException(nameof(combat));
            Dialogues = dialogues ?? throw new ArgumentNullException(nameof(dialogues));
            Zones = zones ?? throw new ArgumentNullException(nameof(zones));
            ShopItemIds = shopItemIds ?? throw new ArgumentNullException(nameof(shopItemIds));
            NewGame = newGame ?? throw new ArgumentNullException(nameof(newGame));
            SaveCatalog = new SaveCatalog(Items, Quests);
        }

        public ItemCatalog Items { get; }

        public QuestCatalog Quests { get; }

        public CombatCatalog Combat { get; }

        public DialogueCatalog Dialogues { get; }

        public ZoneMap Zones { get; }

        public IReadOnlyList<string> ShopItemIds { get; }

        /// <summary>Contenu de départ d'une nouvelle partie.</summary>
        public NewGameData NewGame { get; }

        /// <summary>Ce qu'une sauvegarde peut contenir : tous les objets et toutes les quêtes ci-dessus.</summary>
        public SaveCatalog SaveCatalog { get; }
    }
}
