using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Session;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Options;
using RpgEmpire.Runtime.UI.Quests;
using RpgEmpire.Runtime.UI.Shop;
using RpgEmpire.Tests.PlayMode.App;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Lit pour le pilote le jeu lancé par la scène. Ne garde ni partie ni monde : chaque retour au menu les détruit, et
    /// les retenir ici ressemblerait à une fuite du jeu.
    /// </summary>
    internal sealed class GameLink : IGameView
    {
        private const string HiddenClass = "rpg-hidden";

        private readonly GameBootstrap _game;
        private readonly VisualElement _frame;

        /// <param name="game">Jeu dont <see cref="GameBootstrap.IsReady"/> est déjà vrai.</param>
        public GameLink(GameBootstrap game)
        {
            _game = game;
            _frame = Object.FindAnyObjectByType<GameScreen>().Frame;
            Npcs = ProjectData.LoadDatabase().CopyNpcs()
                .Select(npc => new PlaceView(
                    npc.Id, npc.DisplayName, new MapPosition(npc.X, npc.Y), npc.Role == NpcRole.Merchant))
                .ToArray();
        }

        public ScreenKind Screen
        {
            get
            {
                switch (_game.Screens.Current)
                {
                    case null: return PhaseScreen;
                    case IntroPresenter _: return ScreenKind.Intro;
                    case MainMenuPresenter _: return ScreenKind.MainMenu;
                    case PausePresenter _: return ScreenKind.Paused;
                    case OptionsPresenter _: return ScreenKind.Options;
                    case LeaveConfirmationPresenter _: return ScreenKind.LeaveConfirmation;
                    case DialoguePresenter _: return ScreenKind.Dialogue;
                    case InventoryPresenter _: return ScreenKind.Inventory;
                    case ShopPresenter _: return ScreenKind.Shop;
                    case QuestBoardPresenter _: return ScreenKind.QuestBoard;
                    case QuestJournalPresenter _: return ScreenKind.QuestJournal;
                    case SlideshowPresenter _: return ScreenKind.Slideshow;
                    case var other: throw new JourneyFailure($"écran inconnu du pilote : {other.GetType().Name}");
                }
            }
        }

        public string SelectedText
        {
            get
            {
                switch (_game.Screens.Current)
                {
                    case MainMenuPresenter menu: return LabelAt(menu.Rows, menu.SelectedIndex);
                    case PausePresenter pause: return LabelAt(pause.Rows, pause.SelectedIndex);
                    case OptionsPresenter options: return LabelAt(options.Rows, options.SelectedIndex);
                    case LeaveConfirmationPresenter leave: return LabelAt(leave.Rows, leave.SelectedIndex);
                    case CatalogPresenter catalog when catalog.Browser.Focus == BrowserFocus.Categories:
                        return MenuTexts.Category(catalog.Browser.Category);
                    case CatalogPresenter catalog: return catalog.Rows.Single(row => row.IsSelected).Label;
                    case QuestBoardPresenter board when board.Selected != null: return QuestTexts.BoardRow(board.Selected);
                    case QuestJournalPresenter journal when journal.Selected != null: return journal.Selected.Title;
                    case SlideshowPresenter slides: return $"{slides.Index + 1} / {SlideshowPresenter.SlideCount}";
                    default: return string.Empty;
                }
            }
        }

        public string Message
        {
            get
            {
                switch (_game.Screens.Current)
                {
                    case MainMenuPresenter menu: return menu.Message;
                    case PausePresenter pause: return pause.Message;
                    case OptionsPresenter options: return options.Message;
                    case LeaveConfirmationPresenter leave: return leave.Message;
                    case CatalogPresenter catalog: return catalog.Refusal;
                    default: return string.Empty;
                }
            }
        }

        public bool IsEnteringName => _game.Screens.Current is MainMenuPresenter menu && menu.IsEnteringName;

        public string Speaker => _game.Screens.Current is DialoguePresenter dialogue ? dialogue.Speaker : string.Empty;

        public string DialogueText =>
            _game.Screens.Current is DialoguePresenter dialogue ? dialogue.VisibleText : string.Empty;

        public bool IsDialogueTextWhole =>
            _game.Screens.Current is DialoguePresenter dialogue && dialogue.HiddenLength == 0;

        public bool CanAnswer => _game.Screens.Current is DialoguePresenter dialogue && dialogue.CanAnswer;

        public string Banner => _frame.Q("zone-banner").ClassListContains(HiddenClass)
            ? string.Empty
            : _frame.Q<Label>("zone-name").text;

        public bool HasGame => _game.Session != null && _game.World != null;

        public PlayerView Player
        {
            get
            {
                PlayerSimulation player = World.Player.Simulation;
                return new PlayerView(
                    Session.PlayerName,
                    new MapPosition(player.Position.X, player.Position.Y),
                    player.Body,
                    (LookDirection)player.Facing,
                    Session.Health.Current,
                    Session.Health.Max,
                    player.SetIndex + 1,
                    player.CurrentAttack?.Definition.Id ?? string.Empty);
            }
        }

        public IReadOnlyList<MonsterView> Monsters => World.Monsters.Simulation.Actors.Select(ViewOf).ToArray();

        public IReadOnlyList<PlaceView> Npcs { get; }

        public MapPosition QuestBoard => InteractionPlaces.QuestBoard;

        public MapPosition Slideshow => InteractionPlaces.Slideshow;

        public IReadOnlyDictionary<string, int> Items => Session.Inventory.Catalog.Items
            .ToDictionary(item => item.Id, item => Session.Inventory.Count(item.Id));

        public CollisionMap Collisions => _game.Map.Collisions;

        private GameSession Session => _game.Session ?? throw new JourneyFailure("aucune partie en cours");

        private GameWorld World => _game.World ?? throw new JourneyFailure("aucun monde en cours");

        private ScreenKind PhaseScreen
        {
            get
            {
                switch (_game.Flow.Phase)
                {
                    case GamePhase.Intro: return ScreenKind.Intro;
                    case GamePhase.MainMenu: return ScreenKind.MainMenu;
                    case GamePhase.Paused: return ScreenKind.Paused;
                    default: return ScreenKind.Playing;
                }
            }
        }

        public bool IsEquipped(string itemId) => Session.Inventory.IsEquipped(itemId);

        public string ItemName(string itemId) => Session.Inventory.Catalog.Get(itemId).Name;

        public QuestStage Quest(int questId) => (QuestStage)Session.Quests.GetStatus(questId).State;

        public string? ZoneAt(MapPosition position) =>
            _game.Map.Zones.FindAt(new TilePoint(position.X, position.Row + PlayerMetrics.FeetToCenter))?.Name;

        private static string LabelAt(IReadOnlyList<ListRowData> rows, int index) =>
            index >= 0 && index < rows.Count ? rows[index].Label : string.Empty;

        private static MonsterView ViewOf(MonsterActor monster)
        {
            var size = monster.Definition.BoxSize;
            return new MonsterView(
                monster.Definition.Id,
                TileRect.FromCenter(monster.Position.X, monster.Position.Y, size.X, size.Y),
                new MapPosition(monster.SpawnPosition.X, monster.SpawnPosition.Y),
                monster.Health,
                monster.Definition.MaxHealth,
                monster.Definition.Attack != null);
        }
    }
}
