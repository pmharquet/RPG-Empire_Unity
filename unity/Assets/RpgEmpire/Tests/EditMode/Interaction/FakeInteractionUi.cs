#nullable enable

using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Runtime.Interaction;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    /// <summary>Note ce que les interactions ouvrent, dans l'ordre : « parler duc-michel », « boutique »...</summary>
    internal sealed class FakeInteractionUi : IConversationView, IInteractionOutcomes
    {
        public List<string> Calls { get; } = new List<string>();

        public Conversation? Conversation { get; private set; }

        public void Show(NpcDefinition npc, Conversation conversation, Action closed)
        {
            Conversation = conversation;
            Calls.Add($"parler {npc.Id}");
        }

        public DialogueQuestState GetQuestState(int questId) => DialogueQuestState.Available;

        public void AcceptQuest(int questId) => Calls.Add($"accepter {questId}");

        public void TurnInQuest(int questId) => Calls.Add($"rendre {questId}");

        public void OpenShop() => Calls.Add("boutique");

        public void OpenQuestBoard() => Calls.Add("tableau");

        public void OpenSlideshow() => Calls.Add("diaporama");

        public void HerbHarvested(string spotId) => Calls.Add($"cueillir {spotId}");
    }
}
