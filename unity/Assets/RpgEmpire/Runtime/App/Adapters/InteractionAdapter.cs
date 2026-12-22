using System;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Runtime.UI.Dialogue.Contracts;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Quests;
using RpgEmpire.Runtime.UI.Shop;

namespace RpgEmpire.Runtime.App.Adapters
{
    /// <summary>
    /// Côté interface et partie d'<see cref="InteractionRouter"/> : montre les conversations, transmet leur issue
    /// à la partie et ouvre les écrans. Les règles des quêtes restent dans <see cref="GameSession"/>.
    /// </summary>
    public sealed class InteractionAdapter : IConversationView, IInteractionOutcomes
    {
        private readonly GameSession _session;
        private readonly HudAdapter _hud;
        private readonly DialoguePresenter _dialogue;
        private readonly MenuCoordinator _menus;
        private readonly QuestBoardPresenter _questBoard;
        private readonly SlideshowPresenter _slideshow;

        // Le routeur ne donne que le numéro de la quête, la partie veut la conversation : elle est gardée
        // le temps qu'il applique l'issue.
        private Conversation? _closed;

        public InteractionAdapter(
            GameSession session,
            HudAdapter hud,
            DialoguePresenter dialogue,
            MenuCoordinator menus,
            QuestBoardPresenter questBoard,
            SlideshowPresenter slideshow)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _hud = hud ?? throw new ArgumentNullException(nameof(hud));
            _dialogue = dialogue ?? throw new ArgumentNullException(nameof(dialogue));
            _menus = menus ?? throw new ArgumentNullException(nameof(menus));
            _questBoard = questBoard ?? throw new ArgumentNullException(nameof(questBoard));
            _slideshow = slideshow ?? throw new ArgumentNullException(nameof(slideshow));
        }

        public void Show(NpcDefinition npc, Conversation conversation, Action closed) =>
            _dialogue.Open(new ShownConversation(npc, conversation), () =>
            {
                _closed = conversation;
                closed();
                _closed = null;
            });

        public DialogueQuestState GetQuestState(int questId) => _session.GetDialogueState(questId);

        public void AcceptQuest(int questId) => ApplyDialogue();

        public void TurnInQuest(int questId) => ApplyDialogue();

        public void OpenShop() => _menus.OpenShop();

        public void OpenQuestBoard() => _questBoard.Open();

        public void OpenSlideshow() => _slideshow.TryOpen();

        public void HerbHarvested(string spotId) => _hud.NotifyLoot(HerbPatches.ItemId, 1);

        private void ApplyDialogue() => _session.ApplyDialogue(
            _closed ?? throw new InvalidOperationException("Une quête ne change qu'à la fin d'un dialogue affiché."));

        private sealed class ShownConversation : IConversation
        {
            private readonly Conversation _conversation;

            public ShownConversation(NpcDefinition npc, Conversation conversation)
            {
                Speaker = npc.DisplayName;
                _conversation = conversation;
            }

            public string Speaker { get; }

            public string? CurrentText => _conversation.CurrentText;

            public bool HasChoice => _conversation.HasChoice;

            public void Advance() => _conversation.Advance();

            public void Accept() => _conversation.Accept();

            public void Refuse() => _conversation.Decline();
        }
    }
}
