using System;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Runtime.UI.Hud;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Quests;
using RpgEmpire.Runtime.UI.Shop;

namespace RpgEmpire.Tests.EditMode.Adapters
{
    /// <summary>
    /// Vraie partie reliée aux vrais écrans, sans leurs vues : monde, pile d'écrans et interactions sont
    /// pilotés comme en jeu, par des touches.
    /// </summary>
    internal sealed class TestGame
    {
        public const string HerbSpotId = "herbe-1";

        private readonly InteractionRouter _interactions;
        private readonly ScreenRouter _router;

        public TestGame()
            : this(GameSession.StartNew(TestDefinitions.Create(), "Pol", Guid.NewGuid()))
        {
        }

        public TestGame(GameSession session)
        {
            Session = session;
            Flow = new GameFlow(Screens);
            Flow.FinishIntro();
            Flow.StartPlaying();
            Screens.EndFrame();

            Quests = new QuestAdapter(TestDefinitions.Create().Quests, session.Quests);
            Items = new InventoryAdapter(session);
            Shop = new ShopAdapter(session.Shop);
            Board = new QuestBoardPresenter(Screens, Quests, Quests);
            QuestLog = new QuestJournalPresenter(Screens, Quests);
            Dialogue = new DialoguePresenter(Screens, new DialogueSettings { ProgressiveText = false });
            InventoryMenu = new InventoryPresenter(Screens, Items, Items);
            ShopMenu = new ShopPresenter(Screens, Items, Shop, Shop);
            Slideshow = new SlideshowPresenter(Flow);
            _router = new ScreenRouter(Flow, InventoryMenu, QuestLog);

            Hud = new HudAdapter(
                new PlayerStatusPresenter(HudView), new ZoneBannerPresenter(HudView),
                new NotificationPresenter(HudView), session);
            var adapter = new InteractionAdapter(
                session, Hud, Dialogue, new MenuCoordinator(InventoryMenu, ShopMenu), Board, Slideshow);
            _interactions = new InteractionRouter(
                new[] { TestDefinitions.Duke, TestDefinitions.Merchant, TestDefinitions.Villager },
                TestDefinitions.Create().Dialogues,
                new HerbPatches(new[] { new HerbSpot(HerbSpotId, default) }),
                session.Inventory,
                adapter,
                adapter);
        }

        public GameSession Session { get; }
        public QuestAdapter Quests { get; }
        public InventoryAdapter Items { get; }
        public ShopAdapter Shop { get; }

        public UiScreenStack Screens { get; } = new UiScreenStack();
        public GameFlow Flow { get; }
        public QuestBoardPresenter Board { get; }
        public QuestJournalPresenter QuestLog { get; }
        public DialoguePresenter Dialogue { get; }
        public InventoryPresenter InventoryMenu { get; }
        public ShopPresenter ShopMenu { get; }
        public SlideshowPresenter Slideshow { get; }

        public FakeHudView HudView { get; } = new FakeHudView();
        public HudAdapter Hud { get; }

        /// <summary>Cible que F active quand aucun écran n'est ouvert.</summary>
        public InteractionTarget? Nearby { get; set; }

        public static InteractionTarget Target(InteractionKind kind, string id = "cible") =>
            new InteractionTarget(id, kind, default(MapPosition), 1f, 1f);

        /// <summary>Appuie sur des touches, une par frame.</summary>
        public void Press(params UiAction[] actions)
        {
            foreach (var action in actions)
            {
                if (action == UiAction.Cancel)
                {
                    Flow.HandleEscape();
                }
                else if (!_router.Handle(action) && action == UiAction.Interact && Nearby != null)
                {
                    _interactions.Activate(Nearby);
                }

                Screens.EndFrame();
            }
        }

        public void TalkTo(string npcId)
        {
            Nearby = Target(InteractionKind.Npc, npcId);
            Press(UiAction.Interact);
        }
    }
}
