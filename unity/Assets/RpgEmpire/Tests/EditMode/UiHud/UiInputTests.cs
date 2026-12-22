using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.UI;
using RpgEmpire.Runtime.UI.Common;

namespace RpgEmpire.Tests.EditMode.UiHud
{
    public sealed class UiInputTests
    {
        private FakePlayerInput _keys = null!;
        private GameFlow _flow = null!;
        private UiScreenStack _screens = null!;
        private List<UiAction> _game = null!;
        private UiInput _input = null!;
        private List<string> _labels = null!;
        private Panel _inventory = null!;

        [SetUp]
        public void SetUp()
        {
            _keys = new FakePlayerInput();
            _screens = new UiScreenStack();
            _flow = new GameFlow(_screens);
            _flow.FinishIntro();
            _flow.StartPlaying();
            _screens.EndFrame();
            _game = new List<UiAction>();
            _inventory = new Panel(_screens, UiAction.Inventory);
            _labels = new List<string>();
            _input = new UiInput(
                _keys, _flow, HandleAction, getLabel => _labels.Add(getLabel(InputButtons.Confirm)));
            Frame();
        }

        [TearDown]
        public void TearDown() => _input.Dispose();

        [Test]
        public void KeyNames_FollowTheLastDevice_AndOnlyChangeWithIt()
        {
            Frame();
            _keys.UsesGamepad = true;
            Frame();
            Frame();
            _keys.UsesGamepad = false;
            Frame();

            Assert.That(_labels, Is.EqualTo(new[] { "clavier", "manette", "clavier" }));
        }

        [Test]
        public void KeyNames_FollowANewGamepad_EvenWithoutTouchingTheKeyboard()
        {
            _keys.UsesGamepad = true;
            Frame();
            _keys.GamepadLabel = "autre manette";
            _keys.LabelsVersion++;
            Frame();
            Frame();

            Assert.That(_labels, Is.EqualTo(new[] { "clavier", "manette", "autre manette" }));
        }

        [Test]
        public void InputsFollowTheOpenScreen()
        {
            Assert.That(_keys.Mode, Is.EqualTo(InputMode.Game));

            _screens.Open(_inventory);
            Assert.That(_keys.Mode, Is.EqualTo(InputMode.Interface), "sans attendre la frame suivante");
            Assert.That(_keys.Toggle, Is.EqualTo(ScreenToggle.Inventory));

            _screens.Close(_inventory);
            Assert.That(_keys.Mode, Is.EqualTo(InputMode.Game));
            Assert.That(_keys.Toggle, Is.EqualTo(ScreenToggle.None));
        }

        [TestCase(InputButtons.Inventory)]
        [TestCase(InputButtons.Back)]
        public void TheKeyThatOpenedAScreenClosesIt_LikeEscape(InputButtons key)
        {
            Frame(InputButtons.Inventory);
            Assert.That(_inventory.IsOpen, Is.True);

            Frame(key);
            Assert.That(_inventory.IsOpen, Is.False);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing), "la même touche n'ouvre pas aussi la pause");
        }

        [Test]
        public void NextTabOnTheGamepad_DoesNotCloseTheInventory()
        {
            Frame(InputButtons.Inventory);
            Frame(InputButtons.NextTab);

            Assert.That(_inventory.IsOpen, Is.True);
            Assert.That(_inventory.Received, Is.EqualTo(new[] { UiAction.NextTab }));
        }

        [Test]
        public void EscapeInGamePauses_AndInputsLeaveTheGame()
        {
            Frame(InputButtons.Back);

            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Paused));
            Assert.That(_keys.Mode, Is.EqualTo(InputMode.Interface));
        }

        [Test]
        public void ClosingByClick_ReturnsInputsToTheGameAtOnce()
        {
            _screens.Open(_inventory);
            _screens.EndFrame();

            _inventory.Close();

            Assert.That(_keys.Mode, Is.EqualTo(InputMode.Game));
            Assert.That(_flow.GameplayInputEnabled, Is.False);
        }

        [Test]
        public void OnlyTheTopScreenReceivesNavigation()
        {
            var above = new Panel(_screens, null);
            _screens.Open(_inventory);
            _screens.Open(above);
            _screens.EndFrame();

            _keys.Press(NavigationDirection.Down);
            _keys.Press(InputButtons.PreviousImage);
            Frame();

            Assert.That(above.Received, Is.EqualTo(new[] { UiAction.Down }), "une action par frame");
            Assert.That(_inventory.Received, Is.Empty);
        }

        [Test]
        public void TextEntryFollowsTheScreen()
        {
            _screens.Open(_inventory);
            _inventory.IsTyping = true;
            Frame();
            Assert.That(_keys.TextEntry, Is.True);

            _inventory.IsTyping = false;
            Frame();
            Assert.That(_keys.TextEntry, Is.False);
        }

        [Test]
        public void ActionsWithoutScreenGoToTheGame()
        {
            Frame(InputButtons.Interact);

            Assert.That(_game, Is.EqualTo(new[] { UiAction.Interact }));
        }

        private void Frame(InputButtons key = InputButtons.None)
        {
            _keys.Press(key);
            _input.Tick();
            _keys.Release();
            _screens.EndFrame();
        }

        private bool HandleAction(UiAction action)
        {
            if (_screens.Handle(action))
            {
                return true;
            }

            _game.Add(action);
            if (action == UiAction.Inventory)
            {
                _screens.Open(_inventory);
            }

            return true;
        }

        private sealed class Panel : UiScreen
        {
            public Panel(UiScreenStack screens, UiAction? toggle)
                : base(screens)
            {
                ToggleAction = toggle;
            }

            public override UiAction? ToggleAction { get; }

            public override bool IsTextEntry => IsTyping;

            public bool IsTyping { get; set; }

            public List<UiAction> Received { get; } = new List<UiAction>();

            protected override bool HandleAction(UiAction action)
            {
                if (action == UiAction.Cancel)
                {
                    return false;
                }

                Received.Add(action);
                return true;
            }
        }
    }
}
