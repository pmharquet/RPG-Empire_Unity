#nullable enable

using System;
using NUnit.Framework;
using RpgEmpire.Domain.Dialogue;

namespace RpgEmpire.Tests.EditMode.Dialogue
{
    public sealed class DialogueCatalogTests
    {
        private static DialogueDefinition Dialogue(string id, string text = "Bonjour") => new DialogueDefinition
        {
            Id = id,
            NpcId = "pnj",
            Lines = { new DialogueLine { Text = text } }
        };

        private static void AssertInvalid(params DialogueDefinition[] dialogues) =>
            Assert.Throws<ArgumentException>(() => new DialogueCatalog(dialogues));

        [Test]
        public void TryStart_PrefereLeDialogueLieALaQuete()
        {
            var conditional = Dialogue("rendue", "Merci");
            conditional.QuestId = 1;
            conditional.QuestState = DialogueQuestState.TurnedIn;
            var catalog = new DialogueCatalog(new[] { Dialogue("defaut"), conditional });

            Assert.That(catalog.TryStart("pnj", _ => DialogueQuestState.TurnedIn, out var after), Is.True);
            Assert.That(after!.CurrentText, Is.EqualTo("Merci"));
            Assert.That(catalog.TryStart("pnj", _ => DialogueQuestState.Available, out var before), Is.True);
            Assert.That(before!.CurrentText, Is.EqualTo("Bonjour"));
        }

        [Test]
        public void TryStart_RepartDuDebut()
        {
            var dialogue = Dialogue("a", "Un");
            dialogue.Lines.Add(new DialogueLine { Text = "Deux" });
            var catalog = new DialogueCatalog(new[] { dialogue });

            catalog.TryStart("pnj", _ => DialogueQuestState.Available, out var first);
            first!.Advance();
            catalog.TryStart("pnj", _ => DialogueQuestState.Available, out var second);
            Assert.That(second!.CurrentText, Is.EqualTo("Un"));
        }

        [Test]
        public void Bug32_DialogueAbsentOuInutilise_NePlantePas()
        {
            var unused = Dialogue("inutilise");
            unused.Unused = true;
            var catalog = new DialogueCatalog(new[] { unused });

            Assert.That(catalog.TryStart("pnj", _ => DialogueQuestState.Available, out var conversation), Is.False);
            Assert.That(conversation, Is.Null);
            Assert.That(catalog.TryStart("inconnu", _ => DialogueQuestState.Available, out _), Is.False);
        }

        [Test]
        public void Constructeur_RefuseLesDefinitionsIncoherentes()
        {
            AssertInvalid(Dialogue(""));
            AssertInvalid(Dialogue("a"), Dialogue("a"));
            AssertInvalid(Dialogue("a"), Dialogue("b"));
            AssertInvalid(Dialogue("a", " "));

            var earlyChoice = Dialogue("a");
            earlyChoice.Lines[0].Choice = true;
            earlyChoice.Lines.Add(new DialogueLine { Text = "Suite" });
            AssertInvalid(earlyChoice);

            var offerWithoutChoice = Dialogue("a");
            offerWithoutChoice.QuestId = 1;
            offerWithoutChoice.Outcome = DialogueResultKind.QuestOffer;
            AssertInvalid(offerWithoutChoice);

            var turnInWithoutQuest = Dialogue("a");
            turnInWithoutQuest.Outcome = DialogueResultKind.QuestTurnIn;
            AssertInvalid(turnInWithoutQuest);
        }
    }
}
