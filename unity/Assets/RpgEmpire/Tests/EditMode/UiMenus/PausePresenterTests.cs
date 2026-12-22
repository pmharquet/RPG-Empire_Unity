using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Menus;

namespace RpgEmpire.Tests.EditMode.UiMenus
{
    public sealed class PausePresenterTests
    {
        private GameFlow _flow = null!;
        private FakeGame _game = null!;
        private FakeOverlays _overlays = null!;
        private PausePresenter _pause = null!;

        [SetUp]
        public void SetUp()
        {
            _flow = Flows.Paused();
            _game = new FakeGame();
            _overlays = new FakeOverlays();
            _pause = new PausePresenter(_flow, _game, _game, _overlays);
            _flow.Screens.Open(_pause);
        }

        [Test]
        public void Selection_StartsOnResume_AndFollowsTheScreenInALoop()
        {
            _pause.Close();
            _overlays.CanOpenOptions = true;
            _flow.Screens.Open(_pause);

            Assert.That(
                _pause.Rows.Select(row => row.Label),
                Is.EqualTo(new[] { "Options", "Reprendre", "Sauvegarder", "Quitter", "Retour au menu" }));
            Assert.That(_pause.SelectedIndex, Is.EqualTo(PausePresenter.Resume));

            _pause.Move(-1);
            Assert.That(_pause.SelectedIndex, Is.EqualTo(PausePresenter.Options));
            _pause.Move(-1);
            Assert.That(_pause.SelectedIndex, Is.EqualTo(PausePresenter.BackToMenu));
            _pause.Move(1);
            Assert.That(_pause.SelectedIndex, Is.EqualTo(PausePresenter.Options));
        }

        [Test]
        public void Resume_ReturnsToTheGame()
        {
            _pause.Confirm();
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing));
        }

        // PAU-02 : textes de PauseScreen.java.
        [TestCase(true, "Partie sauvegardée !")]
        [TestCase(false, "Échec de la sauvegarde")]
        public void Save_ReportsTheResult_AndStaysPaused(bool succeeds, string message)
        {
            _game.SaveSucceeds = succeeds;
            _pause.Click(PausePresenter.Save);
            Assert.That(_game.SaveCount, Is.EqualTo(1));
            Assert.That(_pause.Message, Is.EqualTo(message));
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Paused));
        }

        [Test]
        public void BackToMenu_LeavesTheGame()
        {
            _pause.Click(PausePresenter.BackToMenu);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
            Assert.That(_game.QuitCount, Is.Zero);
        }

        [TestCase(PausePresenter.BackToMenu)]
        [TestCase(PausePresenter.Quit)]
        public void Leaving_WaitsForTheConfirmation(int index)
        {
            _overlays.ConfirmsAtOnce = false;

            _pause.Click(index);

            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Paused));
            Assert.That(_game.QuitCount, Is.Zero);
            Assert.That(_overlays.Pending, Is.Not.Null);
        }

        [Test]
        public void Quit_ClosesTheApplication()
        {
            _pause.Click(PausePresenter.Quit);
            Assert.That(_game.QuitCount, Is.EqualTo(1));
        }

        [Test]
        public void Show_ClearsTheMessage_AndTheSelection()
        {
            _pause.Click(PausePresenter.Save);
            _pause.Close();
            _flow.Screens.Open(_pause);
            Assert.That(_pause.Message, Is.Empty);
            Assert.That(_pause.SelectedIndex, Is.EqualTo(PausePresenter.Resume));
        }
    }
}
