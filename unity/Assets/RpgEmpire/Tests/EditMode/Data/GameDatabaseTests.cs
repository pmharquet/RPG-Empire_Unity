using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Shop;

namespace RpgEmpire.Tests.EditMode.Data
{
    /// <summary>Charge les vrais fichiers de Data/, puis des copies altérées.</summary>
    public sealed class GameDatabaseTests
    {
        private static readonly string DataFolder =
            Path.GetFullPath(Path.Combine(SourceFolder(), "..", "..", "..", "Data"));

        private GameDatabase _database = null!;

        [OneTimeSetUp]
        public void LoadRealFiles()
        {
            _database = GameDatabase.Load(RealSources());
        }

        [Test]
        public void Objets_ConvertisVersLeDomaine()
        {
            Assert.That(_database.Items.Items.Count, Is.EqualTo(35));

            var spear = _database.Items.Get("lance-acier");
            Assert.That(spear.Name, Is.EqualTo("Lance en acier"));
            Assert.That(spear.Category, Is.EqualTo(ItemCategory.Weapon));
            Assert.That(spear.Slot, Is.EqualTo(EquipmentSlot.Spear));
            Assert.That(spear.Tier, Is.EqualTo(2));
            Assert.That(spear.Value, Is.EqualTo(60));

            Assert.That(_database.Items.Get("armure-carbone").Slot, Is.EqualTo(EquipmentSlot.Outfit));
            Assert.That(_database.Items.Get("fleche-bois").Slot, Is.EqualTo(EquipmentSlot.Quiver));
            Assert.That(_database.Items.Get("potion").HealAmount, Is.EqualTo(50));
            Assert.That(_database.Items.Get("boeuf").Name, Is.EqualTo("Bœuf"));
            Assert.That(_database.CategoryNames[ItemCategory.Quest], Is.EqualTo("Objet de quête"));
        }

        /// <summary>« Blablabla » dans le Java (CHOIX-26).</summary>
        [Test]
        public void PieceAstrale_DecriteEnToutesLettres() =>
            Assert.That(
                _database.Items.Get("piece-astrale").Description, Is.EqualTo("Monnaie de l'Empire, acceptée partout."));

        /// <summary>
        /// Le Java écrit la description sur une seule ligne : du début du détail au bord du cadre, il y a la place de
        /// 291 px au corps 15. Une seconde ligne toucherait « Valeur », 30 px sous la première.
        /// </summary>
        [Test]
        public void Descriptions_TiennentDansLeCadre()
        {
            foreach (var item in _database.Items.Items)
            {
                Assert.That(WindowText.Wrap(item.Description, 291), Is.EqualTo(item.Description), item.Id);
            }
        }

        /// <summary>
        /// Chaque article choisi à l'achat montre la description écrite dans items.json, et non le « Blablabla » du
        /// Java (SHP-06, CHOIX-26).
        /// </summary>
        [Test]
        public void Boutique_ChaqueArticleMontreSaDescription()
        {
            JObject items = JObject.Parse(ReadFile("items.json"));
            Dictionary<string, string> expected = JObject.Parse(ReadFile("shop.json"))["itemIds"]!
                .ToDictionary(id => (string)id!, id => (string)Item(items, (string)id!)["description"]!);
            GameSession session = NewSession();
            var shop = new ShopAdapter(session.Shop);
            using var inventory = new InventoryAdapter(session);
            using var screen = new ShopPresenter(new UiScreenStack(), inventory, shop, shop);

            screen.Open();
            var shown = new Dictionary<string, string>();
            foreach (ItemCategory category in Enum.GetValues(typeof(ItemCategory)))
            {
                screen.SelectCategory(category);
                for (int i = 0; i < screen.Browser.Items.Count; i++)
                {
                    screen.SelectItem(i);
                    shown.Add(screen.Browser.Items[i].Id, screen.Detail!.Description);
                }
            }

            Assert.That(shown, Has.Count.EqualTo(26));
            Assert.That(shown, Is.EquivalentTo(expected));
            Assert.That(shown.Values, Has.None.Empty);
            Assert.That(shown.Values, Has.None.Contains("Blabla"));
        }

