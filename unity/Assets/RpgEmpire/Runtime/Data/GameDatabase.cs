using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Interaction;

namespace RpgEmpire.Runtime.Data
{
    /// <summary>Toutes les définitions du jeu, lues une fois depuis les JSON de Data/ puis immuables.</summary>
    public sealed class GameDatabase
    {
        private readonly IReadOnlyList<NpcDefinition> _npcs;
        private readonly NewGameData _newGame;

        internal GameDatabase(
            ItemCatalog items,
            IReadOnlyDictionary<ItemCategory, string> categoryNames,
            MonsterCatalog monsters,
            IReadOnlyList<HerbSpot> herbSpots,
            string merchantId,
            IReadOnlyList<string> shopArticleIds,
            QuestCatalog quests,
            IReadOnlyDictionary<int, string> questSummaries,
            NewGameData newGame,
            IReadOnlyList<NpcDefinition> npcs,
            DialogueCatalog dialogues,
            CombatCatalog combat)
        {
            Items = items;
            CategoryNames = categoryNames;
            Monsters = monsters;
            HerbSpots = herbSpots;
            MerchantId = merchantId;
            ShopArticleIds = shopArticleIds;
            Quests = quests;
            QuestSummaries = questSummaries;
            _newGame = newGame;
            _npcs = npcs;
            Dialogues = dialogues;
            Combat = combat;
        }

        public ItemCatalog Items { get; }

        /// <summary>Libellé affiché de chaque catégorie d'inventaire.</summary>
        public IReadOnlyDictionary<ItemCategory, string> CategoryNames { get; }

        /// <summary>Types de monstres, avec leurs butins.</summary>
        public MonsterCatalog Monsters { get; }

        /// <summary>Emplacements des herbes de soin. À passer à HerbPatches.</summary>
        public IReadOnlyList<HerbSpot> HerbSpots { get; }

        public string MerchantId { get; }

        /// <summary>Seuls objets achetables, dans l'ordre d'affichage. À passer à ItemShop.</summary>
        public IReadOnlyList<string> ShopArticleIds { get; }

        public QuestCatalog Quests { get; }

        /// <summary>Résumé de l'objectif de chaque quête, sans la progression.</summary>
        public IReadOnlyDictionary<int, string> QuestSummaries { get; }

        public DialogueCatalog Dialogues { get; }

        public CombatCatalog Combat { get; }

        /// <exception cref="ArgumentNullException"><paramref name="sources"/> est nul.</exception>
        /// <exception cref="GameDataException">Au moins une donnée est absente ou invalide.</exception>
        public static GameDatabase Load(GameDataSources sources)
        {
            return new GameDatabaseLoader().Load(sources ?? throw new ArgumentNullException(nameof(sources)));
        }

        /// <summary>Définitions complètes attendues par la session de jeu.</summary>
        /// <param name="zones">Zones de la carte : elles viennent de Tiled, pas de Data/.</param>
        public GameDefinitions CreateDefinitions(ZoneMap zones)
        {
            return new GameDefinitions(Items, Quests, Combat, Dialogues, zones, ShopArticleIds, CopyNewGame());
        }

        /// <summary>Copie du contenu de départ : son type est modifiable, la base ne l'est pas.</summary>
        public NewGameData CopyNewGame()
        {
            return new NewGameData
            {
                SchemaVersion = _newGame.SchemaVersion,
                Inventory = _newGame.Inventory.Select(item => new SaveItem
                {
                    ItemId = item.ItemId,
                    Quantity = item.Quantity,
                    Equipped = item.Equipped
                }).ToList()
            };
        }

        /// <summary>Copie des PNJ : leur type est modifiable, la base ne l'est pas. À appeler une fois, pas à chaque frame.</summary>
        public IReadOnlyList<NpcDefinition> CopyNpcs()
        {
            return _npcs.Select(npc => new NpcDefinition
            {
                Id = npc.Id,
                DisplayName = npc.DisplayName,
                X = npc.X,
                Y = npc.Y,
                Image = npc.Image,
                Role = npc.Role
            }).ToList().AsReadOnly();
        }
    }
}
