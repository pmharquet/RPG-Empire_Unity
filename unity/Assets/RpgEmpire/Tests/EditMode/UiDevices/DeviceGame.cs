using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Settings;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Options;
using RpgEmpire.Runtime.UI.Quests;
using RpgEmpire.Runtime.UI.Quests.Contracts;
using RpgEmpire.Runtime.UI.Shop;
using RpgEmpire.Tests.EditMode.Settings;

namespace RpgEmpire.Tests.EditMode.UiDevices
{
    /// <summary>Endroit où le joueur peut se trouver ; <see cref="World"/> : en jeu, aucun écran ouvert.</summary>
    public enum Place
    {
        Intro,
        MainMenu,
        Name,
        MenuOptions,
        LoadFailure,
        BackupNotice,
        World,
        Pause,
        PauseOptions,
        LeaveConfirmation,
        Inventory,
        Shop,
        QuestBoard,
        Journal,
        Dialogue,
        Slideshow
    }

    /// <summary>
    /// Tous les écrans reliés comme en jeu, sans leurs vues, et joués par les seules touches d'un périphérique.
    /// </summary>
    internal sealed class DeviceGame : IDisposable
    {
        private const int WeaponCount = 3;

        private readonly DeviceInput _input = new DeviceInput();
        private readonly IntroPresenter _intro;
        private readonly MenuCoordinator _menus;
        private readonly UiInput _uiInput;
        private readonly PhaseScreens _phases;
        private readonly (string Name, UiScreen Screen, Func<string> Content)[] _screens;
        private readonly List<UiAction> _lastActions = new List<UiAction>();
        private Action? _nearby;

        /// <param name="isEmpty">Vrai : ni objet, ni article, ni quête.</param>
        public DeviceGame(Device device, bool isEmpty = false, bool hasSave = true)
        {
            Device = device;
            Saves = new UiMenus.FakeGame
            {
                Failure = hasSave ? LoadFailure.None : LoadFailure.Missing,
                HasBackup = true,
                HasUnsavedProgress = true
            };
            Items = new UiInventory.FakeGame { Coins = 100 };
            Quests = new UiQuests.FakeQuests();
            if (!isEmpty)
            {
                Items.AddWeapons(Items.Owned, WeaponCount);
                Items.AddWeapons(Items.ForSale, WeaponCount);
                Quests = new UiQuests.FakeQuests(
                    UiQuests.FakeQuests.Quest(1),
                    UiQuests.FakeQuests.Quest(2),
                    UiQuests.FakeQuests.Quest(3, QuestUiStatus.Accepted),
                    UiQuests.FakeQuests.Quest(4, QuestUiStatus.ReadyToTurnIn));
            }

            var settings = new FakeSettings();
            Settings = new SettingsService(settings, settings);

            UiScreenStack screens = Flow.Screens;
            Options = new OptionsPresenter(screens, Settings);
            Confirmation = new LeaveConfirmationPresenter(screens, Saves, Saves);
            FailedLoad = new LoadFailurePresenter(Flow, Saves);
            var overlays = new MenuOverlays(Options, Confirmation, FailedLoad);
            _intro = new IntroPresenter(Flow, new UiMenus.FakePlayback());
            MainMenu = new MainMenuPresenter(Flow, Saves, Saves, overlays);
            Pause = new PausePresenter(Flow, Saves, Saves, overlays);
            Slideshow = new SlideshowPresenter(Flow);
            Inventory = new InventoryPresenter(screens, Items, Items);
            Shop = new ShopPresenter(screens, Items, Items, Items);
            Board = new QuestBoardPresenter(screens, Quests, Quests);
            Journal = new QuestJournalPresenter(screens, Quests);
            Dialogue = new DialoguePresenter(screens, new DialogueSettings { ProgressiveText = false });
            _menus = new MenuCoordinator(Inventory, Shop);

            _screens = new (string, UiScreen, Func<string>)[]
            {
                ("intro", _intro, () => string.Empty),
                ("menu", MainMenu, () =>
                    $"ligne {MainMenu.SelectedIndex}, saisie {MainMenu.IsEnteringName}, {MainMenu.Message}"),
                ("pause", Pause, () => $"ligne {Pause.SelectedIndex}, {Pause.Message}"),
                ("options", Options, () =>
                    $"ligne {Options.SelectedIndex}, {string.Join(" ", Options.Rows.Select(row => row.Detail))}"),
                ("confirmation", Confirmation, () => $"ligne {Confirmation.SelectedIndex}, {Confirmation.Message}"),
                ("échec", FailedLoad, () => $"ligne {FailedLoad.SelectedIndex}, {FailedLoad.Message}"),
                ("inventaire", Inventory, () => Describe(Inventory)),
                ("boutique", Shop, () => $"{Shop.Tab}, {Describe(Shop)}"),
                ("tableau", Board, () => Describe(Board)),
                ("journal", Journal, () => Describe(Journal)),
                ("dialogue", Dialogue, () => Dialogue.VisibleText),
                ("diaporama", Slideshow, () => $"image {Slideshow.Index}")
            };

            var router = new ScreenRouter(Flow, Inventory, Journal);
            _uiInput = new UiInput(
                _input,
                Flow,
                action =>
                {
                    _lastActions.Add(action);
                    return router.Handle(action);
                },
                _ => { });
            _phases = new PhaseScreens(Flow, _intro, MainMenu, Pause);
            Frame();
        }

