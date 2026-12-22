#nullable enable

using NUnit.Framework;
using RpgEmpire.Domain.Dialogue;

namespace RpgEmpire.Tests.EditMode.Dialogue
{
    public sealed class ConversationTests
    {
        private static DialogueDefinition Offer() => new DialogueDefinition
        {
            Id = "offre",
            NpcId = "duc-michel",
            QuestId = 1,
            Outcome = DialogueResultKind.QuestOffer,
            Lines =
            {
                new DialogueLine { Text = "Un" },
                new DialogueLine { Text = "Deux" },
                new DialogueLine { Text = "Acceptez-vous ?", Choice = true }
            }
        };

        private static DialogueDefinition Simple(DialogueResultKind outcome) => new DialogueDefinition
        {
            Id = "simple",
            NpcId = "damien",
            QuestId = 1,
            Outcome = outcome,
            Lines = { new DialogueLine { Text = "Un" }, new DialogueLine { Text = "Deux" } }
        };

        private static Conversation AtChoice()
        {
            var conversation = new Conversation(Offer());
            conversation.Advance();
            conversation.Advance();
            return conversation;
        }

        [Test]
        public void Advance_PasseLesRepliquesPuisFerme()
        {
            var conversation = new Conversation(Simple(DialogueResultKind.Close));
            Assert.That(conversation.CurrentText, Is.EqualTo("Un"));

            conversation.Advance();
            Assert.That(conversation.CurrentText, Is.EqualTo("Deux"));
            Assert.That(conversation.IsFinished, Is.False);
            Assert.That(conversation.Result, Is.Null);

            conversation.Advance();
            Assert.That(conversation.IsFinished, Is.True);
            Assert.That(conversation.CurrentText, Is.Null);
            Assert.That(conversation.Result!.Value.Kind, Is.EqualTo(DialogueResultKind.Close));
            Assert.That(conversation.Result!.Value.QuestId, Is.Null);
        }

        [Test]
        public void Bug09_ChoixSansEffetHorsDeLaRepliqueQuiLePorte()
        {
            var conversation = new Conversation(Offer());
            for (var i = 0; i < 2; i++)
            {
                Assert.That(conversation.HasChoice, Is.False);
                Assert.That(conversation.Accept(), Is.False);
                Assert.That(conversation.Decline(), Is.False);
                Assert.That(conversation.IsFinished, Is.False);
                conversation.Advance();
            }

            Assert.That(conversation.HasChoice, Is.True);
        }

        [Test]
        public void Accept_ProposeLaQuete()
        {
            var conversation = AtChoice();
            Assert.That(conversation.Accept(), Is.True);
            Assert.That(conversation.Result!.Value.Kind, Is.EqualTo(DialogueResultKind.QuestOffer));
            Assert.That(conversation.Result!.Value.QuestId, Is.EqualTo(1));
        }

        [Test]
        public void Decline_FermeSansQuete()
        {
            var conversation = AtChoice();
            Assert.That(conversation.Decline(), Is.True);
            Assert.That(conversation.Result!.Value.Kind, Is.EqualTo(DialogueResultKind.Close));
        }

        [Test]
        public void Advance_SurLeChoix_VautRefus()
        {
            var conversation = AtChoice();
            conversation.Advance();
            Assert.That(conversation.Result!.Value.Kind, Is.EqualTo(DialogueResultKind.Close));
        }

        [Test]
        public void Rendu_SeulementApresLaDerniereReplique()
        {
            var interrupted = new Conversation(Simple(DialogueResultKind.QuestTurnIn));
            interrupted.Close();
            Assert.That(interrupted.Result!.Value.Kind, Is.EqualTo(DialogueResultKind.Close));

            var complete = new Conversation(Simple(DialogueResultKind.QuestTurnIn));
            complete.Advance();
            complete.Advance();
            Assert.That(complete.Result!.Value.Kind, Is.EqualTo(DialogueResultKind.QuestTurnIn));
            Assert.That(complete.Result!.Value.QuestId, Is.EqualTo(1));
        }

        [Test]
        public void Finie_LeResultatNeChangePlus()
        {
            var conversation = AtChoice();
            conversation.Accept();
            conversation.Close();
            conversation.Advance();
            Assert.That(conversation.Accept(), Is.False);
            Assert.That(conversation.Decline(), Is.False);
            Assert.That(conversation.Result!.Value.Kind, Is.EqualTo(DialogueResultKind.QuestOffer));
        }
    }
}
