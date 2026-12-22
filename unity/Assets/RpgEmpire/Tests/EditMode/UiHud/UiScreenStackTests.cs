using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Tests.EditMode.UiHud
{
    public class UiScreenStackTests
    {
        private List<string> _log = null!;
        private UiScreenStack _stack = null!;

        [SetUp]
        public void SetUp()
        {
            _log = new List<string>();
            _stack = new UiScreenStack();
        }

        private FakeScreen Open(string name, bool blocks = true, UiAction? handled = null)
        {
            var screen = new FakeScreen(name, blocks, handled, _log);
            _stack.Open(screen);
            _stack.EndFrame();
            return screen;
        }

        [Test]
        public void WithoutScreenActionsGoToTheGame()
        {
            Assert.That(_stack.Handle(UiAction.Cancel), Is.False);
            Assert.That(_stack.BlocksGameplay, Is.False);
        }

        [Test]
        public void OnlyTheTopScreenReceivesActions()
        {
            Open("bas", handled: UiAction.Submit);
            Open("haut", handled: UiAction.Submit);
            _log.Clear();

            Assert.That(_stack.Handle(UiAction.Submit), Is.True);

            Assert.That(_log, Is.EqualTo(new[] { "haut:Submit" }));
        }

        [Test]
        public void CancelClosesTheTopScreenByDefault()
        {
            FakeScreen bottom = Open("bas");
            Open("haut");

            Assert.That(_stack.Handle(UiAction.Cancel), Is.True);

            Assert.That(_stack.Current, Is.SameAs(bottom));
        }

        [Test]
        public void ScreenCanConsumeCancel()
        {
            FakeScreen screen = Open("menu", handled: UiAction.Cancel);

            _stack.Handle(UiAction.Cancel);

            Assert.That(_stack.IsOpen(screen), Is.True);
        }

        [Test]
        public void UnhandledActionsReachTheGameOnlyIfTheScreenDoesNotBlock()
        {
            Open("info", blocks: false);
            Assert.That(_stack.Handle(UiAction.Interact), Is.False);

            Open("inventaire");
            Assert.That(_stack.Handle(UiAction.Interact), Is.True);
            Assert.That(_stack.BlocksGameplay, Is.True);
        }

        [Test]
        public void ClosingAScreenClosesThoseAboveFirst()
        {
            FakeScreen bottom = Open("bas");
            Open("haut");
            _log.Clear();
            int changes = 0;
            _stack.Changed += () => changes++;

            _stack.Close(bottom);
            _stack.Close(bottom);

            Assert.That(_log, Is.EqualTo(new[] { "haut:fermé", "bas:fermé" }));
            Assert.That(_stack.Current, Is.Null);
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void OpeningTwiceHasNoEffect()
        {
            FakeScreen screen = Open("a");
            _stack.Open(screen);

            Assert.That(_log, Is.EqualTo(new[] { "a:ouvert" }));
        }

        [Test]
        public void AFrameServesOneActionOnly()
        {
            Open("menu", handled: UiAction.Submit);
            _log.Clear();

            Assert.That(_stack.Handle(UiAction.Submit), Is.True);
            Assert.That(_stack.Handle(UiAction.Submit), Is.True);
            Assert.That(_stack.Handle(UiAction.Cancel), Is.True);
            Assert.That(_log, Is.EqualTo(new[] { "menu:Submit" }));

            _stack.EndFrame();
            _stack.Handle(UiAction.Submit);
            Assert.That(_log, Is.EqualTo(new[] { "menu:Submit", "menu:Submit" }));
        }

        [Test]
        public void AnIgnoredActionDoesNotSpendTheFrame()
        {
            Open("menu", handled: UiAction.Submit);
            _log.Clear();

            _stack.Handle(UiAction.Journal);
            _stack.Handle(UiAction.Submit);

            Assert.That(_log, Is.EqualTo(new[] { "menu:Journal", "menu:Submit" }));
        }

        [Test]
        public void TheKeyThatOpensAScreenDoesNotReachIt()
        {
            _stack.Open(new FakeScreen("a", true, UiAction.Interact, _log));

            Assert.That(_stack.Handle(UiAction.Interact), Is.True);

            Assert.That(_log, Is.EqualTo(new[] { "a:ouvert" }));
        }

        [Test]
        public void TheKeyThatClosesAScreenDoesNotReachTheGame()
        {
            FakeScreen screen = Open("a");
            Assert.That(_stack.GameplayInputEnabled, Is.False);

            _stack.Close(screen);
            Assert.That(_stack.BlocksGameplay, Is.False);
            Assert.That(_stack.GameplayInputEnabled, Is.False);
            Assert.That(_stack.Handle(UiAction.Interact), Is.True);

            _stack.EndFrame();
            Assert.That(_stack.GameplayInputEnabled, Is.True);
            Assert.That(_stack.Handle(UiAction.Interact), Is.False);
        }

        private sealed class FakeScreen : IUiScreen
        {
            private readonly string _name;
            private readonly UiAction? _handled;
            private readonly List<string> _log;

            public FakeScreen(string name, bool blocks, UiAction? handled, List<string> log)
            {
                _name = name;
                BlocksGameplay = blocks;
                _handled = handled;
                _log = log;
            }

            public bool BlocksGameplay { get; }

            public void OnOpened() => _log.Add($"{_name}:ouvert");

            public void OnClosed() => _log.Add($"{_name}:fermé");

            public bool Handle(UiAction action)
            {
                _log.Add($"{_name}:{action}");
                return action == _handled;
            }
        }
    }
}
