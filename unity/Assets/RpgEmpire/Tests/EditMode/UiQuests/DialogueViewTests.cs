using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Runtime.UI.Dialogue.Contracts;
using UnityEditor;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.EditMode.UiQuests
{
    /// <summary>Vraie vue montée sur Dialogue.uxml ; une réplique s'y écrit à dix lettres par seconde.</summary>
    public sealed class DialogueViewTests
    {
        private const string Template = "Assets/RpgEmpire/Content/UI/Dialogue/Dialogue.uxml";

        private KeyHints _hints = null!;
        private DialoguePresenter _dialogue = null!;
        private DialogueView _view = null!;
        private Label _text = null!;

        [SetUp]
        public void SetUp()
        {
            VisualElement root = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Template).CloneTree();
            _text = root.Require<Label>("text");
            _hints = new KeyHints();
            _dialogue = new DialoguePresenter(
                new UiScreenStack(), new DialogueSettings { ProgressiveText = true, CharactersPerSecond = 10f });
            _view = new DialogueView(root, _dialogue, _hints);
        }

        [TearDown]
        public void TearDown() => _view.Dispose();

        /// <summary>
        /// Chercher les touches citées et couper les lignes à chaque lettre créait des dizaines d'objets par image.
        /// Aucune réplique du jeu ne cite de touche. Celle-ci en cite une pour compter les mises en forme, et son nom a
        /// la longueur de « {Use} » : la suite cachée se compte sur la réplique d'origine.
        /// </summary>
        [Test]
        public void WritingALine_FormatsItOnce()
        {
            var labels = 0;
            _hints.Use(_ =>
            {
                labels++;
                return "Échap";
            });
            _dialogue.Open(new Line("Passer ({Use})"));

            for (var i = 0; i < 5; i++)
            {
                _dialogue.Tick(0.1f);
            }

            Assert.That(labels, Is.EqualTo(1));
            Assert.That(
                _text.text, Is.EqualTo("<noparse>Passe</noparse><alpha=#00><noparse>r (Échap)</noparse>"));
        }

        [Test]
        public void ChangingDevice_WhileWriting_KeepsTheRestHidden()
        {
            const string Shown = "<noparse>Bon</noparse><alpha=#00><noparse>jour</noparse>";
            _dialogue.Open(new Line("Bonjour"));
            _dialogue.Tick(0.35f);
            Assert.That(_text.text, Is.EqualTo(Shown));

            _hints.Use(_ => "A");

            Assert.That(_text.text, Is.EqualTo(Shown));
        }

        [Test]
        public void Answers_AppearWithTheLastLetter()
        {
            _hints.Use(button => button.ToString());
            _dialogue.Open(new Line("Oui ?") { HasChoice = true });

            _dialogue.Tick(0.45f);
            Assert.That(_text.text, Is.EqualTo("<noparse>Oui </noparse><alpha=#00><noparse>?</noparse>"));

            _dialogue.Tick(0.1f);
            Assert.That(_text.text, Is.EqualTo(
                "<noparse>Oui ? </noparse>"
                + "<link=\"accept\">[ACCEPT = Oui </link><link=\"refuse\">/ REFUSE = Non]</link>"));
        }

        private sealed class Line : IConversation
        {
            public Line(string text)
            {
                CurrentText = text;
            }

            public string Speaker => "Damien";

            public string? CurrentText { get; }

            public bool HasChoice { get; set; }

            public void Advance()
            {
            }

            public void Accept()
            {
            }

            public void Refuse()
            {
            }
        }
    }
}
