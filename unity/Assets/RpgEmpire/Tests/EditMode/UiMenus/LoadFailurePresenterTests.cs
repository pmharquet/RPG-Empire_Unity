using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Menus;

namespace RpgEmpire.Tests.EditMode.UiMenus
{
    public sealed class LoadFailurePresenterTests
    {
        private const string Retry = LoadFailurePresenter.RetryLabel;
        private const string Backup = LoadFailurePresenter.BackupLabel;
        private const string Cancel = LoadFailurePresenter.CancelLabel;

        private GameFlow _flow = null!;
        private FakeGame _game = null!;
        private LoadFailurePresenter _screen = null!;

        [SetUp]
        public void SetUp()
        {
            _flow = Flows.InMenu();
            _game = new FakeGame { Failure = LoadFailure.Unavailable, HasBackup = true };
            _screen = new LoadFailurePresenter(_flow, _game);
        }

        [TestCase(LoadFailure.Unavailable, true, new[] { Retry, Backup, Cancel })]
        [TestCase(LoadFailure.Unavailable, false, new[] { Retry, Cancel })]
        [TestCase(LoadFailure.NewerVersion, true, new[] { Backup, Cancel })]
        [TestCase(LoadFailure.NewerVersion, false, new[] { Cancel })]
        [TestCase(LoadFailure.Damaged, true, new[] { Cancel })]
        public void Choices_DependOnTheCause(LoadFailure failure, bool hasBackup, string[] expected)
        {
            _game.HasBackup = hasBackup;
            _screen.Explain(failure);

            Assert.That(_screen.Rows.Select(row => row.Label), Is.EqualTo(expected));
            Assert.That(expected[_screen.SelectedIndex], Is.Not.EqualTo(Backup));
            Assert.That(_screen.IsOpen, Is.True);
        }

        [TestCase(LoadFailure.Unavailable, LoadFailurePresenter.BackupReplacesText)]
        [TestCase(LoadFailure.NewerVersion, LoadFailurePresenter.BackupKeepsText)]
        public void TheBackup_ComesWithItsWarning(LoadFailure failure, string warning)
        {
            _screen.Explain(failure);
            Assert.That(_screen.Explanation, Does.EndWith("\n" + warning));

            _game.HasBackup = false;
            _screen.Explain(failure);
            Assert.That(_screen.Explanation, Does.Not.Contain("copie"));
        }

        [Test]
        public void Retry_StartsTheGame_OnceTheFileIsFree()
        {
            _screen.Explain(LoadFailure.Unavailable);
            Press(UiAction.Submit);
            Assert.That(_screen.Message, Is.EqualTo(LoadFailurePresenter.RetryFailedMessage));
            Assert.That(_screen.IsOpen, Is.True);

            _game.Failure = LoadFailure.None;
            Press(UiAction.Submit);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing));
            Assert.That(_screen.IsOpen, Is.False);
            Assert.That(_game.BackupLoadCount, Is.Zero);
        }

        [Test]
        public void Retry_ShowsTheNewCause()
        {
            _screen.Explain(LoadFailure.Unavailable);
            _game.Failure = LoadFailure.Damaged;
            Press(UiAction.Submit);

            Assert.That(_screen.Explanation, Is.EqualTo(LoadFailurePresenter.DamagedText));
            Assert.That(_screen.Rows.Single().Label, Is.EqualTo(Cancel));
            Press(UiAction.Submit);
            Assert.That(_screen.IsOpen, Is.False);
        }

        [Test]
        public void Backup_StartsTheGame()
        {
            _screen.Explain(LoadFailure.Unavailable);
            _screen.Click(1);
            Assert.That(_game.BackupLoadCount, Is.EqualTo(1));
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing));
        }

        [Test]
        public void UnreadableBackup_StaysOnTheScreen()
        {
            _game.BackupFailure = LoadFailure.Unavailable;
            _screen.Explain(LoadFailure.Unavailable);
            _screen.Click(1);

            Assert.That(_screen.Message, Is.EqualTo(LoadFailurePresenter.BackupFailedMessage));
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
            Assert.That(_screen.Rows.Count, Is.EqualTo(3));
        }

        [TestCase(UiAction.Submit)]
        [TestCase(UiAction.Cancel)]
        public void Retry_ThatFallsBackToTheBackup_SaysSoFirst(UiAction key)
        {
            _screen.Explain(LoadFailure.Unavailable);
            _game.Failure = LoadFailure.None;
            _game.LoadedFrom = LoadSource.Backup;
            Press(UiAction.Submit);

            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
            Assert.That(_screen.Explanation, Is.EqualTo(LoadFailurePresenter.BackupLoadedText));
            Assert.That(_screen.Message, Is.Empty);
            Assert.That(_screen.Rows.Single().Label, Is.EqualTo(LoadFailurePresenter.ContinueLabel));

            Press(key);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing));
            Assert.That(_screen.IsOpen, Is.False);
        }

        [Test]
        public void ABackupAskedByThePlayer_StartsAtOnce()
        {
            _screen.Explain(LoadFailure.Unavailable);
            _game.LoadedFrom = LoadSource.Backup;
            _screen.Click(1);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing));
        }

        [Test]
        public void Cancel_StillCloses_AfterABackupNotice()
        {
            _screen.AnnounceBackup();
            Press(UiAction.Submit);

            _screen.Explain(LoadFailure.Unavailable);
            Press(UiAction.Cancel);
            Assert.That(_screen.IsOpen, Is.False);
        }

        [Test]
        public void Explain_ForgetsThePreviousResult()
        {
            _screen.Explain(LoadFailure.Unavailable);
            Press(UiAction.Submit);
            _screen.Close();

            _screen.Explain(LoadFailure.Unavailable);
            Assert.That(_screen.Message, Is.Empty);
        }

        private void Press(UiAction action)
        {
            _flow.Screens.EndFrame();
            _flow.Screens.Handle(action);
        }
    }
}