        /// <summary>Périphérique joué ; en changer ne relâche pas les touches de l'autre.</summary>
        public Device Device { get; set; }

        public GameFlow Flow { get; } = new GameFlow(new UiScreenStack());

        public UiMenus.FakeGame Saves { get; }

        public UiInventory.FakeGame Items { get; }

        public UiQuests.FakeQuests Quests { get; }

        public SettingsService Settings { get; }

        public FakeConversation Conversation { get; } = new FakeConversation();

        public MainMenuPresenter MainMenu { get; }

        public PausePresenter Pause { get; }

        public OptionsPresenter Options { get; }

        public LeaveConfirmationPresenter Confirmation { get; }

        public LoadFailurePresenter FailedLoad { get; }

        public InventoryPresenter Inventory { get; }

        public ShopPresenter Shop { get; }

        public QuestBoardPresenter Board { get; }

        public QuestJournalPresenter Journal { get; }

        public DialoguePresenter Dialogue { get; }

        public SlideshowPresenter Slideshow { get; }

        /// <summary>Actions envoyées à l'interface pendant la dernière frame, sauf Échap.</summary>
        public IReadOnlyList<UiAction> LastActions => _lastActions;

        /// <summary>Attaques, blocages et interactions sans cible, reçus par le jeu.</summary>
        public int GameActions { get; private set; }

        /// <summary>Ligne ou image choisie de l'écran du dessus ; -1 sans sélection.</summary>
        public int SelectedRow
        {
            get
            {
                switch (Flow.Screens.Current)
                {
                    case MainMenuPresenter menu: return menu.SelectedIndex;
                    case PausePresenter pause: return pause.SelectedIndex;
                    case OptionsPresenter options: return options.SelectedIndex;
                    case LeaveConfirmationPresenter confirmation: return confirmation.SelectedIndex;
                    case LoadFailurePresenter failure: return failure.SelectedIndex;
                    case CatalogPresenter catalog: return catalog.Browser.SelectedIndex;
                    case QuestListPresenter quests: return quests.SelectedIndex;
                    case SlideshowPresenter slideshow: return slideshow.Index;
                    default: return ListSelection.None;
                }
            }
        }

        /// <summary>Tout ce que le joueur voit ou a provoqué : deux états égaux, rien ne s'est passé.</summary>
        public string State
        {
            get
            {
                IEnumerable<string> screens = OpenScreens().Select(screen => $"{screen.Key} : {screen.Value}");
                return string.Join("\n", screens.Append(
                    $"{Flow.Phase} : sauvegardes {Saves.SaveCount}, chargements {Saves.LoadCount} + {Saves.BackupLoadCount}, " +
                    $"sorties {Saves.QuitCount}, objets [{string.Join(", ", Items.Calls)}], " +
                    $"acceptées [{string.Join(", ", Quests.Accepted)}], rendues [{string.Join(", ", Quests.TurnedIn)}], " +
                    $"réponse {Conversation.IsAccepted}, actions de jeu {GameActions}"));
            }
        }

        /// <summary>Nom dans <see cref="OpenScreens"/> de l'écran du dessus, ou null.</summary>
        public string? CurrentName => _screens.FirstOrDefault(entry => entry.Screen == Flow.Screens.Current).Name;

        public void Dispose()
        {
            _phases.Dispose();
            _uiInput.Dispose();
        }

        /// <summary>Contenu de chaque écran ouvert, par nom.</summary>
        public Dictionary<string, string> OpenScreens() =>
            _screens.Where(entry => entry.Screen.IsOpen).ToDictionary(entry => entry.Name, entry => entry.Content());

        /// <summary>Même ordre qu'en jeu : touches, interface, interactions, fin de la frame.</summary>
        public void Frame(int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                _lastActions.Clear();
                _input.Tick();
                _uiInput.Tick();
                if (_input.InteractPressed && _nearby != null)
                {
                    _nearby();
                }
                else if (_input.InteractPressed || _input.AttackPressed || _input.BlockPressed)
                {
                    GameActions++;
                }

                Flow.Screens.EndFrame();
            }
        }

        public void Hold(Key key) => Hold(Devices.ControlFor(Device, key));

        public void Hold(string control) => _input.Hold(control);

        public void Release(Key key) => Release(Devices.ControlFor(Device, key));

