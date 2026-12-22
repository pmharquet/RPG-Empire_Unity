using System;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.Data;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Runtime.UI.Dialogue.Contracts;
using RpgEmpire.Runtime.UI.Hud;
using RpgEmpire.Runtime.UI.Inventory;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Quests;
using RpgEmpire.Runtime.UI.Shop;

namespace RpgEmpire.Runtime.App
{
    /// <summary>
    /// Interface d'une partie : HUD, inventaire, boutique, quêtes et dialogues. Une partie chargée ou recommencée
    /// en crée une autre, après avoir libéré celle-ci.
    /// </summary>
    public sealed class SessionScreens : IDisposable
    {
        private readonly WindowsRoot _windows;
        private readonly HudAdapter _hud;
        private readonly InventoryAdapter _inventory;
        private readonly QuestAdapter _quests;
        private readonly MenuCoordinator _menus;
        private readonly QuestBoardPresenter _questBoard;
        private readonly QuestJournalPresenter _questJournal;
        private readonly DialoguePresenter _dialogue;
        private readonly ScreenRouter _router;

        public SessionScreens(
            GameSession session,
            GameDatabase database,
            GameFlow flow,
            HudController hud,
            WindowsRoot windows,
            SlideshowPresenter slideshow,
            IDialogueSettings dialogueSettings)
        {
            _windows = windows;
            _hud = new HudAdapter(hud.PlayerStatus, hud.ZoneBanner, hud.Notifications, session);

            // L'inventaire et la boutique partagent la même vue de la réserve (BUG-16).
            _inventory = new InventoryAdapter(session);
            var shop = new ShopAdapter(session.Shop);
            _menus = new MenuCoordinator(
                new InventoryPresenter(flow.Screens, _inventory, _inventory),
                new ShopPresenter(flow.Screens, _inventory, shop, shop));

            _quests = new QuestAdapter(database.Quests, session.Quests);
            _questBoard = new QuestBoardPresenter(flow.Screens, _quests, _quests);
            _questJournal = new QuestJournalPresenter(flow.Screens, _quests);
            _dialogue = new DialoguePresenter(flow.Screens, dialogueSettings);

            _router = new ScreenRouter(flow, _menus.Inventory, _questJournal);
            Interactions = new InteractionAdapter(session, _hud, _dialogue, _menus, _questBoard, slideshow);
            windows.Initialize(_menus, _questBoard, _questJournal, _dialogue);
        }

        /// <summary>Conversations et effets des interactions du monde.</summary>
        public InteractionAdapter Interactions { get; }

        /// <returns>Faux si l'action revient au monde.</returns>
        public bool Handle(UiAction action) => _router.Handle(action);

        /// <summary>
        /// À appeler à chaque image, pause comprise, après le monde. Le texte des dialogues avance dans sa vue.
        /// </summary>
        public void Tick() => _hud.Refresh();

        public void Dispose()
        {
            // Les vues écoutent les présentateurs, qui écoutent les adaptateurs : libérés dans cet ordre.
            _windows.Clear();

            // Le dialogue d'abord : en se fermant, il peut ouvrir la boutique ou le tableau.
            _dialogue.Close();
            _menus.Dispose();
            _questBoard.Close();
            _questBoard.Dispose();
            _questJournal.Close();
            _questJournal.Dispose();
            _quests.Dispose();
            _inventory.Dispose();
            _hud.Dispose();
        }
    }
}
