using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Menus;

namespace RpgEmpire.Tests.EditMode.UiMenus
{
    public sealed class MainMenuPresenterTests
    {
        private GameFlow _flow = null!;
        private FakeGame _game = null!;
        private FakeOverlays _overlays = null!;
        private MainMenuPresenter _menu = null!;

        [SetUp]
        public void SetUp()
        {
            _flow = Flows.InMenu();
            _game = new FakeGame();
            _overlays = new FakeOverlays();
            _menu = new MainMenuPresenter(_flow, _game, _game, _overlays);
            Reopen();
        }

        [Test]
        public void Move_LoopsInBothDirections()
        {
            _menu.Move(-1);
            Assert.That(_menu.SelectedIndex, Is.EqualTo(MainMenuPresenter.Quit));
            _menu.Move(1);
            Assert.That(_menu.SelectedIndex, Is.EqualTo(MainMenuPresenter.NewGame));
        }

        [Test]
        public void WithoutSave_LoadCanBeChosen_AndExplainsWhy()
        {
            _game.Failure = LoadFailure.Missing;
            _menu.Move(1);
            Assert.That(_menu.SelectedIndex, Is.EqualTo(MainMenuPresenter.LoadGame));
            _menu.Confirm();

            Assert.That(_menu.Message, Is.EqualTo(MainMenuPresenter.NoSaveMessage));
            Assert.That(_overlays.Explained, Is.EqualTo(LoadFailure.None));
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
        }

        [Test]
        public void NewGame_AsksForAName_ThenStarts()
        {
            _menu.Confirm();
            Assert.That(_menu.IsEnteringName, Is.True);
            Assert.That(_game.StartedName, Is.Null);

            _menu.SetName("  Aria ");
            _menu.Confirm();
            Assert.That(_game.StartedName, Is.EqualTo("Aria"));
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing));
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase(null)]
        public void EmptyName_IsRefusedWithAMessage_ClearedByTyping(string? name)
        {
            _menu.Confirm();
            _menu.SetName(name);
            _menu.Confirm();
            Assert.That(_menu.Message, Is.EqualTo(MainMenuPresenter.EmptyNameMessage));
            Assert.That(_menu.IsEnteringName, Is.True);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));

            _menu.SetName("A");
            Assert.That(_menu.Message, Is.Empty);
        }

        [Test]
        public void LongName_IsCut()
        {
            _menu.Confirm();
            _menu.SetName(new string('a', 100));
            _menu.Confirm();
            Assert.That(_game.StartedName, Has.Length.EqualTo(MainMenuPresenter.MaxNameLength));
        }

        [Test]
        public void Selection_IsLocked_WhileTypingTheName()
        {
            _menu.Confirm();
            _menu.Move(1);
            _menu.Hover(MainMenuPresenter.Quit);
            Assert.That(_menu.SelectedIndex, Is.EqualTo(MainMenuPresenter.NewGame));
        }

        [Test]
        public void ClickElsewhere_LeavesNameEntry()
        {
            _menu.Confirm();
            _menu.Click(MainMenuPresenter.Quit);
            Assert.That(_menu.IsEnteringName, Is.False);
            Assert.That(_game.QuitCount, Is.EqualTo(1));
        }

        [Test]
        public void Load_StartsTheGame()
        {
            _menu.Move(1);
            _menu.Confirm();
            Assert.That(_game.LoadCount, Is.EqualTo(1));
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Playing));
        }

        [Test]
        public void Load_ThatFellBackToTheBackup_SaysSoFirst()
        {
            _game.LoadedFrom = LoadSource.Backup;
            _menu.Click(MainMenuPresenter.LoadGame);
            Assert.That(_overlays.BackupNoticeCount, Is.EqualTo(1));
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
        }

        [TestCase(LoadFailure.Unavailable)]
        [TestCase(LoadFailure.Damaged)]
        [TestCase(LoadFailure.NewerVersion)]
        public void FailedLoad_StaysInTheMenu_AndIsExplained(LoadFailure failure)
        {
            _game.Failure = failure;
            _menu.Click(MainMenuPresenter.LoadGame);
            Assert.That(_overlays.Explained, Is.EqualTo(failure));
            Assert.That(_menu.Message, Is.Empty);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
        }

        [Test]
        public void Show_ResetsTheMenu()
        {
            _menu.Confirm();
            _menu.SetName("Aria");

            Reopen();
            Assert.That(_menu.IsEnteringName, Is.False);
            Assert.That(_menu.PlayerName, Is.EqualTo(MainMenuPresenter.DefaultName));
        }

        [Test]
        public void Escape_SkipsTheIntro_ThenCancelsNameEntry_ThenPauses()
        {
            GameFlow flow = Flows.AtIntro();
            var intro = new IntroPresenter(flow, new FakePlayback());
            var menu = new MainMenuPresenter(flow, _game, _game, _overlays);
            var pause = new PausePresenter(flow, _game, _game, _overlays);
            using var phases = new PhaseScreens(flow, intro, menu, pause);

            PressEscape(flow);
            Assert.That(flow.Phase, Is.EqualTo(GamePhase.MainMenu));

            menu.Confirm();
            PressEscape(flow);
            Assert.That(menu.IsEnteringName, Is.False);
            Assert.That(flow.Phase, Is.EqualTo(GamePhase.MainMenu));

            flow.StartPlaying();
            PressEscape(flow);
            Assert.That(flow.Phase, Is.EqualTo(GamePhase.Paused));
            Assert.That(pause.IsOpen, Is.True);

            PressEscape(flow);
            Assert.That(flow.Phase, Is.EqualTo(GamePhase.Playing));
            Assert.That(flow.Screens.Current, Is.Null);
        }

        [Test]
        public void Options_OpenAboveTheMenu_OnceAvailable()
        {
            _overlays.CanOpenOptions = true;
            Reopen();

            _menu.Click(MainMenuPresenter.Options);

            Assert.That(_overlays.OptionsCount, Is.EqualTo(1));
            Assert.That(_menu.IsOpen, Is.True);
        }

        [Test]
        public void TypingAName_LeavesTheMenuAlone()
        {
            _menu.Handle(UiAction.Submit);
            foreach (UiAction action in new[] { UiAction.Up, UiAction.Use, UiAction.Inventory, UiAction.Interact })
            {
                Assert.That(_menu.Handle(action), Is.True);
            }

            Assert.That(_menu.IsEnteringName, Is.True);
            Assert.That(_menu.SelectedIndex, Is.EqualTo(MainMenuPresenter.NewGame));
            Assert.That(_game.StartedName, Is.Null);
        }

        private static void PressEscape(GameFlow flow)
        {
            flow.Screens.EndFrame();
            flow.HandleEscape();
        }

        private void Reopen()
        {
            _menu.Close();
            _flow.Screens.Open(_menu);
        }
    }
}
