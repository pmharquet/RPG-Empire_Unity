using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Runtime.UI.Hud;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Inventory.Contracts;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Quests;
using RpgEmpire.Runtime.UI.Shop;
using RpgEmpire.Tests.EditMode.Adapters;
using RpgEmpire.Tests.EditMode.UiDevices;
using RpgEmpire.Tests.EditMode.UiMenus;

namespace RpgEmpire.Tests.EditMode.Reference
{
    /// <summary>
    /// Notre jeu sans ses vues, piloté par des touches : mêmes classes que GameBootstrap, SessionScreens et GameWorld,
    /// dans le même ordre à chaque image. Une ligne d'état s'écrit comme celle de rejouer.py.
    /// </summary>
    internal sealed class MenuGame : IDisposable
    {
        public const string StartingName = "Essai";

        private const float FrameSeconds = 1f / 60f;
        private const float PixelsPerTile = 48f;

        /// <summary>Le Java repère le joueur par le centre de son sprite, nous par ses pieds.</summary>
        private const float FeetBelowCenter = 24f;

        /// <summary>Du coin de l'image d'un PNJ, sa position en Java, à ses pieds, en pixels.</summary>
        private const float NpcFeetX = 64f;

        private const float NpcFeetY = 8f;

        private static readonly Lazy<GameDatabase> Database = new Lazy<GameDatabase>(LoadDatabase);

        private static readonly Lazy<List<DialogueDefinition>> Dialogues =
            new Lazy<List<DialogueDefinition>>(() => ReadDialogues(ReadData("dialogues")));

        private static readonly Dictionary<string, string> Keys = new Dictionary<string, string>
        {
            ["ENTREE"] = "enter",
            ["ESPACE"] = "space",
            ["ECHAP"] = "escape",
            ["HAUT"] = "upArrow",
            ["BAS"] = "downArrow",
            ["GAUCHE"] = "leftArrow",
            ["DROITE"] = "rightArrow",
        };

        private readonly string _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        private readonly DeviceInput _input = new DeviceInput();
        private readonly UiScreenStack _screens = new UiScreenStack();
        private readonly GameFlow _flow;
        private readonly UiInput _uiInput;
        private readonly HerbPatches _herbs;
        private readonly SavedGameAdapter _saves;
        private readonly FakeGame _application = new FakeGame();
        private readonly MainMenuPresenter _mainMenu;
        private readonly PausePresenter _pause;
        private readonly PhaseScreens _phaseScreens;
        private readonly SlideshowPresenter _slideshow;
        private readonly List<IDisposable> _sessionScreens = new List<IDisposable>();

        private GameSession? _session;
        private TileVector _position;
        private InventoryAdapter _items = null!;
        private IReadOnlyList<NpcDefinition> _npcs = null!;
        private MenuCoordinator _menus = null!;
        private QuestBoardPresenter _board = null!;
        private QuestJournalPresenter _journal = null!;
        private DialoguePresenter _dialogue = null!;
        private ScreenRouter _router = null!;
        private InteractionController _interactions = null!;
        private InteractionRouter _effects = null!;
        private string _speaker = "";

        /// <param name="startingItems">Sac de départ, voir <see cref="MenuRecording.StartingItems"/>.</param>
        public MenuGame(string startingItems, float x, float y)
        {
            _herbs = new HerbPatches(Database.Value.HerbSpots);
            _flow = new GameFlow(_screens);
            _flow.PhaseChanged += OnPhaseChanged;
            _uiInput = new UiInput(_input, _flow, Handle, _ => { });
            GameDefinitions definitions = Database.Value.CreateDefinitions(new ZoneMap(Array.Empty<Zone>()));
            var repository = new SaveRepository(_directory, new SaveValidator(definitions.SaveCatalog));
            _saves = new SavedGameAdapter(
                definitions,
                repository,
                _herbs,
                new OpenGround(),
                StartSession,
                _ => { });
            var overlays = new FakeOverlays { CanOpenOptions = true, ConfirmsAtOnce = false };
            _mainMenu = new MainMenuPresenter(_flow, _saves, _application, overlays);
            _pause = new PausePresenter(_flow, _saves, _application, overlays);
            _slideshow = new SlideshowPresenter(_flow);
            _phaseScreens = new PhaseScreens(
                _flow, new IntroPresenter(_flow, new FakePlayback()), _mainMenu, _pause);
            _flow.FinishIntro();

            repository.Save(StartingSave(startingItems, x, y, definitions.SaveCatalog));
            if (!_saves.TryLoadGame(out LoadFailure failure))
            {
                throw new InvalidOperationException("Départ refusé : " + failure);
            }

            // La suite commence sans sauvegarde, comme en Java.
            Directory.Delete(_directory, true);
            _flow.StartPlaying();
            Frame();
            Frame();
        }

