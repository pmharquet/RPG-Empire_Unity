using System;
using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.Settings;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Menus;
using RpgEmpire.Runtime.UI.Options;
using RpgEmpire.Tests.EditMode.Settings;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.UiMenus
{
    /// <summary>Toutes les listes de menu sont à la même place : un double-clic y viserait aussi l'écran suivant.</summary>
    public sealed class ClickFilterTests
    {
        private const long DoubleClick = 150;
        private const long Later = 5000;

        private GameFlow _flow = null!;
        private FakeGame _game = null!;
        private MainMenuPresenter _menu = null!;
        private LoadFailurePresenter _failure = null!;
        private OptionsPresenter _options = null!;
        private PausePresenter _pause = null!;
        private PhaseScreens _phases = null!;
        private ClickFilter _filter = null!;

        [SetUp]
        public void SetUp()
        {
            _flow = Flows.InMenu();
            _game = new FakeGame { HasUnsavedProgress = true, HasBackup = true };
            var settings = new FakeSettings();
            _options = new OptionsPresenter(_flow.Screens, new SettingsService(settings, settings));
            _failure = new LoadFailurePresenter(_flow, _game);
            var confirmation = new LeaveConfirmationPresenter(_flow.Screens, _game, _game);
            var overlays = new MenuOverlays(_options, confirmation, _failure);
            _menu = new MainMenuPresenter(_flow, _game, _game, overlays);
            _pause = new PausePresenter(_flow, _game, _game, overlays);
            _phases = new PhaseScreens(_flow, new IntroPresenter(_flow, new FakePlayback()), _menu, _pause);
            _filter = new ClickFilter(_flow.Screens);
        }

        [TearDown]
        public void TearDown() => _phases.Dispose();

        [Test]
        public void DoubleClickOnLoad_DoesNotTakeTheBackup()
        {
            _game.Failure = LoadFailure.Unavailable;
            Click(MainMenuPresenter.LoadGame, Later);
            Click(MainMenuPresenter.LoadGame, Later + DoubleClick);
            Assert.That(_failure.IsOpen, Is.True);
            Assert.That(_game.BackupLoadCount, Is.Zero);

            Click(MainMenuPresenter.LoadGame, Later * 2);
            Assert.That(_game.BackupLoadCount, Is.EqualTo(1), "un clic posé agit");
        }

        [Test]
        public void DoubleClickOnCancel_DoesNotReachTheScreenBelow()
        {
            _game.Failure = LoadFailure.Unavailable;
            Click(MainMenuPresenter.LoadGame, Later);
            int cancel = _failure.Rows.Count - 1;
            Click(cancel, Later * 2);
            Click(cancel, Later * 2 + DoubleClick);

            Assert.That(cancel, Is.EqualTo(MainMenuPresenter.Quit));
            Assert.That(_flow.Screens.Current, Is.SameAs(_menu));
            Assert.That(_game.QuitCount, Is.Zero);
        }

        [Test]
        public void DoubleClickOnNewGame_StillAsksTheName()
        {
            Click(MainMenuPresenter.NewGame, Later);
            Click(MainMenuPresenter.NewGame, Later + DoubleClick);
            Assert.That(_menu.IsEnteringName, Is.True);
            Assert.That(_game.StartedName, Is.Null);

            Click(MainMenuPresenter.NewGame, Later * 2);
            Assert.That(_game.StartedName, Is.EqualTo(MainMenuPresenter.DefaultName));
        }

        /// <summary>La copie de secours serait sinon remplacée par la sauvegarde qui vient d'être faite.</summary>
        [Test]
        public void DoubleClickOnSave_SavesOnce()
        {
            _flow.StartPlaying();
            _flow.Pause();
            Click(PausePresenter.Save, Later);
            Click(PausePresenter.Save, Later + DoubleClick);
            Assert.That(_game.SaveCount, Is.EqualTo(1));
        }

        [Test]
        public void PressStartedBeforeTheScreen_IsLost()
        {
            _filter.Press(Later, Row(0));
            _options.Open();
            Assert.That(_filter.Accepts(), Is.False);

            _filter.Press(Later * 2, Row(0));
            Assert.That(_filter.Accepts(), Is.True);
        }

        [Test]
        public void TheClickThatBringsTheFocusBack_IsLost_ButNotTheNext()
        {
            _filter.Press(Later, Row(MainMenuPresenter.Quit));
            _filter.Discard();
            Assert.That(_filter.Accepts(), Is.False);

            Click(MainMenuPresenter.Quit, Later + DoubleClick);
            Assert.That(_game.QuitCount, Is.EqualTo(1));
        }

        [Test]
        public void AQuickClickOnAnotherRow_Acts()
        {
            Click(MainMenuPresenter.Options, Later);
            _filter.Press(Later + DoubleClick, Row(0));
            Assert.That(_options.IsOpen && _filter.Accepts(), Is.True);
        }

        [Test]
        public void QuickClicksOnAnOption_AllCount()
        {
            _options.Open();
            for (int i = 0; i < 4; i++)
            {
                _filter.Press(Later + i * DoubleClick, Row(0));
                Assert.That(_filter.Accepts(), Is.True);
            }
        }

        private static Vector2 Row(int row) => new Vector2(500f, 381f + 40f * row);

        private void Click(int row, long milliseconds)
        {
            _filter.Press(milliseconds, Row(row));
            if (!_filter.Accepts())
            {
                return;
            }

            switch (_flow.Screens.Current)
            {
                case MainMenuPresenter menu:
                    menu.Click(row);
                    break;
                case LoadFailurePresenter failure:
                    failure.Click(row);
                    break;
                case PausePresenter pause:
                    pause.Click(row);
                    break;
                default:
                    throw new InvalidOperationException($"Écran inattendu : {_flow.Screens.Current}");
            }
        }
    }
}
