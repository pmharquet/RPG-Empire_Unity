using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.Save;

namespace RpgEmpire.Tests.EditMode.Adapters
{
    /// <summary>
    /// Avec les vraies données du jeu : tout ce que CHOIX-43 promet est retrouvé à l'identique. Les monstres,
    /// l'attaque en cours et les flèches n'en font pas partie.
    /// </summary>
    public sealed class SaveRoundTripTests
    {
        private const int UniqueQuest = 1;
        private const int RabbitQuest = 7;

        private readonly List<string> _log = new List<string>();
        private string _directory = "";
        private GameDatabase _database = null!;
        private GameDefinitions _definitions = null!;
        private HerbPatches _herbs = null!;
        private SavedGameAdapter _game = null!;

        private GameSession Session => _game.Session!;

        [SetUp]
        public void SetUp()
        {
            _log.Clear();
            _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            StartNewGame(RealSources());
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }

            Assert.That(_log, Is.Empty);
        }

        [Test]
        public void EverythingChoix43Promises_ComesBackIdentical()
        {
            SaveData atStart = Session.Export();
            PlayAWhile();

            (SaveData saved, SaveData loaded) = SaveThenLoad();

            Assert.That(ToJson(loaded), Is.EqualTo(ToJson(saved)));

            // Une donnée restée à sa valeur de départ ne prouverait rien.
            var constant = new[] { nameof(SaveData.Version), nameof(SaveData.PlayerId), nameof(SaveData.PlayerName), nameof(SaveData.MaxHealth) };
            foreach (var property in typeof(SaveData).GetProperties().Where(p => !constant.Contains(p.Name)))
            {
                Assert.That(ToJson(property.GetValue(saved)), Is.Not.EqualTo(ToJson(property.GetValue(atStart))), property.Name);
            }
        }

        [Test]
        public void LoadedGame_ActsLikeTheSavedOne()
        {
            PlayAWhile();
            CombatModifiers modifiers = Session.Combat.Modifiers;
            List<string> quests = DescribeQuests();
            TileVector position = Session.Position;

            SaveThenLoad();

            Assert.That(Session.Combat.Modifiers, Is.EqualTo(modifiers));
            Assert.That(DescribeQuests(), Is.EqualTo(quests));
            Assert.That(CreatePlayer().Position, Is.EqualTo(position));

            int progress = Session.Quests.GetStatus(RabbitQuest).Progress;
            Kill("rabbit", 1);
            Assert.That(Session.Quests.GetStatus(RabbitQuest).Progress, Is.EqualTo(progress + 1));
        }

        [Test]
        public void HarvestedHerb_CannotBeHarvestedTwice_ByLoading()
        {
            string spot = _herbs.Spots[0].Id;
            _game.TrySave();
            Assert.That(_herbs.TryHarvest(spot, Session.Inventory), Is.True);
            _game.TryLoadGame(out _);
            Assert.That(Session.Inventory.Count(HerbPatches.ItemId), Is.Zero, "la récolte non sauvegardée est perdue avec l'herbe");

            Assert.That(_herbs.TryHarvest(spot, Session.Inventory), Is.True);
            _herbs.Tick(20f);
            _game.TrySave();
            _game.TryLoadGame(out _);

            Assert.That(_herbs.TryHarvest(spot, Session.Inventory), Is.False);
            Assert.That(Session.Inventory.Count(HerbPatches.ItemId), Is.EqualTo(1));
            _herbs.Tick(HerbPatches.RegrowthSeconds - 21f);
            Assert.That(_herbs.IsGrown(spot), Is.False, "le délai reprend où il en était");
            _herbs.Tick(1f);
            Assert.That(_herbs.IsGrown(spot), Is.True);
        }