        /// <summary>
        /// Textes de l'inventaire du jeu Java (MOB-21), corrigés par CHOIX-25 et CHOIX-62. Écrits en dur : une peau
        /// échangée ou un texte validé oublié ne se voit pas ailleurs.
        /// </summary>
        [TestCase("goblin", "Peau de Gobelin", "Peau de gobelin, un ingrédient commun.")]
        [TestCase("ogre", "Peau d'Ogre", "Peau d'ogre, un ingrédient précieux.")]
        [TestCase("orc", "Peau d'Orc", "Peau d'orc, un ingrédient rare.")]
        [TestCase("lucas", "Peau de Lucas", "Peau de Lucas, un matériau rare et lugubre.")]
        [TestCase("rabbit", "Peau de Lapin", "Peau de lapin, un ingrédient bon marché.")]
        [TestCase("rabbit-horned", "Peau de lapin cornu", "Peau de lapin cornu, un ingrédient très rare.")]
        public void Peaux_NomDescriptionEtCategorie(string monster, string name, string description)
        {
            var loot = _database.Monsters.Get(monster).Loot[0];
            var skin = _database.Items.Get(loot.ItemId);
            Assert.That(loot.Quantity, Is.EqualTo(1));
            Assert.That(skin.Name, Is.EqualTo(name));
            Assert.That(skin.Description, Is.EqualTo(description));
            Assert.That(_database.CategoryNames[skin.Category], Is.EqualTo("Divers"));
        }

        [Test]
        public void MonstresEtButins_Charges()
        {
            var goblin = _database.Monsters.Get("goblin");
            Assert.That(goblin.MaxHealth, Is.EqualTo(50));
            Assert.That(goblin.Loot.Select(entry => entry.ItemId), Is.EqualTo(new[] { "peau-gobelin", "oreille-gobelin" }));
            Assert.That(goblin.Loot.Select(entry => entry.Chance), Is.EqualTo(new[] { 1d, 0.5d }));
            Assert.That(_database.Monsters.All.Select(monster => monster.Id),
                Is.EquivalentTo(new[] { "goblin", "ogre", "orc", "lucas", "rabbit", "rabbit-horned" }));
            Assert.That(_database.Monsters.Get("lucas").Attack!.Damage, Is.EqualTo(45));
            Assert.That(_database.Monsters.Get("rabbit").Attack, Is.Null);
        }

        [Test]
        public void Herbes_DouzeEmplacementsRecoltables()
        {
            Assert.That(_database.HerbSpots.Count, Is.EqualTo(12));
            Assert.That(_database.HerbSpots.Select(spot => spot.Id), Is.Unique);
            Assert.That(_database.HerbSpots[0].Id, Is.EqualTo("herbe-foret-1"));
            Assert.That(_database.HerbSpots[0].Position, Is.EqualTo(new MapPosition(84.5f, 103.5f)));

            var herbs = new HerbPatches(_database.HerbSpots);
            var inventory = new Inventory(_database.Items);
            foreach (var spot in _database.HerbSpots)
            {
                Assert.That(herbs.TryHarvest(spot.Id, inventory), Is.True, spot.Id);
            }

            Assert.That(inventory.Count("herbe-soin"), Is.EqualTo(12));
        }

        [Test]
        public void NouvellePartie_150Pieces3Boeufs1Potion()
        {
            var start = _database.CopyNewGame();
            Assert.That(start.SchemaVersion, Is.EqualTo(1));
            Assert.That(start.Inventory.Select(item => (item.ItemId, item.Quantity, item.Equipped)),
                Is.EqualTo(new[] { ("piece-astrale", 150, false), ("boeuf", 3, false), ("potion", 1, false) }));

            var inventory = NewSession().Inventory;
            Assert.That(inventory.Money, Is.EqualTo(150));
            Assert.That(inventory.Count("boeuf"), Is.EqualTo(3));
            Assert.That(inventory.Count("potion"), Is.EqualTo(1));
        }

