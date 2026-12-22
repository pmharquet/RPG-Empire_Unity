using System;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Runtime.Interaction;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>Interface absente : aucune conversation ne s'ouvre, aucune quête n'avance.</summary>
    internal sealed class SilentInterface : IConversationView, IInteractionOutcomes
    {
        public void Show(NpcDefinition npc, Conversation conversation, Action closed)
        {
        }

        public DialogueQuestState GetQuestState(int questId) => default;

        public void AcceptQuest(int questId)
        {
        }

        public void TurnInQuest(int questId)
        {
        }

        public void OpenShop()
        {
        }

        public void OpenQuestBoard()
        {
        }

        public void OpenSlideshow()
        {
        }

        public void HerbHarvested(string spotId)
        {
        }
    }
}
