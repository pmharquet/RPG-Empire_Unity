#nullable enable

using System;
using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;
using RpgEmpire.Runtime.Interaction;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    public sealed class InteractionRouterTests
    {
        private FakeOutcomes _outcomes = null!;
        private FakeView _view = null!;
        private FakeItemStore _items = null!;
        private InteractionRouter _router = null!;

        [SetUp]
        public void SetUp()
        {
            _outcomes = new FakeOutcomes();
            _view = new FakeView();
            _items = new FakeItemStore();
            var npcs = new[]
            {
                new NpcDefinition { Id = "duc" }, new NpcDefinition { Id = "marchand" }, new NpcDefinition { Id = "muet" }
            };
            var dialogues = new DialogueCatalog(new[]
            {
                new DialogueDefinition
                {
                    Id = "offre", NpcId = "duc", QuestId = 1, QuestState = DialogueQuestState.Available,
                    Outcome = DialogueResultKind.QuestOffer,
                    Lines = { new DialogueLine { Text = "Acceptez-vous ?", Choice = true } }
                },
                new DialogueDefinition
                {
                    Id = "rendu", NpcId = "duc", QuestId = 1, QuestState = DialogueQuestState.ReadyToTurnIn,
                    Outcome = DialogueResultKind.QuestTurnIn,
                    Lines = { new DialogueLine { Text = "Merci" } }
                },
                new DialogueDefinition { Id = "marchand", NpcId = "marchand", Outcome = DialogueResultKind.OpenShop }
            });
            var herbs = new HerbPatches(new[] { new HerbSpot("herbe-1", new MapPosition(0f, 0f)) });
            _router = new InteractionRouter(npcs, dialogues, herbs, _items, _view, _outcomes);
        }

        private void Activate(InteractionKind kind, string id = "") =>
            _router.Activate(new InteractionTarget(id, kind, new MapPosition(0f, 0f), 1f, 1f));

        [Test]
        public void QueteAcceptee_AppliqueeUneFoisALaFermeture()
        {
            Activate(InteractionKind.Npc, "duc");
            _view.Conversation!.Accept();
            Assert.That(_outcomes.Calls, Is.Empty);
            _view.Closed!();
            _view.Closed!();
            Assert.That(_outcomes.Calls, Is.EqualTo(new[] { "accepter 1" }));
        }

        [Test]
        public void QueteRefuseeOuVueInterrompue_SansEffet()
        {
            Activate(InteractionKind.Npc, "duc");
            _view.Conversation!.Decline();
            _view.Closed!();
            Activate(InteractionKind.Npc, "duc");
            _view.Closed!();
            Assert.That(_outcomes.Calls, Is.Empty);
        }

        [Test]
        public void QuetePrete_EstRendue()
        {
            _outcomes.State = DialogueQuestState.ReadyToTurnIn;
            Activate(InteractionKind.Npc, "duc");
            _view.Conversation!.Advance();
            _view.Closed!();
            Assert.That(_outcomes.Calls, Is.EqualTo(new[] { "rendre 1" }));
        }

        [Test]
        public void Marchand_OuvreLaBoutiqueSansCadreDeDialogue()
        {
            Activate(InteractionKind.Npc, "marchand");
            Assert.That(_view.Conversation, Is.Null);
            Assert.That(_outcomes.Calls, Is.EqualTo(new[] { "boutique" }));
        }

        [Test]
        public void PnjSansDialogue_NeFaitRien()
        {
            Activate(InteractionKind.Npc, "muet");
            Assert.That(_view.Conversation, Is.Null);
            Assert.That(_outcomes.Calls, Is.Empty);
        }

        [Test]
        public void TableauDiaporamaEtHerbe()
        {
            Activate(InteractionKind.QuestBoard);
            Activate(InteractionKind.Slideshow);
            Activate(InteractionKind.Herb, "herbe-1");
            Activate(InteractionKind.Herb, "herbe-1");
            Assert.That(_outcomes.Calls, Is.EqualTo(new[] { "tableau", "diaporama", "herbe herbe-1" }));
            Assert.That(_items.Count("herbe-soin"), Is.EqualTo(1));
        }

        private sealed class FakeView : IConversationView
        {
            public Conversation? Conversation { get; private set; }

            public Action? Closed { get; private set; }

            public void Show(NpcDefinition npc, Conversation conversation, Action closed)
            {
                Conversation = conversation;
                Closed = closed;
            }
        }

        private sealed class FakeOutcomes : IInteractionOutcomes
        {
            public List<string> Calls { get; } = new List<string>();

            public DialogueQuestState State { get; set; } = DialogueQuestState.Available;

            public DialogueQuestState GetQuestState(int questId) => State;

            public void AcceptQuest(int questId) => Calls.Add($"accepter {questId}");

            public void TurnInQuest(int questId) => Calls.Add($"rendre {questId}");

            public void OpenShop() => Calls.Add("boutique");

            public void OpenQuestBoard() => Calls.Add("tableau");

            public void OpenSlideshow() => Calls.Add("diaporama");

            public void HerbHarvested(string spotId) => Calls.Add($"herbe {spotId}");
        }
    }
}
