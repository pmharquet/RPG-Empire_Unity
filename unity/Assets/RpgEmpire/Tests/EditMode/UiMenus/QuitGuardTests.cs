using System;
using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Settings;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Options;
using RpgEmpire.Runtime.UI.Quests;
using RpgEmpire.Tests.EditMode.Settings;
using RpgEmpire.Tests.EditMode.UiDevices;
using RpgEmpire.Tests.EditMode.UiQuests;

namespace RpgEmpire.Tests.EditMode.UiMenus
{
    /// <summary>Fermeture par la fenêtre, avec les menus assemblés comme dans <see cref="MenusRoot"/>.</summary>
    public sealed class QuitGuardTests
    {
        private GameFlow _flow = null!;
        private FakeGame _game = null!;
        private FakeSettings _stored = null!;
        private SettingsService _settings = null!;
        private LeaveConfirmationPresenter _confirmation = null!;
        private QuitGuard _guard = null!;
        private MainMenuPresenter _mainMenu = null!;
        private PausePresenter _pause = null!;
        private PhaseScreens _phases = null!;
        private bool _isWindowsClosing;

        [SetUp]
        public void SetUp()
        {
            _isWindowsClosing = false;
            _flow = Flows.InMenu();
            _game = new FakeGame { HasUnsavedProgress = true };
            _stored = new FakeSettings();
            _settings = new SettingsService(_stored, _stored);
            _confirmation = new LeaveConfirmationPresenter(_flow.Screens, _game, _game);
            _guard = CreateGuard(isAttended: true);
            var overlays = new MenuOverlays(
                new OptionsPresenter(_flow.Screens, _settings), _confirmation, new LoadFailurePresenter(_flow, _game));
            _mainMenu = new MainMenuPresenter(_flow, _game, _guard, overlays);
            _pause = new PausePresenter(_flow, _game, _guard, overlays);
            _phases = new PhaseScreens(
                _flow,
                new IntroPresenter(_flow, new FakePlayback()),
                _mainMenu,
                _pause);
        }

        [TearDown]
        public void TearDown() => _phases.Dispose();