        [Test]
        public void Definitions_CompletesPourLaSession()
        {
            var zones = new ZoneMap(Array.Empty<Zone>());
            var definitions = _database.CreateDefinitions(zones);
            Assert.That(definitions.Items, Is.SameAs(_database.Items));
            Assert.That(definitions.Quests, Is.SameAs(_database.Quests));
            Assert.That(definitions.Combat, Is.SameAs(_database.Combat));
            Assert.That(definitions.Dialogues, Is.SameAs(_database.Dialogues));
            Assert.That(definitions.Zones, Is.SameAs(zones));
            Assert.That(definitions.ShopItemIds, Is.EqualTo(_database.ShopArticleIds));
            Assert.That(definitions.NewGame.Inventory.Count, Is.EqualTo(3));
        }

        [Test]
        public void Quetes_ChaqueObjetDemandeSObtientQuelquePart()
        {
            var obtainable = new HashSet<string>(_database.ShopArticleIds);
            obtainable.UnionWith(_database.Monsters.All.SelectMany(monster => monster.Loot).Select(entry => entry.ItemId));
            if (_database.HerbSpots.Count > 0)
            {
                obtainable.Add(HerbPatches.ItemId);
            }

            var requested = _database.Quests.Quests
                .Where(quest => quest.Objective.Kind == QuestObjectiveKind.OwnItems)
                .Select(quest => quest.Objective.TargetId)
                .ToList();
            Assert.That(requested, Is.EquivalentTo(
                new[] { "peau-gobelin", "herbe-soin", "oreille-gobelin", "peau-orc", "pioche" }));
            Assert.That(requested, Is.SubsetOf(obtainable));
        }

        [Test]
        public void Boutique_VendSesArticlesEtReprendLesPeaux()
        {
            var session = NewSession();
            var inventory = session.Inventory;
            var shop = session.Shop;
            Assert.That(shop.Articles.Count, Is.EqualTo(26));
            Assert.That(shop.Buy("epee-carbone").Success, Is.True);
            Assert.That(inventory.Money, Is.EqualTo(30));

            inventory.Add("peau-lucas", 1);
            Assert.That(shop.Buy("peau-lucas").Success, Is.False);
            Assert.That(shop.Sell("peau-lucas").Success, Is.True);
            Assert.That(inventory.Money, Is.EqualTo(90));
            Assert.That(_database.MerchantId, Is.EqualTo("jean-benoit"));
        }

        [Test]
        public void Quetes_ConvertiesVersLeDomaine()
        {
            Assert.That(_database.Quests.Quests.Select(quest => quest.Id), Is.EqualTo(Enumerable.Range(1, 8)));
            Assert.That(_database.Quests.Quests.Where(quest => quest.Unique).Select(quest => quest.Id),
                Is.EqualTo(new[] { 1, 8 }));

            var duke = Quest(1);
            Assert.That(duke.Author, Is.EqualTo("Duc Michel"));
            Assert.That(duke.Giver, Is.EqualTo(QuestPlace.Npc("duc-michel")));
            Assert.That(duke.TurnIn, Is.EqualTo(QuestPlace.Npc("duc-michel")));
            Assert.That(duke.Objective.Kind, Is.EqualTo(QuestObjectiveKind.OwnItems));
            Assert.That(duke.Objective.TargetId, Is.EqualTo("peau-gobelin"));
            Assert.That(duke.Objective.Count, Is.EqualTo(10));
            Assert.That(duke.Reward.ItemId, Is.EqualTo("piece-astrale"));
            Assert.That(duke.Reward.Quantity, Is.EqualTo(180));

            var pests = Quest(7);
            Assert.That(pests.Giver, Is.EqualTo(QuestPlace.Board));
            Assert.That(pests.Objective.Kind, Is.EqualTo(QuestObjectiveKind.KillMonsters));
            Assert.That(_database.QuestSummaries[7], Is.EqualTo("Éliminer 10 lapins"));

            var picks = Quest(8);
            Assert.That(picks.Giver, Is.EqualTo(QuestPlace.Board));
            Assert.That(picks.Reward.Quantity, Is.EqualTo(200));
        }

