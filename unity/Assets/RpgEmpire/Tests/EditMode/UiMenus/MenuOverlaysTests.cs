using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Settings;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Options;
using RpgEmpire.Tests.EditMode.Settings;

namespace RpgEmpire.Tests.EditMode.UiMenus
{
    /// <summary>Menus, options et confirmation assemblés comme dans <see cref="MenusRoot"/>.</summary>
    public sealed class MenuOverlaysTests
    {
        private GameFlow _flow = null!;
        private FakeGame _game = null!;
        private FakeSettings _stored = null!;
        private OptionsPresenter _options = null!;
        private LeaveConfirmationPresenter _confirmation = null!;
        private MainMenuPresenter _menu = null!;
        private PausePresenter _pause = null!;
        private PhaseScreens _phases = null!;

        [SetUp]
        public void SetUp()
        {
            _flow = Flows.InMenu();
            _game = new FakeGame { HasUnsavedProgress = true };
            _stored = new FakeSettings();
            _options = new OptionsPresenter(_flow.Screens, new SettingsService(_stored, _stored));
            _confirmation = new LeaveConfirmationPresenter(_flow.Screens, _game, _game);
            var overlays = new MenuOverlays(_options, _confirmation, new LoadFailurePresenter(_flow, _game));
            _menu = new MainMenuPresenter(_flow, _game, _game, overlays);
            _pause = new PausePresenter(_flow, _game, _game, overlays);
            _phases = new PhaseScreens(_flow, new IntroPresenter(_flow, new FakePlayback()), _menu, _pause);
        }

        [TearDown]
        public void TearDown() => _phases.Dispose();

        [Test]
        public void SubmitTwice_StartsWithTheDefaultName()
        {
            Press(UiAction.Submit);
            Press(UiAction.Submit);
            Assert.That(_game.StartedName, Is.EqualTo("Joueur"));
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing));
        }

        [Test]
        public void OptionsFromTheMainMenu_ReturnToIt()
        {
            _menu.Click(MainMenuPresenter.Options);
            Assert.That(_flow.Screens.Current, Is.SameAs(_options));

            Escape();
            Assert.That(_flow.Screens.Current, Is.SameAs(_menu));
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
        }

        [Test]
        public void OptionsFromThePause_SaveAndReturnToIt()
        {
            Pause();
            _pause.Click(PausePresenter.Options);
            Press(UiAction.Left);

            Escape();
            Assert.That(_stored.SaveCount, Is.EqualTo(1));
            Assert.That(_flow.Screens.Current, Is.SameAs(_pause));
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Paused));
        }

        [Test]
        public void BackToMenu_OnceConfirmed_ShowsTheMainMenu()
        {
            Pause();
            _pause.Click(PausePresenter.BackToMenu);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Paused));
            Assert.That(_confirmation.Question, Is.EqualTo(PausePresenter.BackToMenuQuestion));

            Press(UiAction.Submit);
            Assert.That(_game.SaveCount, Is.EqualTo(1));
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
            Assert.That(_flow.Screens.Current, Is.SameAs(_menu));
            Assert.That(_pause.IsOpen, Is.False);
        }

        [Test]
        public void Quit_Cancelled_ReturnsToThePause()
        {
            Pause();
            _pause.Click(PausePresenter.Quit);
            Assert.That(_confirmation.Question, Is.EqualTo(PausePresenter.QuitQuestion));

            Escape();
            Assert.That(_game.QuitCount, Is.Zero);
            Assert.That(_flow.Screens.Current, Is.SameAs(_pause));
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Paused));
        }

        [Test]
        public void Quit_WithEverythingSaved_IsImmediate()
        {
            _game.HasUnsavedProgress = false;
            Pause();
            _pause.Click(PausePresenter.Quit);
            Assert.That(_game.QuitCount, Is.EqualTo(1));
        }

        private void Pause()
        {
            _flow.StartPlaying();
            Escape();
        }

        private void Escape()
        {
            _flow.Screens.EndFrame();
            _flow.HandleEscape();
        }

        private void Press(UiAction action)
        {
            _flow.Screens.EndFrame();
            _flow.Screens.Handle(action);
        }
    }
}