        [Test]
        public void UnsavedGame_IsPausedAndTheQuestionAsked()
        {
            _flow.StartPlaying();

            Assert.That(_guard.AllowsQuit(), Is.False);

            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Paused));
            Assert.That(_flow.Screens.Current, Is.SameAs(_confirmation));
            Assert.That(_confirmation.Question, Is.EqualTo(PausePresenter.QuitQuestion));
            Assert.That(_game.QuitCount, Is.Zero);
        }

        [Test]
        public void ASecondRequest_IsNeverRefused()
        {
            _flow.StartPlaying();
            _guard.AllowsQuit();

            Assert.That(_guard.AllowsQuit(), Is.True);
        }

        [Test]
        public void OnceCancelled_TheQuestionIsAskedAgain()
        {
            _flow.StartPlaying();
            _guard.AllowsQuit();
            Press(UiAction.Cancel);
            Assert.That(_flow.Screens.Current, Is.SameAs(_pause));

            Assert.That(_guard.AllowsQuit(), Is.False);
            Assert.That(_confirmation.IsOpen, Is.True);
        }

        [Test]
        public void LeavingWithoutSaving_ClosesTheGame()
        {
            _flow.StartPlaying();
            _guard.AllowsQuit();

            Press(UiAction.Down);
            Press(UiAction.Submit);

            Assert.That(_game.QuitCount, Is.EqualTo(1));
            Assert.That(_game.SaveCount, Is.Zero);
            Assert.That(_guard.AllowsQuit(), Is.True, "la fermeture demandée par le jeu repasse par ici");
        }

        [Test]
        public void TheQuestionOfThePause_CountsAsTheFirstRequest()
        {
            _flow.StartPlaying();
            _flow.Pause();
            _pause.Click(PausePresenter.Quit);
            Assert.That(_confirmation.IsOpen, Is.True);

            Assert.That(_guard.AllowsQuit(), Is.True);
        }

        [Test]
        public void TheQuestionOfTheMenu_IsReplaced()
        {
            _flow.StartPlaying();
            _flow.Pause();
            _pause.Click(PausePresenter.BackToMenu);

            Assert.That(_guard.AllowsQuit(), Is.False);
            Assert.That(_confirmation.Question, Is.EqualTo(PausePresenter.QuitQuestion));

            Press(UiAction.Submit);
            Assert.That(_game.QuitCount, Is.EqualTo(1));
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Paused));
        }

        /// <summary>La pause se pose par-dessus l'écran ouvert : le retour au menu ferme les deux.</summary>
        [TestCase("dialogue")]
        [TestCase("quest-board")]
        [TestCase("quest-journal")]
        [TestCase("slideshow")]
        public void AScreenLeftUnderThePause_IsGoneInTheNextGame(string name)
        {
            _flow.StartPlaying();
            UiScreen screen = OpenInGame(name);
            Assert.That(_flow.Screens.Current, Is.SameAs(screen));

            CancelTheQuit_ThenReturnToMenu();

            // La touche qui a confirmé le retour n'agit pas aussi sur le menu.
            _flow.Screens.Handle(UiAction.Submit);
            Assert.That(_mainMenu.IsEnteringName, Is.False);
            StartNewGame();
            Assert.That(_flow.Screens.Current, Is.Null);
            Assert.That(_flow.WorldAdvances, Is.True);
        }

        [Test]
        public void AScreenOpenedByTheClosedDialogue_IsGoneToo()
        {
            _flow.StartPlaying();
            var quests = new FakeQuests();
            var board = new QuestBoardPresenter(_flow.Screens, quests, quests);
            new DialoguePresenter(_flow.Screens, new DialogueSettings()).Open(new FakeConversation(), board.Open);

            CancelTheQuit_ThenReturnToMenu();

            StartNewGame();
            Assert.That(_flow.Screens.Current, Is.Null);
        }

        [Test]
        public void WithNothingToLose_TheWindowClosesAtOnce()
        {
            Assert.That(_guard.AllowsQuit(), Is.True, "menu principal");

            _flow.StartPlaying();
            _game.HasUnsavedProgress = false;
            Assert.That(_guard.AllowsQuit(), Is.True, "tout est sauvegardé");
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing));
        }

        [Test]
        public void WhenWindowsStops_NothingIsAsked_ButSettingsAreWritten()
        {
            _flow.StartPlaying();
            GameSettings settings = _settings.Current;
            settings.PermanentDay = !settings.PermanentDay;
            _settings.Change(settings);
            _isWindowsClosing = true;

            Assert.That(_guard.AllowsQuit(), Is.True);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing));
            Assert.That(_stored.Stored, Is.EqualTo(settings));
            Assert.That(_game.SaveCount, Is.Zero);
        }

        [Test]
        public void Settings_AreWritten_EvenWhenTheQuitIsRefused()
        {
            _flow.StartPlaying();
            GameSettings settings = _settings.Current;
            settings.PermanentDay = !settings.PermanentDay;
            _settings.Change(settings);

            Assert.That(_guard.AllowsQuit(), Is.False);
            Assert.That(_stored.Stored, Is.EqualTo(settings));
        }

        /// <summary>Alt+Entrée change l'affichage sans passer par les options.</summary>
        [Test]
        public void TheRealDisplay_IsRemembered([Values] bool isFullscreen)
        {
            _stored.ActualFullscreen = isFullscreen;
            _guard.AllowsQuit();
            Assert.That(_stored.Stored.Fullscreen, Is.EqualTo(isFullscreen));
        }

        [Test]
        public void WithoutAPlayer_NothingIsAsked_AndTheDisplayIsNotAChoice()
        {
            QuitGuard guard = CreateGuard(isAttended: false);
            _flow.StartPlaying();
            _stored.ActualFullscreen = !_settings.Current.Fullscreen;

            Assert.That(guard.AllowsQuit(), Is.True);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing));
            Assert.That(_stored.SaveCount, Is.Zero);
        }

        [TestCase(false, false, "jeu.exe", ExpectedResult = true)]
        [TestCase(false, false, "-rpgSmoke", ExpectedResult = false)]
        [TestCase(false, true, "-batchmode", ExpectedResult = false)]
        [TestCase(true, false, "Unity.exe", ExpectedResult = false)]
        public bool APlayerAnswers_OnlyInTheRealGame(bool isEditor, bool isBatchMode, string argument) =>
            QuitGuard.IsAttended(isEditor, isBatchMode, new[] { argument });

        private QuitGuard CreateGuard(bool isAttended) =>
            new QuitGuard(
                _flow, _game, _confirmation, _settings, _game, () => _isWindowsClosing, isAttended);

        private UiScreen OpenInGame(string name)
        {
            var quests = new FakeQuests(FakeQuests.Quest(1));
            switch (name)
            {
                case "dialogue":
                    var dialogue = new DialoguePresenter(_flow.Screens, new DialogueSettings());
                    dialogue.Open(new FakeConversation());
                    return dialogue;
                case "quest-board":
                    var board = new QuestBoardPresenter(_flow.Screens, quests, quests);
                    board.Open();
                    return board;
                case "quest-journal":
                    var journal = new QuestJournalPresenter(_flow.Screens, quests);
                    journal.Open();
                    return journal;
                case "slideshow":
                    var slideshow = new SlideshowPresenter(_flow);
                    slideshow.TryOpen();
                    return slideshow;
                default:
                    throw new ArgumentOutOfRangeException(nameof(name), name, "Écran inconnu.");
            }
        }

        /// <summary>Croix de la fenêtre, « Annuler », « Retour au menu », puis « Quitter sans sauvegarder ».</summary>
        private void CancelTheQuit_ThenReturnToMenu()
        {
            Assert.That(_guard.AllowsQuit(), Is.False);
            Press(UiAction.Cancel);
            Assert.That(_flow.Screens.Current, Is.SameAs(_pause));
            _pause.Click(PausePresenter.BackToMenu);
            Press(UiAction.Down);
            Press(UiAction.Submit);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
            Assert.That(_flow.Screens.Current, Is.SameAs(_mainMenu));
        }

        /// <summary>« Nouvelle Partie », puis le nom proposé.</summary>
        private void StartNewGame()
        {
            Press(UiAction.Submit);
            Press(UiAction.Submit);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing));
        }

        private void Press(UiAction action)
        {
            _flow.Screens.EndFrame();
            _flow.Screens.Handle(action);
        }
    }
}