        [Test]
        public void PnjDialoguesEtCombat_Charges()
        {
            Assert.That(_database.CopyNpcs().Count, Is.EqualTo(12));
            foreach (var npc in _database.CopyNpcs())
            {
                Assert.That(_database.Dialogues.TryStart(npc.Id, _ => DialogueQuestState.Available, out _), Is.True, npc.Id);
            }

            Assert.That(_database.Combat.Sets.Count, Is.EqualTo(3));
            Assert.That(_database.Combat.Sets[1].Secondary, Is.Null);
            Assert.That(_database.Combat.GetAttack("BOW_SHOOT1").Projectile!.Damage, Is.EqualTo(12));
        }

        [Test]
        public void Base_Immuable()
        {
            _database.CopyNewGame().Inventory[0].Quantity = 9999;
            Assert.That(_database.CopyNewGame().Inventory[0].Quantity, Is.EqualTo(150));
            _database.CreateDefinitions(new ZoneMap(Array.Empty<Zone>())).NewGame.Inventory.Clear();
            Assert.That(_database.CopyNewGame().Inventory.Count, Is.EqualTo(3));
            _database.CopyNpcs()[0].DisplayName = "Autre";
            Assert.That(_database.CopyNpcs()[0].DisplayName, Is.EqualTo("Duc Michel"));
            Assert.Throws<NotSupportedException>(() => ((IList<string>)_database.ShopArticleIds).Clear());
            Assert.Throws<NotSupportedException>(() => ((IDictionary<int, string>)_database.QuestSummaries).Clear());
        }

        [Test]
        public void Erreurs_ToutesRegroupeesAvecLeurChemin()
        {
            var sources = RealSources();
            sources.Items = Alter(sources.Items!, root =>
            {
                Item(root, "potion")["value"] = "25";
                Item(root, "hache")["prix"] = 3;
                Item(root, "epee-fer")["damageBonus"] = 7;
            });
            sources.Quests = Alter(sources.Quests!, root => At(root, "quests[2].objective")["targetId"] = "dragon");
            sources.Shop = null;
            sources.Weapons = "{ \"sets\": [";

            var errors = ErrorsOf(sources);

            Assert.That(errors.Count, Is.EqualTo(6), string.Join("\n", errors));
            Assert.That(errors, Has.Some.EqualTo("items.json > items[9].value : entier attendu"));
            Assert.That(errors, Has.Some.EqualTo("items.json > items[13].prix : champ inconnu"));
            Assert.That(errors, Has.Some.StartsWith("items.json > items[18].damageBonus : 0 attendu"));
            Assert.That(errors, Has.Some.EqualTo("quests.json > quests[2].objective.targetId : monstre inconnu « dragon »"));
            Assert.That(errors, Has.Some.EqualTo("shop.json : texte absent"));
            Assert.That(errors, Has.Some.StartsWith("weapons.json : JSON invalide."));
        }

        [Test]
        public void SourcesVides_UneErreurParFichier()
        {
            var errors = ErrorsOf(new GameDataSources());
            Assert.That(errors.Count, Is.EqualTo(9));
            Assert.That(errors, Is.All.EndsWith("texte absent"));
            Assert.Throws<ArgumentNullException>(() => GameDatabase.Load(null!));
        }

