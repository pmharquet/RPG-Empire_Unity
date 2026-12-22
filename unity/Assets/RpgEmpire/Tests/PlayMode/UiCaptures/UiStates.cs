#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.UI.Hud;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Inventory.Contracts;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Quests;
using RpgEmpire.Runtime.UI.Shop;

namespace RpgEmpire.Tests.PlayMode.UiCaptures
{
    /// <summary>
    /// Met l'interface dans un état de unity/tools/reference/interface/etats.json. Les états désignent objets, quêtes et
    /// répliques comme le jeu Java ; ce qui s'affiche vient des données du jeu, par les adaptateurs du jeu. Le sens de
    /// chaque champ est dans « conventions » du même fichier.
    /// </summary>
    internal sealed class UiStates
    {
        private static readonly string[] Weapons = { "SW01", "HB01", "BO02" };
        private static readonly int[] MenuRows =
            { MainMenuPresenter.NewGame, MainMenuPresenter.LoadGame, MainMenuPresenter.Quit };
        private static readonly int[] PauseRows = { PausePresenter.Resume, PausePresenter.Save, PausePresenter.Quit };

        private readonly GameDatabase _data;
        private readonly string _assets;
        private readonly JObject _inventories;
        private readonly UiStage _stage;
        private readonly FixedGame _game;

        /// <param name="data">Données du jeu.</param>
        /// <param name="assets">Dossier des données du jeu Java, pour l'inventaire de départ de ses images.</param>
        /// <param name="inventories">Inventaires nommés par les états.</param>
        public UiStates(GameDatabase data, string assets, JObject inventories, UiStage stage, FixedGame game)
        {
            _data = data;
            _assets = assets;
            _inventories = inventories;
            _stage = stage;
            _game = game;
        }

        public void Show(JObject state)
        {
            if ((string?)state["ecran"] == "menu")
            {
                ShowMainMenu(state);
                return;
            }

            _stage.Flow.StartPlaying();
            ShowHud(state);
            if ((string?)state["ecran"] == "pause")
            {
                ShowPause(state);
            }
            else if (state.ContainsKey("pnj"))
            {
                ShowDialogue(state);
            }
            else if (state.ContainsKey("onglet"))
            {
                ShowShop(state);
            }
            else if (state.ContainsKey("categorie"))
            {
                ShowInventory(state);
            }
            else if (state.ContainsKey("tableau"))
            {
                ShowQuests(state, _stage.QuestBoard);
            }
            else if (state.ContainsKey("journal"))
            {
                ShowQuests(state, _stage.QuestJournal);
            }
            else if (state.ContainsKey("image"))
            {
                ShowSlideshow(state);
            }
        }

        private static int Number(JObject source, string field, int missing) => (int?)source[field] ?? missing;

        private static bool Flag(JObject source, string field) => (bool?)source[field] ?? false;

        private void ShowMainMenu(JObject state)
        {
            _game.HasSave = !state.ContainsKey("message");
            _stage.Open(_stage.MainMenu);

            int row = MenuRows[(int)state["selection"]!];
            if (state.ContainsKey("message"))
            {
                _stage.MainMenu.Click(row);
                return;
            }

            _stage.MainMenu.Hover(row);
            if (Flag(state, "champ"))
            {
                _stage.MainMenu.Confirm();
            }

            if (state["saisie"] is { } name)
            {
                _stage.MainMenu.SetName((string?)name);
            }
        }

        private void ShowPause(JObject state)
        {
            _game.CanSave = !Flag(state, "sauvegardeImpossible");
            _stage.Flow.Pause();
            _stage.Open(_stage.Pause);
            _stage.Pause.Hover(PauseRows[(int)state["selection"]!]);
            if (state.ContainsKey("message"))
            {
                _stage.Pause.Confirm();
            }
        }

        private void ShowHud(JObject state)
        {
            _stage.PlayerStatus.SetHealth(Number(state, "pv", 100), 100);
            _stage.PlayerStatus.SetWeapon(Weapons[Number(state, "set", 1) - 1]);

            bool isExpired = state.ContainsKey("zoneExpiree");
            _stage.ZoneBanner.SetZone((string?)state[isExpired ? "zoneExpiree" : "zone"]);

            // Sinon au milieu de l'affichage, hors des deux fondus.
            _stage.ZoneBanner.Tick(isExpired ? ZoneBannerPresenter.Duration + 1f : ZoneBannerPresenter.Duration / 2f);
        }

