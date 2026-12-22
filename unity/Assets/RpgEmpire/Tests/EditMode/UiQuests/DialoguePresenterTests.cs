using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Runtime.UI.Dialogue.Contracts;

namespace RpgEmpire.Tests.EditMode.UiQuests
{
    public sealed class DialoguePresenterTests
    {
        private const string Accented = "Ça, « l'Épée » du cœur… où êtes-vous, Théon ? ";

        [Test]
        public void ProgressiveText_RevealsThenAdvanceCompletesBeforeNextLine()
        {
            var dialogue = Open(Progressive(10f), "Bonjour", "Adieu");
            Assert.That(dialogue.VisibleText, Is.Empty);

            dialogue.Tick(0.35f);
            Assert.That(dialogue.VisibleText, Is.EqualTo("Bon"));
            Assert.That(dialogue.Line, Is.EqualTo("Bonjour"));
            Assert.That(dialogue.HiddenLength, Is.EqualTo(4));

            dialogue.Advance();
            Assert.That(dialogue.VisibleText, Is.EqualTo("Bonjour"));

            dialogue.Advance();
            Assert.That(dialogue.Line, Is.EqualTo("Adieu"));
        }

        [Test]
        public void Tick_WithoutANewLetter_ChangesNothing()
        {
            var dialogue = Open(Progressive(10f), "Bonjour");
            var changes = 0;
            dialogue.Changed += () => changes++;

            for (var i = 0; i < 4; i++)
            {
                dialogue.Tick(0.04f);
            }

            Assert.That(dialogue.VisibleText, Is.EqualTo("B"));
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void InstantText_ShowsWholeLineAtOnce()
        {
            var dialogue = Open(Instant(), "Bonjour", "Adieu");

            Assert.That(dialogue.VisibleText, Is.EqualTo("Bonjour"));
            dialogue.Advance();
            Assert.That(dialogue.VisibleText, Is.EqualTo("Adieu"));
            dialogue.Advance();
            Assert.That(dialogue.IsOpen, Is.False);
        }

        [Test]
        public void DisablingProgressiveText_CompletesCurrentLine()
        {
            var settings = Progressive();
            var dialogue = Open(settings, "Bonjour");

            settings.ProgressiveText = false;
            dialogue.Tick(0.001f);

            Assert.That(dialogue.VisibleText, Is.EqualTo("Bonjour"));
        }

        [Test]
        public void LongAccentedText_IsRevealedIntact()
        {
            var line = string.Concat(Enumerable.Repeat(Accented, 40));
            var dialogue = Open(Progressive(), line);

            var ticks = 0;
            while (dialogue.HiddenLength > 0 && ticks++ < 10000)
            {
                dialogue.Tick(0.016f);
                Assert.That(dialogue.VisibleText, Is.EqualTo(line.Substring(0, line.Length - dialogue.HiddenLength)));
            }

            Assert.That(dialogue.VisibleText, Is.EqualTo(line));
        }

        [Test]
        public void CombiningAccent_IsNeverSeparatedFromItsLetter()
        {
            var dialogue = Open(Progressive(1f), "e\u0301te\u0301");

            dialogue.Tick(1f);

            Assert.That(dialogue.VisibleText, Is.EqualTo("e\u0301"));
        }

        [Test]
        public void Answers_AreOfferedOnlyOnceTheChoiceIsFullyShown()
        {
            var talk = new FakeConversation("Un", "Deux ?") { ChoiceOnLastLine = true };
            var dialogue = Open(Progressive(), talk);

            dialogue.Accept();
            dialogue.Advance();
            Assert.That(dialogue.CanAnswer, Is.False);
            dialogue.Accept();
            dialogue.Refuse();
            dialogue.Advance();
            dialogue.Accept();
            Assert.That(dialogue.CanAnswer, Is.False);
            Assert.That(talk.Accepted + talk.Refused, Is.Zero);

            dialogue.Advance();
            Assert.That(dialogue.CanAnswer, Is.True);
        }

        [Test]
        public void WithoutChoice_AnswersDoNothing()
        {
            var talk = new FakeConversation("Bonjour");
            var dialogue = Open(Instant(), talk);

            dialogue.Accept();
            dialogue.Refuse();

            Assert.That(dialogue.CanAnswer, Is.False);
            Assert.That(dialogue.IsOpen, Is.True);
            Assert.That(talk.Accepted + talk.Refused, Is.Zero);
        }

        [Test]
        public void RepeatedAccept_AcceptsOnceAndCloses()
        {
            var talk = new FakeConversation("Acceptez-vous ?") { ChoiceOnLastLine = true };
            var dialogue = Open(Instant(), talk);

            dialogue.Accept();
            dialogue.Accept();
            dialogue.Refuse();

            Assert.That(talk.Accepted, Is.EqualTo(1));
            Assert.That(talk.Refused, Is.Zero);
            Assert.That(dialogue.IsOpen, Is.False);
        }

        [Test]
        public void Refuse_NotifiesAndCloses()
        {
            var talk = new FakeConversation("Acceptez-vous ?") { ChoiceOnLastLine = true };
            var dialogue = Open(Instant(), talk);

            dialogue.Refuse();

            Assert.That(talk.Refused, Is.EqualTo(1));
            Assert.That(dialogue.IsOpen, Is.False);
        }

        [Test]
        public void MashingAdvance_NeverAccepts()
        {
            var talk = new FakeConversation("Un", "Deux", "Trois ?") { ChoiceOnLastLine = true };
            var dialogue = Open(Progressive(), talk);

            for (var i = 0; i < 50; i++)
            {
                dialogue.Advance();
            }

            Assert.That(dialogue.IsOpen, Is.False);
            Assert.That(talk.Accepted, Is.Zero);
        }

        [Test]
        public void AcceptingMayContinueTheConversation()
        {
            var talk = new FakeConversation("Acceptez-vous ?", "Merci.") { ChoiceLine = 0 };
            var dialogue = Open(Instant(), talk);

            dialogue.Accept();

            Assert.That(dialogue.IsOpen, Is.True);
            Assert.That(dialogue.VisibleText, Is.EqualTo("Merci."));
        }

        [Test]
        public void Closed_IsCalledOnce_ScreenAlreadyOffTheStack()
        {
            var screens = new UiScreenStack();
            var dialogue = new DialoguePresenter(screens, Instant());
            var closed = 0;

            dialogue.Open(new FakeConversation("Bonjour"), () =>
            {
                closed++;
                Assert.That(screens.Current, Is.Null);
            });
            screens.EndFrame();
            screens.Handle(UiAction.Submit);
            dialogue.Close();

            Assert.That(closed, Is.EqualTo(1));
        }

        [Test]
        public void Cancel_InterruptsWithoutAnswering()
        {
            var screens = new UiScreenStack();
            var dialogue = new DialoguePresenter(screens, Instant());
            var talk = new FakeConversation("Acceptez-vous ?") { ChoiceOnLastLine = true };
            var closed = 0;
            dialogue.Open(talk, () => closed++);
            screens.EndFrame();

            screens.Handle(UiAction.Cancel);

            Assert.That(dialogue.IsOpen, Is.False);
            Assert.That(closed, Is.EqualTo(1));
            Assert.That(talk.Accepted + talk.Refused, Is.Zero);
        }

        [Test]
        public void EndOfDialogue_CanOpenAnotherScreen_WhichIgnoresTheSameKey()
        {
            var screens = new UiScreenStack();
            var dialogue = new DialoguePresenter(screens, Instant());
            var next = new DialoguePresenter(screens, Instant());
            dialogue.Open(new FakeConversation("Bonjour"), () => next.Open(new FakeConversation("Boutique")));
            screens.EndFrame();

            screens.Handle(UiAction.Submit);
            screens.Handle(UiAction.Submit);

            Assert.That(dialogue.IsOpen, Is.False);
            Assert.That(next.IsOpen, Is.True);
            Assert.That(screens.Current, Is.SameAs(next));
        }

        [Test]
        public void Opening_InterruptsTheCurrentConversation()
        {
            var dialogue = new DialoguePresenter(new UiScreenStack(), Instant());
            var interrupted = 0;
            dialogue.Open(new FakeConversation("Un"), () => interrupted++);

            dialogue.Open(new FakeConversation("Deux"));

            Assert.That(interrupted, Is.EqualTo(1));
            Assert.That(dialogue.VisibleText, Is.EqualTo("Deux"));
        }

        private static DialogueSettings Instant() => new DialogueSettings { ProgressiveText = false };

        private static DialogueSettings Progressive(float charactersPerSecond = 60f) =>
            new DialogueSettings { ProgressiveText = true, CharactersPerSecond = charactersPerSecond };

        private static DialoguePresenter Open(DialogueSettings settings, params string[] lines) =>
            Open(settings, new FakeConversation(lines));

        private static DialoguePresenter Open(DialogueSettings settings, FakeConversation conversation)
        {
            var dialogue = new DialoguePresenter(new UiScreenStack(), settings);
            dialogue.Open(conversation);
            return dialogue;
        }

        /// <summary>Passer un choix sans répondre, ou refuser, termine la conversation, comme dans le domaine.</summary>
        private sealed class FakeConversation : IConversation
        {
            private readonly string[] _lines;
            private int _index;

            public FakeConversation(params string[] lines)
            {
                _lines = lines;
            }

            public int ChoiceLine { get; set; } = -1;

            public bool ChoiceOnLastLine
            {
                set => ChoiceLine = value ? _lines.Length - 1 : -1;
            }

            public int Accepted { get; private set; }

            public int Refused { get; private set; }

            public string Speaker => "Damien";

            public string? CurrentText => _index < _lines.Length ? _lines[_index] : null;

            public bool HasChoice => _index == ChoiceLine;

            public void Advance() => _index = HasChoice ? _lines.Length : _index + 1;

            public void Accept()
            {
                Accepted++;
                _index++;
            }

            public void Refuse()
            {
                Refused++;
                _index = _lines.Length;
            }
        }
    }
}
