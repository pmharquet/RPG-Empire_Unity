using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Tests.EditMode.Adapters
{
    /// <summary>Données de jeu réduites, assemblées avec les vraies classes du domaine.</summary>
    internal static class TestDefinitions
    {
        public const string GoblinSkin = "peau-gobelin";
        public const string Herb = "herbe-soin";
        public const string Potion = "potion";
        public const string Sword = "epee-acier";
        public const string Shield = "bouclier-carbone";
        public const string Armor = "armure-acier";
        public const string Pickaxe = "pioche";

        public static readonly NpcDefinition Duke = Npc("duc-michel", "Duc_Michel");
        public static readonly NpcDefinition Merchant = Npc("jean-benoit", "Jean-Benoit");
        public static readonly NpcDefinition Villager = Npc("damien", "Damien");

        /// <summary>Carte à la taille du jeu, avec ces seuls murs.</summary>
        public static MapObstacles Map(params CollisionShape[] walls) =>
            new MapObstacles(new CollisionMap(TileRect.FromBounds(0, 0, 200, 200), walls));

        public static GameDefinitions Create() =>
            new GameDefinitions(
                Items(), Quests(), Weapons(), Dialogues(), Zones(), new[] { Sword, Potion }, StartingItems());

        private static NpcDefinition Npc(string id, string name) =>
            new NpcDefinition { Id = id, DisplayName = name };

        private static NewGameData StartingItems() => new NewGameData
        {
            Inventory = new List<SaveItem>
            {
                new SaveItem { ItemId = ItemIds.AstralCoin, Quantity = 150 },
                new SaveItem { ItemId = Potion, Quantity = 1 }
            }
        };

        private static ItemCatalog Items() => new ItemCatalog(new[]
        {
            new ItemDefinition(ItemIds.AstralCoin, "Pièce Astrale", ItemCategory.Misc),
            new ItemDefinition(GoblinSkin, "Peau de Gobelin", ItemCategory.Misc, value: 10),
            new ItemDefinition(Herb, "Herbe de soin", ItemCategory.Quest),
            new ItemDefinition(Potion, "Potion", ItemCategory.Consumable, value: 20, healAmount: 50),
            new ItemDefinition(Sword, "Épée en acier", ItemCategory.Weapon, ItemStyle.Sword, 2, 45),
            new ItemDefinition(Shield, "Bouclier en carbone", ItemCategory.Weapon, ItemStyle.Shield, 3, 90),
            new ItemDefinition(Armor, "Armure en acier", ItemCategory.Outfit, tier: 2, value: 60),
            new ItemDefinition(Pickaxe, "Pioche", ItemCategory.Tool, value: 15)
        });

        private static QuestCatalog Quests() => new QuestCatalog(new[]
        {
            Quest(1, true, QuestPlace.Npc(Duke.Id), QuestObjective.OwnItems(GoblinSkin, 10), 180),
            Quest(3, false, QuestPlace.Board, QuestObjective.KillMonsters("rabbit", 5), 150),
            Quest(8, true, QuestPlace.Board, QuestObjective.OwnItems(Pickaxe, 5), 200)
        });

        private static QuestDefinition Quest(
            int id, bool unique, QuestPlace place, QuestObjective objective, int reward) =>
            new QuestDefinition(id, $"Quête {id}", "Description", "Auteur", unique, place, place, objective,
                new QuestReward(ItemIds.AstralCoin, reward));

        private static CombatCatalog Weapons() => new CombatCatalog(new WeaponsData
        {
            PixelsPerTile = 48,
            ComboWindowSeconds = 0.5,
            Block = new BlockData { DefaultReductionPercent = 60, FrontHalfAngleDegrees = 45f },
            Attacks = new List<AttackData>(),
            Tools = new List<ToolData> { Tool("SW01", WeaponStyle.OneHanded), Tool("BO02", WeaponStyle.Bow) },
            Sets = new List<WeaponSetData>
            {
                new WeaponSetData { Primary = "SW01" },
                new WeaponSetData { Primary = "BO02" }
            }
        });

        private static ToolData Tool(string id, WeaponStyle style) =>
            new ToolData { Id = id, Name = id, Style = style, Attacks = new List<string>() };

        private static DialogueCatalog Dialogues() => new DialogueCatalog(new[]
        {
            Lines(Duke, DialogueResultKind.QuestOffer, DialogueQuestState.Available, true, "Ah !", "Acceptez ?"),
            Lines(Duke, DialogueResultKind.Close, DialogueQuestState.InProgress, false, "Dix peaux."),
            Lines(Duke, DialogueResultKind.QuestTurnIn, DialogueQuestState.ReadyToTurnIn, false, "Déjà ?", "Merci."),
            Lines(Duke, DialogueResultKind.Close, DialogueQuestState.TurnedIn, false, "Bonne route."),
            Lines(Merchant, DialogueResultKind.OpenShop, null, false),
            Lines(Villager, DialogueResultKind.Close, null, false, "Un", "Deux", "Trois")
        });

        private static DialogueDefinition Lines(
            NpcDefinition npc, DialogueResultKind outcome, DialogueQuestState? state, bool choice, params string[] texts)
        {
            var lines = new List<DialogueLine>();
            for (var i = 0; i < texts.Length; i++)
            {
                lines.Add(new DialogueLine { Text = texts[i], Choice = choice && i == texts.Length - 1 });
            }

            return new DialogueDefinition
            {
                Id = $"{npc.Id}-{state}",
                NpcId = npc.Id,
                QuestId = state == null ? (int?)null : 1,
                QuestState = state,
                Outcome = outcome,
                Lines = lines
            };
        }

        /// <summary>« Port » autour du point d'apparition.</summary>
        private static ZoneMap Zones()
        {
            var spawn = NewGame.SpawnPosition;
            return new ZoneMap(new[]
            {
                new Zone("Port", new[]
                {
                    new TilePoint(spawn.X - 5, spawn.Line - 5), new TilePoint(spawn.X + 5, spawn.Line - 5),
                    new TilePoint(spawn.X + 5, spawn.Line + 5), new TilePoint(spawn.X - 5, spawn.Line + 5)
                })
            });
        }
    }
}