        /// <summary>Nom du joueur, ou null au menu principal.</summary>
        public string? PlayerName => _session?.PlayerName;

        public MenuState State => _session == null
            ? new MenuState(DescribeMainMenu(), "-", "-", "-")
            : new MenuState(DescribeScreens(), DescribeQuests(_session), DescribeItems(), DescribePlayer(_session));

        public void Dispose()
        {
            CloseSession();
            _phaseScreens.Dispose();
            _uiInput.Dispose();
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        /// <param name="gesture">Une touche, ou une mise en place « nom:valeur » du banc Java.</param>
        /// <param name="x">Place du joueur après le geste en Java, utile à « aller ».</param>
        public void Do(string gesture, float x, float y)
        {
            string[] parts = gesture.Split(new[] { ':' }, 2);
            switch (parts[0])
            {
                case "aller":
                    _position = ToTiles(x, y);
                    break;
                case "deplacer":
                    MoveNpc(parts[1]);
                    break;
                case "tourner":
                    Turn(Session.Combat, new PlayerInput(move: ReadFacing(parts[1]).ToVector()));
                    break;
                case "donner":
                    (string item, int quantity, _) = ReadStack(parts[1]);
                    Session.Inventory.Add(item, quantity);
                    break;
                case "tuer":
                    Kill(Session, parts[1]);
                    break;
                case "pv":
                    SetHealth(Session.Health, int.Parse(parts[1], CultureInfo.InvariantCulture));
                    break;
                case "set":
                    int set = int.Parse(parts[1], CultureInfo.InvariantCulture) - 1;
                    Turn(Session.Combat, new PlayerInput(selectedSet: set));
                    break;
                case "mourir":
                    Session.Health.TakeDamage(Session.Health.Current);
                    Frame();
                    break;
                case "menu":
                    ReturnToMenu();
                    break;
                case "nom":
                    TypeName(parts[1]);
                    break;
                case "nouvelle":
                    ReturnToMenu();
                    _saves.StartNewGame(StartingName);
                    _flow.StartPlaying();
                    break;
                case "charger":
                    ReturnToMenu();
                    if (_saves.TryLoadGame(out _))
                    {
                        _flow.StartPlaying();
                    }

                    break;
                default:
                    Press(gesture);
                    break;
            }

            Frame();
        }

        private GameSession Session => _session ?? throw new InvalidOperationException("Aucune partie en cours.");

        private static GameDatabase LoadDatabase() => GameDatabase.Load(new GameDataSources
        {
            Items = ReadData("items"),
            Shop = ReadData("shop"),
            Quests = ReadData("quests"),
            NewGame = ReadData("new-game"),
            Npcs = ReadData("npcs"),
            Monsters = ReadData("monsters"),
            Herbs = ReadData("herbs"),
            Dialogues = ReadData("dialogues"),
            Weapons = ReadData("weapons"),
        });

        private static string ReadData(string name, [CallerFilePath] string source = "") =>
            File.ReadAllText(Path.Combine(Path.GetDirectoryName(source)!, "../../../Data", name + ".json"));

        private static List<DialogueDefinition> ReadDialogues(string json) =>
            JObject.Parse(json)["dialogues"]!.Select(dialogue => new DialogueDefinition
            {
                Id = (string)dialogue["id"]!,
                Lines = dialogue["lines"]!.Select(line => new DialogueLine { Text = (string)line["text"]! }).ToList(),
            }).ToList();

        private static TileVector ToTiles(float x, float y) =>
            new TileVector(x / PixelsPerTile, (y - FeetBelowCenter) / PixelsPerTile);

        private static Facing ReadFacing(string letter) => letter switch
        {
            "H" => Facing.Up,
            "B" => Facing.Down,
            "G" => Facing.Left,
            _ => Facing.Right,
        };

        private static (string Id, int Quantity, bool IsEquipped) ReadStack(string text)
        {
            string[] parts = text.Split('=');
            return (parts[0], int.Parse(parts[1].TrimEnd('*'), CultureInfo.InvariantCulture), text.EndsWith("*"));
        }

        private static SaveData StartingSave(string startingItems, float x, float y, SaveCatalog catalog)
        {
            var start = new NewGameData();
            if (startingItems != "-")
            {
                start.Inventory.AddRange(startingItems.Split(' ').Select(ReadStack).Select(stack => new SaveItem
                {
                    ItemId = stack.Id,
                    Quantity = stack.Quantity,
                    Equipped = stack.IsEquipped,
                }));
            }

            SaveData save = NewGame.Create(StartingName, Guid.NewGuid(), start, catalog);
            TileVector position = ToTiles(x, y);
            save.Position = new SavePosition { X = position.X, Line = position.Y };
            return save;
        }

        private static void Kill(GameSession session, string monsterId)
        {
            MonsterCatalog monsters = Database.Value.Monsters;
            var ground = new OpenGround();
            var monster = new Monster(
                monsters.Get(monsterId), monsters.Ai, new TileVector(20.5f, 20.5f), new PathFinder(ground), new EveryDrop());
            session.DamageMonster(monster, monster.Health);

            // Le banc Java frappe un vrai coup vers la droite.
            Turn(session.Combat, new PlayerInput(move: Facing.Right.ToVector()));
        }

        private static void Turn(PlayerCombat combat, PlayerInput input)
        {
            combat.Tick(0f, input, default);
            combat.Tick(0f, default, default);
        }

        private static void SetHealth(Health health, int value)
        {
            if (value < health.Current)
            {
                health.TakeDamage(health.Current - value);
            }
            else
            {
                health.Heal(value - health.Current);
            }
        }

        private static string DescribeQuests(GameSession session) => string.Join(
            " ",
            Database.Value.Quests.Quests.Select(quest =>
            {
                QuestStatus status = session.Quests.GetStatus(quest.Id);
                switch (status.State)
                {
                    case QuestState.Available: return $"{quest.Id}:0";
                    case QuestState.Accepted: return $"{quest.Id}:1,{status.Progress}";
                    case QuestState.Ready: return $"{quest.Id}:P";
                    default: return $"{quest.Id}:R";
                }
            }));

        private static string DescribeList(QuestListPresenter list)
        {
            string quests = string.Join(
                ",", list.Quests.Select((quest, index) => quest.Id + (index == list.SelectedIndex ? "*" : "")));
            return (quests.Length == 0 ? "vide" : quests) + (list.Detailed != null ? " detail" : "");
        }

        private static string DescribeCatalog(CatalogPresenter catalog)
        {
            CatalogBrowser browser = catalog.Browser;
            string column = browser.Focus == BrowserFocus.Categories ? "c" : "o";
            return $"{(int)browser.Category} {column} {browser.SelectedIndex} {browser.ScrollOffset}"
                + $" [{string.Join(" ", browser.Items.Select(DescribeStack))}]";
        }

        private static string DescribeStack(ItemEntry item) =>
            $"{item.Id}={item.Quantity}{(item.IsEquipped ? "*" : "")}";

        private string DescribeItems() =>
            _items.Items.Count == 0 ? "vide" : string.Join(" ", _items.Items.Select(DescribeStack));

        private string DescribePlayer(GameSession session)
        {
            string facing = session.Combat.Facing switch
            {
                Facing.Up => "H",
                Facing.Down => "B",
                Facing.Left => "G",
                _ => "D",
            };
            float x = _position.X * PixelsPerTile;
            float y = (_position.Y * PixelsPerTile) + FeetBelowCenter;
            return FormattableString.Invariant(
                $"{session.Health.Current} {x:0.###} {y:0.###} {facing} {session.Combat.SetIndex + 1}");
        }

        private string DescribeMainMenu()
        {
            string name = _mainMenu.IsEnteringName ? $" nom «{_mainMenu.PlayerName}»" : "";
            string message = _mainMenu.Message.Length > 0 ? " : " + _mainMenu.Message : "";
            string quit = _application.QuitCount > 0 ? " : jeu fermé" : "";
            return "menu " + _mainMenu.Rows[_mainMenu.SelectedIndex].Label + name + message + quit;
        }

        private string DescribeScreens()
        {
            var open = new List<string>();
            if (_dialogue.IsOpen)
            {
                open.Add("dialogue " + DescribeLine(_dialogue.Line));
            }

            if (_board.IsOpen)
            {
                open.Add("tableau " + DescribeList(_board));
            }

            if (_journal.IsOpen)
            {
                open.Add("journal " + DescribeList(_journal));
            }

            if (_menus.Inventory.IsOpen)
            {
                open.Add("inventaire " + DescribeCatalog(_menus.Inventory));
            }

            if (_menus.Shop.IsOpen)
            {
                open.Add((_menus.Shop.Tab == ShopTab.Buy ? "achat " : "vente ") + DescribeCatalog(_menus.Shop));
            }

            if (_slideshow.IsOpen)
            {
                open.Add("diapo");
            }

            if (_pause.IsOpen)
            {
                string message = _pause.Message.Length > 0 ? " : " + _pause.Message : "";
                open.Add("pause " + _pause.Rows[_pause.SelectedIndex].Label + message);
            }

            return open.Count == 0 ? "-" : string.Join(" + ", open);
        }

        /// <returns>Dialogue et rang de la réplique. Deux PNJ peuvent la partager : celui qui parlait passe d'abord.</returns>
        private string DescribeLine(string text)
        {
            var matches =
                from dialogue in Dialogues.Value
                let index = dialogue.Lines.FindIndex(line => line.Text == text)
                where index >= 0
                orderby dialogue.Id == _speaker ? 0 : 1
                select (dialogue.Id, Rank: index + 1);
            (string id, int rank) = matches.First();
            _speaker = id;
            return $"{id} {rank}";
        }

        private bool Handle(UiAction action) => _session != null ? _router.Handle(action) : _screens.Handle(action);

        private void OnPhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.MainMenu)
            {
                CloseSession();
            }
        }

