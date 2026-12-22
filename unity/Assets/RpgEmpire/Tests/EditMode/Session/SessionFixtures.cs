using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.Session
{
    internal static class SessionFixtures
    {
        public const string DukeId = "duc-michel";
        public static readonly Guid PlayerId = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");

        public static GameSession NewSession() => GameSession.StartNew(Definitions(), "Pol", PlayerId);

        public static GameDefinitions Definitions()
        {
            return new GameDefinitions(
                Items(),
                Quests(),
                Combat(),
                Dialogues(),
                Zones(),
                new[] { "epee-acier", "bouclier-carbone", "armure-fer" },
                Start());
        }

        public static NewGameData Start()
        {
            return new NewGameData
            {
                Inventory =
                {
                    new SaveItem { ItemId = "piece-astrale", Quantity = 150 },
                    new SaveItem { ItemId = "boeuf", Quantity = 3 },
                    new SaveItem { ItemId = "potion", Quantity = 1 }
                }
            };
        }

        /// <summary>Monstre d'une seule espèce, sur une carte sans obstacle.</summary>
        public static Monster Monster(string id, params LootEntryData[] loot)
        {
            var catalog = new MonsterCatalog(new MonsterCatalogData
            {
                Ai = new MonsterAiData
                {
                    AggroRadius = 6f, LoseAggroRadius = 8f, LeashRadius = 10f, ReturnStopRadius = 2f,
                    StopDistance = 0.4f, RepathSeconds = 0.3f, WanderPauseSeconds = 2f, WanderRadius = 5f,
                    FleeDistance = 6f, ActiveMargin = 3f, DeathSeconds = 0f, RespawnSeconds = 120f
                },
                Monsters =
                {
                    new MonsterData
                    {
                        Id = id, Name = id, Behaviour = "pursue", MaxHealth = 50, Speed = 3f, BoxWidth = 0.6f, BoxHeight = 1f,
                        Attack = new MonsterAttackData { Damage = 10, CooldownSeconds = 2f, DurationSeconds = 0.5f, Range = 1f },
                        Loot = new List<LootEntryData>(loot)
                    }
                }
            });
            return new Monster(
                catalog.Get(id), catalog.Ai, new TileVector(20.5f, 20.5f), new PathFinder(new OpenGrid()), new SeededRandom(1));
        }

        public static LootEntryData Loot(string itemId) => new LootEntryData { ItemId = itemId, Quantity = 1, Chance = 1 };

        private static ItemCatalog Items()
        {
            return new ItemCatalog(new[]
            {
                new ItemDefinition("piece-astrale", "Pièce Astrale", ItemCategory.Misc),
                new ItemDefinition("peau-gobelin", "Peau de Gobelin", ItemCategory.Misc, value: 10),
                new ItemDefinition("herbe-soin", "Herbe de soin", ItemCategory.Quest),
                new ItemDefinition("potion", "Potion", ItemCategory.Consumable, value: 25, healAmount: 50),
                new ItemDefinition("boeuf", "Bœuf", ItemCategory.Consumable, value: 10, healAmount: 20),
                new ItemDefinition("epee-acier", "Épée en acier", ItemCategory.Weapon, ItemStyle.Sword, 2, 60),
                new ItemDefinition("lance-carbone", "Lance", ItemCategory.Weapon, ItemStyle.Spear, 3, 120),
                new ItemDefinition("arc-fer", "Arc", ItemCategory.Weapon, ItemStyle.Bow, 2, 60),
                new ItemDefinition("fleche-carbone", "Flèche", ItemCategory.Weapon, ItemStyle.Quiver, 3, 120),
                new ItemDefinition("bouclier-carbone", "Bouclier", ItemCategory.Weapon, ItemStyle.Shield, 3, 120),
                new ItemDefinition("armure-fer", "Armure", ItemCategory.Outfit, tier: 1, value: 30)
            });
        }

        private static QuestCatalog Quests()
        {
            QuestPlace duke = QuestPlace.Npc(DukeId);
            QuestPlace board = QuestPlace.Board;
            return new QuestCatalog(new[]
            {
                new QuestDefinition(1, "Gobelins", "", "Duc Michel", true, duke, duke,
                    QuestObjective.OwnItems("peau-gobelin", 10), new QuestReward("piece-astrale", 180)),
                new QuestDefinition(2, "Herbes", "", "Maître Théon", false, board, board,
                    QuestObjective.OwnItems("herbe-soin", 5), new QuestReward("piece-astrale", 100)),
                new QuestDefinition(3, "Lapins", "", "Boucher", false, board, board,
                    QuestObjective.KillMonsters("rabbit", 5), new QuestReward("piece-astrale", 150))
            });
        }

        private static CombatCatalog Combat()
        {
            return new CombatCatalog(new WeaponsData
            {
                PixelsPerTile = 48,
                ComboWindowSeconds = 0.5,
                Block = new BlockData { DefaultReductionPercent = 60, FrontHalfAngleDegrees = 45f },
                Attacks = new List<AttackData>
                {
                    Attack("coup", AttackKind.Melee, 10),
                    Attack("blocage", AttackKind.Block, 0)
                },
                Tools = new List<ToolData>
                {
                    Tool("epee", WeaponStyle.OneHanded, "coup"),
                    Tool("bouclier", WeaponStyle.Shield, "blocage"),
                    Tool("lance", WeaponStyle.Polearm, "coup"),
                    Tool("arc", WeaponStyle.Bow, "coup")
                },
                Sets = new List<WeaponSetData>
                {
                    new WeaponSetData { Primary = "epee", Secondary = "bouclier" },
                    new WeaponSetData { Primary = "lance" },
                    new WeaponSetData { Primary = "arc" }
                }
            });
        }

        private static AttackData Attack(string id, AttackKind kind, int damage)
        {
            return new AttackData
            {
                Id = id, Name = id, Kind = kind, Damage = damage, DurationSeconds = 0.3, CooldownSeconds = 1,
                HitboxPixels = new HitboxData { Width = 80, Height = 40 }
            };
        }

        private static ToolData Tool(string id, WeaponStyle style, string attack)
        {
            return new ToolData { Id = id, Name = id, Style = style, Attacks = new List<string> { attack } };
        }

        private static DialogueCatalog Dialogues()
        {
            return new DialogueCatalog(new[]
            {
                Dialogue("proposition", DialogueQuestState.Available, DialogueResultKind.QuestOffer, true),
                Dialogue("en-cours", DialogueQuestState.InProgress, DialogueResultKind.Close, false),
                Dialogue("a-rendre", DialogueQuestState.ReadyToTurnIn, DialogueResultKind.QuestTurnIn, false),
                Dialogue("rendue", DialogueQuestState.TurnedIn, DialogueResultKind.Close, false),
                new DialogueDefinition { Id = "marchand", NpcId = "jean-benoit", Outcome = DialogueResultKind.OpenShop }
            });
        }

        private static DialogueDefinition Dialogue(string id, DialogueQuestState state, DialogueResultKind outcome, bool choice)
        {
            return new DialogueDefinition
            {
                Id = id, NpcId = DukeId, QuestId = 1, QuestState = state, Outcome = outcome,
                Lines = { new DialogueLine { Text = id }, new DialogueLine { Text = "fin", Choice = choice } }
            };
        }

        /// <summary>« Port » autour du point d'apparition ; « Forêt » en deux zones de même nom, loin de lui.</summary>
        private static ZoneMap Zones()
        {
            SavePosition spawn = NewGame.SpawnPosition;
            return new ZoneMap(new[]
            {
                Square("Port", spawn.X - 5, spawn.Line - 5),
                Square("Forêt", 0, 0),
                Square("Forêt", 10, 0)
            });
        }

        private static Zone Square(string name, double x, double line)
        {
            return new Zone(name, new[]
            {
                new TilePoint(x, line), new TilePoint(x + 10, line),
                new TilePoint(x + 10, line + 10), new TilePoint(x, line + 10)
            });
        }

        private sealed class OpenGrid : IWalkabilityGrid
        {
            public bool IsWalkable(int x, int y) => true;
        }
    }
}