        public void Release(string control) => _input.Release(control);

        /// <summary>Appuie puis relâche, une touche après l'autre.</summary>
        public void Tap(params Key[] keys)
        {
            foreach (Key key in keys)
            {
                Hold(key);
                Frame();
                Release(key);
                Frame();
            }
        }

        public void Unplug() => _input.Unplug(Device);

        /// <summary>Descend jusqu'à la ligne puis valide.</summary>
        public void Choose(int row)
        {
            for (int i = 0; i < 10 && SelectedRow != row; i++)
            {
                Tap(Key.Down);
            }

            Assert.That(SelectedRow, Is.EqualTo(row));
            Tap(Key.Submit);
        }

        /// <summary>Depuis l'intro, joue les touches qui mènent à cet endroit et vérifie qu'il est atteint.</summary>
        public void GoTo(Place place)
        {
            switch (place)
            {
                case Place.Intro:
                    break;
                case Place.MainMenu:
                    Tap(Key.Submit);
                    break;
                case Place.Name:
                    GoTo(Place.MainMenu);
                    Choose(MainMenuPresenter.NewGame);
                    break;
                case Place.MenuOptions:
                    GoTo(Place.MainMenu);
                    Choose(MainMenuPresenter.Options);
                    break;
                case Place.LoadFailure:
                    Saves.Failure = LoadFailure.Unavailable;
                    GoTo(Place.MainMenu);
                    Choose(MainMenuPresenter.LoadGame);
                    break;
                case Place.BackupNotice:
                    Saves.LoadedFrom = LoadSource.Backup;
                    GoTo(Place.MainMenu);
                    Choose(MainMenuPresenter.LoadGame);
                    break;
                case Place.World:
                    GoTo(Place.Name);
                    Tap(Key.Submit);
                    break;
                case Place.PauseOptions:
                    GoTo(Place.Pause);
                    Choose(PausePresenter.Options);
                    break;
                case Place.LeaveConfirmation:
                    GoTo(Place.Pause);
                    Choose(PausePresenter.BackToMenu);
                    break;
                default:
                    GoTo(Place.World);
                    Tap(Approach(place));
                    break;
            }

            Assert.That(Flow.Screens.Current, Is.SameAs(ScreenAt(place)), $"{place} au périphérique {Device}");
        }

        /// <summary>Place le joueur devant ce qui ouvre l'écran.</summary>
        /// <returns>Touche de jeu qui l'ouvre.</returns>
        public Key Approach(Place place)
        {
            _nearby = null;
            switch (place)
            {
                case Place.Pause:
                    return Key.Pause;
                case Place.Inventory:
                    return Key.Inventory;
                case Place.Journal:
                    return Key.Journal;
                case Place.Shop:
                    _nearby = _menus.OpenShop;
                    return Key.Interact;
                case Place.QuestBoard:
                    _nearby = Board.Open;
                    return Key.Interact;
                case Place.Dialogue:
                    _nearby = () => Dialogue.Open(Conversation);
                    return Key.Interact;
                case Place.Slideshow:
                    _nearby = () => Slideshow.TryOpen();
                    return Key.Interact;
                default:
                    throw new ArgumentOutOfRangeException(nameof(place), place, "Ne s'ouvre pas depuis le jeu.");
            }
        }

        /// <summary>Place le joueur devant le marchand, qui parle avant d'ouvrir sa boutique.</summary>
        public void ApproachMerchant() => _nearby = () => Dialogue.Open(Conversation, _menus.OpenShop);

        /// <summary>Écran du dessus à cet endroit, ou null en jeu.</summary>
        public UiScreen? ScreenAt(Place place)
        {
            switch (place)
            {
                case Place.Intro: return _intro;
                case Place.MainMenu:
                case Place.Name: return MainMenu;
                case Place.MenuOptions:
                case Place.PauseOptions: return Options;
                case Place.World: return null;
                case Place.Pause: return Pause;
                case Place.LeaveConfirmation: return Confirmation;
                case Place.LoadFailure:
                case Place.BackupNotice: return FailedLoad;
                case Place.Inventory: return Inventory;
                case Place.Shop: return Shop;
                case Place.QuestBoard: return Board;
                case Place.Journal: return Journal;
                case Place.Dialogue: return Dialogue;
                case Place.Slideshow: return Slideshow;
                default: throw new ArgumentOutOfRangeException(nameof(place), place, null);
            }
        }

        private static string Describe(CatalogPresenter catalog) =>
            $"{catalog.Browser.Category}, {catalog.Browser.Focus}, ligne {catalog.Browser.SelectedIndex}, " +
            $"{catalog.Coins} pièces, {catalog.Refusal}";

        private static string Describe(QuestListPresenter quests) =>
            $"ligne {quests.SelectedIndex} sur {quests.Quests.Count}, détail {quests.ShowDetails}";
    }
}