        [TestCaseSource(nameof(Defects))]
        public void Defaut_Signale(string file, Action<JObject> alter, string expected)
        {
            var sources = RealSources();
            var property = typeof(GameDataSources).GetProperty(file)!;
            property.SetValue(sources, Alter((string)property.GetValue(sources)!, alter));
            Assert.That(ErrorsOf(sources), Has.Some.Contains(expected));
        }

        private static IEnumerable<TestCaseData> Defects()
        {
            TestCaseData Case(string name, string file, Action<JObject> alter, string expected) =>
                new TestCaseData(file, alter, expected).SetName("Defaut_" + name);

            yield return Case("Version", "Items", r => r["schemaVersion"] = 2, "items.json > schemaVersion : version 1 attendue");
            yield return Case("Categorie", "Items", r => Remove(r, "categories[0]"), "« armes » manquante");
            yield return Case("ObjetEnDouble", "Items", r => At(r, "items[1]")["id"] = "piece-astrale", "« piece-astrale » en double");
            yield return Case("ChampManquant", "Items", r => Remove(r, "items[9].buyable"), "items[9].buyable : champ manquant");
            yield return Case("RegleDuDomaine", "Items", r => Remove(r, "items[9].healAmount"), "« potion »");
            yield return Case("Emplacement", "Items", r => Item(r, "armure-fer")["equipSlot"] = null, ".equipSlot : ne correspond pas");
            yield return Case("EntierDecimal", "Items", r => Item(r, "potion")["value"] = 2.5, ".value : entier attendu");
            yield return Case("ButinDansLesObjets", "Items", r => r["loot"] = new JArray(), "items.json > loot : champ inconnu");
            yield return Case("ButinInconnu", "Monsters", r => At(r, "monsters[0].loot[0]")["itemId"] = "x", "loot[0].itemId : objet inconnu « x »");
            yield return Case("Chance", "Monsters", r => At(r, "monsters[0].loot[0]")["chance"] = 1.5, "monsters[0] : Monstres, « goblin »");
            yield return Case("MonstreSansAttaque", "Monsters", r => Remove(r, "monsters[0].attack"), "monsters[0] : Monstres, « goblin »");
            yield return Case("MonstreEnDouble", "Monsters", r => At(r, "monsters[1]")["id"] = "Goblin", "identifiant en double");
            yield return Case("ReglagesIa", "Monsters", r => At(r, "ai")["repathSeconds"] = 0, "ai : Monstres, « ai »");
            yield return Case("HerbeEnDouble", "Herbs", r => At(r, "herbs[1]")["id"] = "herbe-foret-1", "herbe « herbe-foret-1 » en double");
            yield return Case("HerbeInconnue", "Herbs", r => At(r, "herbs[0]")["itemId"] = "x", "herbs[0].itemId : objet inconnu « x »");
            yield return Case("HerbeAutreObjet", "Herbs", r => At(r, "herbs[0]")["itemId"] = "potion", "« herbe-soin » attendu selon HerbPatches");
            yield return Case("HerbeSansPosition", "Herbs", r => Remove(r, "herbs[0].l"), "herbs[0].l : champ manquant");
            yield return Case("Marchand", "Shop", r => r["merchantId"] = "damien", "n'a pas le rôle de marchand");
            yield return Case("Revente", "Shop", r => r["resalePercent"] = 40, "50 attendu selon ItemShop");
            yield return Case("Monnaie", "Shop", r => r["currencyItemId"] = "potion", "« piece-astrale » attendu");
            yield return Case("ArticleNonAchetable", "Shop", r => At(r, "itemIds[0]").AddBeforeSelf("peau-orc"), "« peau-orc » n'est pas buyable");
            yield return Case("ArticleOublie", "Shop", r => Remove(r, "itemIds[0]"), "« lance-ferite » est buyable");
            yield return Case("LieuInconnu", "Quests", r => At(r, "quests[0].turnIn")["npcId"] = "x", "turnIn.npcId : PNJ inconnu");
            yield return Case("LieuSansPnj", "Quests", r => Remove(r, "quests[0].offer.npcId"), "quests[0].offer : Le PNJ est obligatoire");
            yield return Case("QueteEnDouble", "Quests", r => At(r, "quests[1]")["id"] = 1, "quête 1 en double");
            yield return Case("TypeObjectif", "Quests", r => At(r, "quests[0].objective")["type"] = "x", "valeurs admises : collect, kill");
            yield return Case("DepartInconnu", "NewGame", r => At(r, "inventory[0]")["itemId"] = "or", "objet inconnu « or »");
            yield return Case("DepartNul", "NewGame", r => At(r, "inventory[0]")["quantity"] = 0, "0 est inférieur à 1");
            yield return Case("RolePnj", "Npcs", r => At(r, "npcs[0]")["role"] = "roi", "npcs[0].role : « roi » inconnu");
            yield return Case("QueteDuDialogue", "Dialogues", r => At(r, "dialogues[0]")["questId"] = 99, "quête inconnue « 99 »");
            yield return Case("DialogueInvalide", "Dialogues", r => At(r, "dialogues[0].lines[0]")["choice"] = true, "dialogues[0] : Dialogue");
            yield return Case("Blocage", "Weapons", r => At(r, "block")["defaultReductionPercent"] = 50, "60 attendu selon EquipmentRules");
            yield return Case("AttaqueInconnue", "Weapons", r => At(r, "tools[0].attacks[0]").Replace("x"), "weapons.json : attaque inconnu");
        }

