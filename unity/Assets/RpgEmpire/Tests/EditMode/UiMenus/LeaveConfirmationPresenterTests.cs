using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Menus;

namespace RpgEmpire.Tests.EditMode.UiMenus
{
    public sealed class LeaveConfirmationPresenterTests
    {
        private const string Question = "Quitter ?";

        private UiScreenStack _screens = null!;
        private FakeGame _game = null!;
        private LeaveConfirmationPresenter _confirmation = null!;
        private int _leaveCount;

        [SetUp]
        public void SetUp()
        {
            _screens = new UiScreenStack();
            _game = new FakeGame { HasUnsavedProgress = true };
            _confirmation = new LeaveConfirmationPresenter(_screens, _game, _game);
            _leaveCount = 0;
        }

        [Test]
        public void SavedProgress_LeavesWithoutAsking()
        {
            _game.HasUnsavedProgress = false;
            Request();
            Assert.That(_leaveCount, Is.EqualTo(1));
            Assert.That(_confirmation.IsOpen, Is.False);
        }

        [Test]
        public void UnsavedProgress_AsksFirst()
        {
            Request();
            Assert.That(_leaveCount, Is.Zero);
            Assert.That(_confirmation.IsOpen, Is.True);
            Assert.That(_confirmation.Question, Is.EqualTo(Question));
            Assert.That(_confirmation.Rows.Select(row => row.Label), Is.EqualTo(new[]
            {
                "Sauvegarder et quitter", "Quitter sans sauvegarder", "Annuler"
            }));
        }

        [Test]
        public void TheKeyThatAsked_DoesNotAnswer()
        {
            Request();
            _screens.Handle(UiAction.Submit);
            Assert.That(_confirmation.IsOpen, Is.True);
            Assert.That(_game.SaveCount, Is.Zero);
        }

        [Test]
        public void SaveAndLeave_SavesThenLeaves()
        {
            Request();
            Press(UiAction.Submit);
            Assert.That(_game.SaveCount, Is.EqualTo(1));
            Assert.That(_leaveCount, Is.EqualTo(1));
            Assert.That(_confirmation.IsOpen, Is.False);
        }

        [Test]
        public void FailedSave_NeverLeaves()
        {
            _game.SaveSucceeds = false;
            Request();
            Press(UiAction.Submit);
            Assert.That(_leaveCount, Is.Zero);
            Assert.That(_confirmation.IsOpen, Is.True);
            Assert.That(_confirmation.Message, Is.EqualTo(LeaveConfirmationPresenter.SaveFailedMessage));
        }

        [Test]
        public void LeaveWithoutSaving_DoesNotSave()
        {
            Request();
            _confirmation.Click(LeaveConfirmationPresenter.LeaveWithoutSaving);
            Assert.That(_game.SaveCount, Is.Zero);
            Assert.That(_leaveCount, Is.EqualTo(1));
        }

        [TestCase(UiAction.Up, UiAction.Submit)]
        [TestCase(UiAction.Down, UiAction.Cancel)]
        public void CancelChoiceOrEscape_StaysInTheGame(UiAction first, UiAction second)
        {
            Request();
            Press(first);
            Press(second);
            Assert.That(_leaveCount, Is.Zero);
            Assert.That(_game.SaveCount, Is.Zero);
            Assert.That(_confirmation.IsOpen, Is.False);
        }

        [Test]
        public void ReopeningAfterAFailure_StartsOver()
        {
            _game.SaveSucceeds = false;
            Request();
            Press(UiAction.Submit);
            Press(UiAction.Down);
            Press(UiAction.Cancel);

            Request();
            Assert.That(_confirmation.Message, Is.Empty);
            Assert.That(_confirmation.SelectedIndex, Is.EqualTo(LeaveConfirmationPresenter.SaveAndLeave));
        }

        private void Request() => _confirmation.Request(Question, () => _leaveCount++);

        private void Press(UiAction action)
        {
            _screens.EndFrame();
            _screens.Handle(action);
        }
    }
}
