#nullable enable

using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Domain.Items;

namespace RpgEmpire.Runtime.Interaction
{
    /// <summary>Exécute l'interaction d'une cible activée.</summary>
    public sealed class InteractionRouter
    {
        private readonly Dictionary<string, NpcDefinition> _npcs;
        private readonly DialogueCatalog _dialogues;
        private readonly HerbPatches _herbs;
        private readonly IItemStore _items;
        private readonly IConversationView _view;
        private readonly IInteractionOutcomes _outcomes;

        public InteractionRouter(
            IEnumerable<NpcDefinition> npcs,
            DialogueCatalog dialogues,
            HerbPatches herbs,
            IItemStore items,
            IConversationView view,
            IInteractionOutcomes outcomes)
        {
            _npcs = npcs.ToDictionary(npc => npc.Id);
            _dialogues = dialogues;
            _herbs = herbs;
            _items = items;
            _view = view;
            _outcomes = outcomes;
        }

        public void Activate(InteractionTarget target)
        {
            switch (target.Kind)
            {
                case InteractionKind.Npc:
                    Talk(_npcs[target.Id]);
                    break;
                case InteractionKind.QuestBoard:
                    _outcomes.OpenQuestBoard();
                    break;
                case InteractionKind.Slideshow:
                    _outcomes.OpenSlideshow();
                    break;
                case InteractionKind.Herb:
                    if (_herbs.TryHarvest(target.Id, _items))
                    {
                        _outcomes.HerbHarvested(target.Id);
                    }

                    break;
            }
        }

        private void Talk(NpcDefinition npc)
        {
            if (!_dialogues.TryStart(npc.Id, _outcomes.GetQuestState, out Conversation? conversation))
            {
                return;
            }

            if (conversation!.IsFinished)
            {
                Apply(conversation);
                return;
            }

            bool applied = false;
            _view.Show(npc, conversation, () =>
            {
                if (!applied)
                {
                    applied = true;
                    Apply(conversation);
                }
            });
        }

        private void Apply(Conversation conversation)
        {
            // Une vue fermée avant la fin vaut interruption.
            conversation.Close();
            DialogueResult result = conversation.Result!.Value;
            switch (result.Kind)
            {
                case DialogueResultKind.QuestOffer:
                    _outcomes.AcceptQuest(result.QuestId!.Value);
                    break;
                case DialogueResultKind.QuestTurnIn:
                    _outcomes.TurnInQuest(result.QuestId!.Value);
                    break;
                case DialogueResultKind.OpenShop:
                    _outcomes.OpenShop();
                    break;
            }
        }
    }
}