        [Test]
        public void QuestReward_CannotBePaidTwice_ByLoading()
        {
            foreach (QuestDefinition quest in _database.Quests.Quests)
            {
                _game.StartNewGame("Aria");
                Assert.That(Session.Quests.Accept(quest.Id, quest.Giver), Is.EqualTo(QuestAcceptResult.Accepted), quest.Title);
                Fulfil(quest);
                int before = Session.Inventory.Money;
                _game.TrySave();
                Session.Quests.TurnIn(quest.Id, quest.TurnIn);
                _game.TryLoadGame(out _);
                Assert.That(Session.Inventory.Money, Is.EqualTo(before), "une récompense non sauvegardée est perdue avec la quête rendue");

                Assert.That(Session.Quests.TurnIn(quest.Id, quest.TurnIn), Is.EqualTo(QuestTurnInResult.TurnedIn), quest.Title);
                int paid = Session.Inventory.Money;
                Assert.That(paid, Is.EqualTo(before + quest.Reward.Quantity), quest.Title);
                _game.TrySave();
                _game.TryLoadGame(out _);

                Assert.That(Session.Quests.TurnIn(quest.Id, quest.TurnIn), Is.EqualTo(QuestTurnInResult.NotInProgress), quest.Title);
                Assert.That(
                    Session.Quests.Accept(quest.Id, quest.Giver),
                    Is.EqualTo(quest.Unique ? QuestAcceptResult.NotAvailable : QuestAcceptResult.Accepted),
                    quest.Title);
                Assert.That(Session.Quests.TurnIn(quest.Id, quest.TurnIn), Is.Not.EqualTo(QuestTurnInResult.TurnedIn), quest.Title);
                Assert.That(Session.Inventory.Money, Is.EqualTo(paid), quest.Title);
            }
        }

        [Test]
        public void SavedDuringAnAttack_OnlyTheAttackIsLost()
        {
            PlayerSimulation player = CreatePlayer();
            player.Step(1f / 60f, new PlayerInput(new TileVector(0f, 1f), primaryPressed: true));
            Session.MoveTo(player.Position);
            Assert.That(Session.Combat.CurrentAttack, Is.Not.Null);

            (SaveData saved, SaveData loaded) = SaveThenLoad();

            Assert.That(ToJson(loaded), Is.EqualTo(ToJson(saved)));
            Assert.That(Session.Combat.CurrentAttack, Is.Null);
        }

        [Test]
        public void SavedRightAfterDeath_LoadsThePlayerAliveAtThePort()
        {
            PlayAWhile();
            Session.DamagePlayer(100000, default);
            Assert.That(Session.Health.IsDead, Is.True);

            (SaveData saved, SaveData loaded) = SaveThenLoad();

            SaveData fresh = NewGame.Create("Aria", Guid.NewGuid(), _database.CopyNewGame(), _definitions.SaveCatalog);
            Assert.That(ToJson(loaded), Is.EqualTo(ToJson(saved)));
            Assert.That(loaded.Health, Is.EqualTo(loaded.MaxHealth));
            Assert.That(ToJson(loaded.Position), Is.EqualTo(ToJson(fresh.Position)));
        }

        [Test]
        public void UnfinishedConversation_ChangesNothingToSave()
        {
            string before = ToJson(Session.Export());
            int opened = 0;
            foreach (NpcDefinition npc in _database.CopyNpcs())
            {
                if (Session.TryStartDialogue(npc.Id, out Conversation? conversation))
                {
                    conversation!.Advance();
                    opened++;
                }
            }

            Assert.That(opened, Is.GreaterThan(0));
            Assert.That(ToJson(Session.Export()), Is.EqualTo(before));
        }

        /// <summary>Mort et délai de réapparition compris : seuls le butin et les quêtes en gardent la trace.</summary>
        [Test]
        public void KilledMonster_IsNotSaved()
        {
            SaveData before = Session.Export();
            Kill("rabbit", 1);
            SaveData after = Session.Export();

            after.Inventory = before.Inventory;
            Assert.That(ToJson(after), Is.EqualTo(ToJson(before)));
        }