        private void ReturnToMenu()
        {
            _flow.Pause();
            _flow.ReturnToMenu();
            _screens.EndFrame();
        }

        /// <summary>Les touches des lettres, puis le texte, que la vue passe d'habitude au menu.</summary>
        private void TypeName(string name)
        {
            foreach (char letter in name.ToLowerInvariant())
            {
                string control = "<Keyboard>/" + letter;
                if (DeviceInput.ControlsOf(Device.Keyboard).Contains(control))
                {
                    Press(letter.ToString());
                    Frame();
                }
            }

            if (_mainMenu.IsEnteringName)
            {
                _mainMenu.SetName(name);
            }
        }

        private void StartSession(GameSession session)
        {
            CloseSession();
            _session = session;
            _position = session.Position;
            session.PlayerDied += _ => _position = session.Position;

            GameDatabase database = Database.Value;
            var view = new FakeHudView();
            var hud = new HudAdapter(
                new PlayerStatusPresenter(view), new ZoneBannerPresenter(view), new NotificationPresenter(view), session);
            _items = new InventoryAdapter(session);
            var shop = new ShopAdapter(session.Shop);
            _menus = new MenuCoordinator(
                new InventoryPresenter(_screens, _items, _items), new ShopPresenter(_screens, _items, shop, shop));
            var quests = new QuestAdapter(database.Quests, session.Quests);
            _board = new QuestBoardPresenter(_screens, quests, quests);
            _journal = new QuestJournalPresenter(_screens, quests);
            _dialogue = new DialoguePresenter(_screens, new DialogueSettings());
            _router = new ScreenRouter(_flow, _menus.Inventory, _journal);
            _sessionScreens.AddRange(new IDisposable[] { _menus, _board, _journal, quests, _items, hud });

            var outcomes = new InteractionAdapter(session, hud, _dialogue, _menus, _board, _slideshow);
            _npcs = database.CopyNpcs();
            PlaceTargets();
            _effects = new InteractionRouter(
                _npcs, database.Dialogues, _herbs, session.Inventory, outcomes, outcomes);
        }