        [Test]
        public void JsonAmbigu_Refuse()
        {
            var sources = RealSources();
            sources.NewGame = "{\"schemaVersion\":1,\"inventory\":[],\"inventory\":[]}";
            sources.Shop += "{}";
            var errors = ErrorsOf(sources);
            Assert.That(errors, Has.Some.StartsWith("new-game.json : JSON invalide."));
            Assert.That(errors, Has.Some.StartsWith("shop.json : JSON invalide."));
        }

        private GameSession NewSession() =>
            GameSession.StartNew(_database.CreateDefinitions(new ZoneMap(Array.Empty<Zone>())), "Pol", Guid.NewGuid());

        private QuestDefinition Quest(int id) => _database.Quests.Quests.Single(quest => quest.Id == id);

        private static JToken At(JObject root, string path) => root.SelectToken(path, true)!;

        private static JToken Item(JObject root, string id) => At(root, $"items[?(@.id=='{id}')]");

        private static void Remove(JObject root, string path)
        {
            var token = At(root, path);
            if (token.Parent is JProperty property)
            {
                property.Remove();
            }
            else
            {
                token.Remove();
            }
        }

        private static string Alter(string json, Action<JObject> alter)
        {
            var root = JObject.Parse(json);
            alter(root);
            return root.ToString();
        }

        private static IReadOnlyList<string> ErrorsOf(GameDataSources sources) =>
            Assert.Throws<GameDataException>(() => GameDatabase.Load(sources))!.Errors;

        private static GameDataSources RealSources() => new GameDataSources
        {
            Items = ReadFile("items.json"),
            Shop = ReadFile("shop.json"),
            Quests = ReadFile("quests.json"),
            NewGame = ReadFile("new-game.json"),
            Npcs = ReadFile("npcs.json"),
            Monsters = ReadFile("monsters.json"),
            Herbs = ReadFile("herbs.json"),
            Dialogues = ReadFile("dialogues.json"),
            Weapons = ReadFile("weapons.json")
        };

        // Lève une exception sur un octet UTF-8 invalide au lieu de le remplacer.
        private static string ReadFile(string name) =>
            File.ReadAllText(Path.Combine(DataFolder, name), new UTF8Encoding(false, true));

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }
}