        /// <summary>Ajouter une arme ou allonger une quête ne demande que de changer les données.</summary>
        [Test]
        public void NewItemAndLongerQuest_OnlyInTheData_SurviveASave()
        {
            const string NewSword = "epee-mithril";
            GameDataSources sources = RealSources();
            JObject items = JObject.Parse(sources.Items!);
            JToken sword = items["items"]!.Single(item => (string?)item["id"] == "epee-carbone").DeepClone();
            sword["id"] = NewSword;
            sword["buyable"] = false;
            ((JArray)items["items"]!).Add(sword);
            sources.Items = items.ToString();
            JObject quests = JObject.Parse(sources.Quests!);
            quests["quests"]!.Single(quest => (int)quest["id"]! == RabbitQuest)["objective"]!["quantity"] = 15;
            sources.Quests = quests.ToString();
            StartNewGame(sources);

            Session.Inventory.Add(NewSword, 2);
            Session.Inventory.Equip(NewSword);
            Session.Quests.Accept(RabbitQuest, _database.Quests.Quests.Single(quest => quest.Id == RabbitQuest).Giver);
            Kill("rabbit", 12);
            SaveThenLoad();

            Assert.That(Session.Inventory.Count(NewSword), Is.EqualTo(2));
            Assert.That(Session.Inventory.IsEquipped(NewSword), Is.True);
            Assert.That(Session.Quests.GetStatus(RabbitQuest).Progress, Is.EqualTo(12));
        }

        /// <summary>
        /// Identifiants déjà écrits dans des sauvegardes. En retirer un des données, ou le renommer, ferait perdre l'objet
        /// ou la quête à un joueur : il faut alors une migration.
        /// </summary>
        [Test]
        public void EveryIdAlreadySaved_IsStillAccepted()
        {
            string[] items =
            {
                "piece-astrale", "peau-gobelin", "peau-ogre", "peau-orc", "peau-lucas", "peau-lapin", "peau-lapin-cornu",
                "oreille-gobelin", "herbe-soin", "hache", "pioche", "divers-1", "divers-2", "potion", "boeuf", "porc", "poulet",
                "armure-fer", "armure-acier", "armure-carbone", "lance-ferite", "lance-acier", "lance-carbone",
                "epee-fer", "epee-acier", "epee-carbone", "arc-bois", "arc-fer", "arc-carbone",
                "bouclier-bois", "bouclier-fer", "bouclier-carbone", "fleche-bois", "fleche-fer", "fleche-carbone",
            };
            string[] equipped = { "armure-fer", "lance-acier", "epee-carbone", "arc-bois", "bouclier-fer", "fleche-carbone" };
            SaveData old = Session.Export();
            old.Inventory = items
                .Select(id => new SaveItem { ItemId = id, Quantity = 2, Equipped = equipped.Contains(id) }).ToList();
            old.Quests = Enumerable.Range(1, 8)
                .Select(id => new SaveQuest { QuestId = id, State = SaveQuestState.Accepted, Progress = 5 }).ToList();
            string before = ToJson(old);

            SaveValidationResult read = new SaveValidator(_definitions.SaveCatalog).Repair(old);

            Assert.That(read.Warnings.Select(warning => warning.ToString()), Is.Empty);
            Assert.That(ToJson(read.Data), Is.EqualTo(before));
        }

        private void StartNewGame(GameDataSources sources)
        {
            _database = GameDatabase.Load(sources);
            _definitions = _database.CreateDefinitions(new ZoneMap(Array.Empty<Zone>()));
            _herbs = new HerbPatches(_database.HerbSpots);
            _game = new SavedGameAdapter(
                _definitions,
                new SaveRepository(_directory, new SaveValidator(_definitions.SaveCatalog)),
                _herbs,
                new OpenWorld(),
                _ => { },
                _log.Add);
            _game.StartNewGame("Aria");
        }