        private void PlaceTargets() => _interactions = new InteractionController(
            new InteractionSelector(InteractionPlaces.CreateTargets(_npcs, _herbs)));

        /// <param name="move">« Nom,x,y » : le nom et le coin de l'image, comme en Java.</param>
        private void MoveNpc(string move)
        {
            string[] parts = move.Split(',');
            NpcDefinition npc = _npcs.Single(item => item.Id == parts[0].ToLowerInvariant());
            npc.X = (float.Parse(parts[1], CultureInfo.InvariantCulture) + NpcFeetX) / PixelsPerTile;
            npc.Y = (float.Parse(parts[2], CultureInfo.InvariantCulture) + NpcFeetY) / PixelsPerTile;
            PlaceTargets();
        }

        private void CloseSession()
        {
            foreach (IDisposable screen in _sessionScreens)
            {
                screen.Dispose();
            }

            _sessionScreens.Clear();
            _session = null;
        }

        private void Press(string key)
        {
            string control = "<Keyboard>/" + (Keys.TryGetValue(key, out string? name) ? name : key.ToLowerInvariant());
            _input.Hold(control);
            Frame();
            _input.Release(control);
        }

        /// <summary>Comme GameBootstrap.Update : entrées, écrans, monde.</summary>
        private void Frame()
        {
            _input.Tick();
            _uiInput.Tick();
            if (_session != null)
            {
                if (_flow.WorldAdvances)
                {
                    _session.MoveTo(_position);
                    _session.Tick(FrameSeconds);
                }

                bool worldActive = _input.Mode == InputMode.Game;
                if (worldActive)
                {
                    _herbs.Tick(FrameSeconds);
                }

                InteractionTarget? target = _interactions.Tick(
                    new MapPosition(_position.X, _position.Y), worldActive, _input.InteractPressed);
                if (target != null)
                {
                    _effects.Activate(target);
                }

                _dialogue.Tick(FrameSeconds);
            }

            _screens.EndFrame();
        }

        private sealed class OpenGround : IWalkabilityGrid, IPlayerObstacles
        {
            public bool IsWalkable(int x, int y) => true;

            public bool IsBlocked(TileRect footprint) => false;
        }

        /// <summary>Chaque butin possible tombe.</summary>
        private sealed class EveryDrop : IRandom
        {
            public double NextDouble() => 0d;

            public int Next(int minInclusive, int maxExclusive) => minInclusive;
        }
    }
}