        private void ShowDialogue(JObject state)
        {
            string npcId = ((string)state["pnj"]!).ToLowerInvariant().Replace('_', '-');
            if (!_data.Dialogues.TryStart(npcId, _ => DialogueQuestState.Available, out Conversation? conversation))
            {
                throw new InvalidOperationException($"{npcId} n'a rien à dire.");
            }

            for (int i = 0; i < (int)state["replique"]!; i++)
            {
                conversation!.Advance();
            }

            _game.Speaker = _data.CopyNpcs().Single(npc => npc.Id == npcId).DisplayName;
            _game.HasChoice = conversation!.HasChoice;
            _game.CurrentText = conversation.CurrentText;
            _stage.Dialogue.Open(_game);
        }

        private void ShowInventory(JObject state)
        {
            FillInventory(state);
            _stage.Inventory.Open();
            Select(state, _stage.Inventory);
        }

        private void ShowShop(JObject state)
        {
            FillInventory(state);
            _stage.Shop.Open();
            _stage.Shop.SelectTab((string?)state["onglet"] == "vente" ? ShopTab.Sell : ShopTab.Buy);
            Select(state, _stage.Shop);
        }

        private static void Select(JObject state, CatalogPresenter catalog)
        {
            catalog.SelectCategory(CategoryOf((string)state["categorie"]!));
            if (Flag(state, "liste"))
            {
                catalog.SelectItem((int)state["selection"]!);
            }
        }

        private void FillInventory(JObject state)
        {
            IEnumerable<JObject> records = state["inventaire"] is { } name
                ? _inventories[(string)name!]!.Children<JObject>()
                : JavaData.ReadRecords(_assets, "BDD/inventory.json");
            List<JObject> items = records.ToList();
            if (Flag(state, "equiper"))
            {
                items.Where(item => (string?)item["type"] == (string?)state["categorie"])
                    .ElementAt((int)state["selection"]!)["states"] = true;
            }

            GameSession session = StartGame(items.Select(CreateItem));
            using var inventory = new InventoryAdapter(session);
            _game.Items = inventory.Items;
            _game.Coins = inventory.Coins;
            _game.Articles = new ShopAdapter(session.Shop).Articles;
        }

        private SaveItem CreateItem(JObject item)
        {
            // Le Java écrit « boeuf » et « flèche en bois ».
            string name = ((string)item["name"]!).Replace("oe", "œ");
            return new SaveItem
            {
                ItemId = _data.Items.Items
                    .Single(known => string.Equals(known.Name, name, StringComparison.OrdinalIgnoreCase)).Id,
                Quantity = (int)item["quantity"]!,
                Equipped = Flag(item, "states")
            };
        }

        private GameSession StartGame(IEnumerable<SaveItem> items)
        {
            var definitions = new GameDefinitions(
                _data.Items, _data.Quests, _data.Combat, _data.Dialogues, new ZoneMap(Array.Empty<Zone>()),
                _data.ShopArticleIds, new NewGameData { Inventory = items.ToList() });
            return GameSession.StartNew(definitions, "Joueur", Guid.Empty);
        }

        private static ItemCategory CategoryOf(string name) =>
            Enum.GetValues(typeof(ItemCategory)).Cast<ItemCategory>()
                .Single(category => MenuTexts.Category(category) == name);

        private void ShowQuests(JObject state, QuestListPresenter list)
        {
            QuestJournal journal = StartGame(Array.Empty<SaveItem>()).Quests;
            foreach (QuestDefinition quest in _data.Quests.Quests.Where(quest => state["quetes"]?[$"{quest.Id}"] != null))
            {
                journal.Accept(quest.Id, quest.Giver);
            }

            using var quests = new QuestAdapter(_data.Quests, journal);
            _game.Quests = quests.GetQuests();
            list.Open();
            if ((int?)state["selection"] is not { } selection)
            {
                return;
            }

            while (list.SelectedIndex != selection)
            {
                list.SelectNext();
            }

            if (Flag(state, "detail"))
            {
                list.ToggleDetails();
            }
        }

        private void ShowSlideshow(JObject state)
        {
            _stage.Slideshow.TryOpen();
            for (int i = 0; i < (int)state["image"]!; i++)
            {
                _stage.Slideshow.Next();
            }
        }
    }
}
#endif