        /// <summary>Change chaque donnée enregistrée.</summary>
        private void PlayAWhile()
        {
            Session.Inventory.Add(ItemIds.AstralCoin, 1500000);
            foreach (string item in new[] { "epee-acier", "lance-carbone", "arc-fer", "fleche-carbone", "bouclier-carbone", "armure-fer" })
            {
                Assert.That(Session.Shop.Buy(item).Success, Is.True, item);
                Assert.That(Session.Inventory.Equip(item), Is.EqualTo(EquipResult.Equipped), item);
            }

            foreach (QuestDefinition quest in _database.Quests.Quests)
            {
                Session.Quests.Accept(quest.Id, quest.Giver);
            }

            QuestDefinition unique = _database.Quests.Quests.Single(quest => quest.Id == UniqueQuest);
            Fulfil(unique);
            Session.Quests.TurnIn(unique.Id, unique.TurnIn);
            Kill("rabbit", 6);

            _herbs.TryHarvest(_herbs.Spots[0].Id, Session.Inventory);
            _herbs.Tick(12.5f);
            _herbs.TryHarvest(_herbs.Spots[3].Id, Session.Inventory);

            Session.DamagePlayer(37, default);
            Session.MoveTo(new TileVector(123.456f, 78.901f));
            Session.Combat.Tick(0f, new PlayerInput(new TileVector(-1f, 0f), selectedSet: 2), default);
            Session.Combat.Tick(0f, default, default);
            Session.Tick(333.3f);
        }

        /// <summary>Continue à jouer entre les deux : rien ne doit en rester.</summary>
        private (SaveData Saved, SaveData Loaded) SaveThenLoad()
        {
            Assert.That(_game.TrySave(), Is.True);
            SaveData saved = Session.Export();

            foreach (HerbSpot spot in _herbs.Spots)
            {
                _herbs.TryHarvest(spot.Id, Session.Inventory);
            }

            Session.Inventory.Add("hache", 7);
            Session.MoveTo(new TileVector(1f, 1f));
            Session.Tick(50f);

            Assert.That(_game.TryLoadGame(out _), Is.True);
            Session.Herbs = _herbs.Capture();
            return (saved, Session.Export());
        }

        private void Fulfil(QuestDefinition quest)
        {
            if (quest.Objective.Kind == QuestObjectiveKind.OwnItems)
            {
                Session.Inventory.Add(quest.Objective.TargetId, quest.Objective.Count);
            }
            else
            {
                Kill(quest.Objective.TargetId, quest.Objective.Count);
            }
        }

        private void Kill(string monsterId, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var monster = new Monster(
                    _database.Monsters.Get(monsterId), _database.Monsters.Ai, new TileVector(20.5f, 20.5f),
                    new PathFinder(new OpenWorld()), new SeededRandom(i));
                Assert.That(Session.DamageMonster(monster, 100000), Is.True);
            }
        }

        private PlayerSimulation CreatePlayer()
        {
            var world = new OpenWorld();
            return SessionPlayer.Create(Session, world, world, world);
        }

        private List<string> DescribeQuests() => _database.Quests.Quests
            .Select(quest => Session.Quests.GetStatus(quest.Id))
            .Select(status => $"{status.State} {status.Progress}")
            .ToList();

        private static string ToJson(object? value) => JsonConvert.SerializeObject(value, Formatting.Indented);

        private static GameDataSources RealSources() => new GameDataSources
        {
            Items = ReadData("items.json"),
            Shop = ReadData("shop.json"),
            Quests = ReadData("quests.json"),
            NewGame = ReadData("new-game.json"),
            Npcs = ReadData("npcs.json"),
            Monsters = ReadData("monsters.json"),
            Herbs = ReadData("herbs.json"),
            Dialogues = ReadData("dialogues.json"),
            Weapons = ReadData("weapons.json")
        };

        private static string ReadData(string name) =>
            File.ReadAllText(Path.Combine(SourceFolder(), "..", "..", "..", "Data", name));

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

        /// <summary>Monde sans obstacle ni monstre.</summary>
        private sealed class OpenWorld : IPlayerObstacles, IArrowObstacles, IPlayerTargets, IWalkabilityGrid
        {
            public IReadOnlyList<ArrowTarget> Living => Array.Empty<ArrowTarget>();

            public bool IsBlocked(TileRect footprint) => false;

            public bool IsWalkable(int x, int y) => true;

            public bool TryGetContact(TileVector from, TileVector to, float radius, out float distance)
            {
                distance = 0f;
                return false;
            }

            public void Hurt(int targetId, int damage)
            {
            }
        }
    }
}
