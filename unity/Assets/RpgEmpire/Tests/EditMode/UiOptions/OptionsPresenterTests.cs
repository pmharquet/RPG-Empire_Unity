using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.Settings;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Options;
using RpgEmpire.Tests.EditMode.Settings;

namespace RpgEmpire.Tests.EditMode.UiOptions
{
    public sealed class OptionsPresenterTests
    {
        private const int Master = 0;
        private const int PermanentDay = 3;
        private const int ProgressiveText = 4;
        private const int Display = 5;
        private const int Back = 6;

        private FakeSettings _fake = null!;
        private SettingsService _settings = null!;
        private UiScreenStack _screens = null!;
        private OptionsPresenter _options = null!;

        [SetUp]
        public void SetUp()
        {
            _fake = new FakeSettings();
            _settings = new SettingsService(_fake, _fake);
            _screens = new UiScreenStack();
            _options = new OptionsPresenter(_screens, _settings);
            _options.Open();
        }

        [Test]
        public void Open_ListsOnlyTheSixSettings_AndBack()
        {
            Assert.That(_options.SelectedIndex, Is.EqualTo(Master));
            Assert.That(_options.Rows.Select(row => $"{row.Label}:{row.Detail}"), Is.EqualTo(new[]
            {
                "Volume général:100 %", "Effets:100 %", "Ambiance:100 %", "Jour permanent:Non",
                "Texte progressif:Non", "Affichage:Plein écran", "Retour:"
            }));
        }

        [Test]
        public void Open_ShowsTheDisplayChosenWithAltEnter()
        {
            _options.Close();
            _fake.ActualFullscreen = false;
            _options.Open();

            Assert.That(_options.Rows[Display].Detail, Is.EqualTo("Fenêtré"));
        }

        [Test]
        public void LeftAndRight_ChangeTheVolume_AtOnce_WithinBounds()
        {
            Press(UiAction.Right);
            Assert.That(_settings.Current.MasterVolume, Is.EqualTo(100));

            for (int i = 0; i < 12; i++)
            {
                Press(UiAction.Left);
            }

            Assert.That(_settings.Current.MasterVolume, Is.Zero);
            Assert.That(_fake.Applied.Last().MasterVolume, Is.Zero);
            Assert.That(_options.Rows[Master].Detail, Is.EqualTo("0 %"));
            Assert.That(_settings.Current.EffectsVolume, Is.EqualTo(100));
        }

        [TestCase(37, UiAction.Right, 40)]
        [TestCase(37, UiAction.Left, 30)]
        [TestCase(95, UiAction.Right, 100)]
        [TestCase(5, UiAction.Left, 0)]
        public void OffStepVolume_JoinsTheNextStep(int volume, UiAction action, int expected)
        {
            GameSettings settings = _settings.Current;
            settings.MasterVolume = volume;
            _settings.Change(settings);

            Press(action);
            Assert.That(_settings.Current.MasterVolume, Is.EqualTo(expected));
        }

        [TestCase(UiAction.Left)]
        [TestCase(UiAction.Right)]
        [TestCase(UiAction.Submit)]
        public void Toggles_AnswerToEveryKey(UiAction action)
        {
            Select(PermanentDay);
            Press(action);
            Select(ProgressiveText);
            Press(action);
            Select(Display);
            Press(action);

            Assert.That(_settings.Current.PermanentDay, Is.True);
            Assert.That(_settings.Current.ProgressiveText, Is.True);
            Assert.That(_settings.Current.Fullscreen, Is.False);
            Assert.That(_options.Rows[Display].Detail, Is.EqualTo("Fenêtré"));
        }

        [Test]
        public void Submit_DoesNotChangeAVolume()
        {
            Press(UiAction.Submit);
            Assert.That(_settings.Current, Is.EqualTo(GameSettings.Default));
        }

        [Test]
        public void Mouse_UsesArrowsAndRows()
        {
            _options.Step(Master, -1);
            Assert.That(_settings.Current.MasterVolume, Is.EqualTo(90));

            _options.Click(PermanentDay);
            Assert.That(_settings.Current.PermanentDay, Is.True);
            Assert.That(_options.SelectedIndex, Is.EqualTo(PermanentDay));

            _options.Click(Back);
            Assert.That(_screens.Current, Is.Null);
        }

        [Test]
        public void Cancel_SavesOnce_AndCloses()
        {
            Press(UiAction.Left);
            Assert.That(_fake.SaveCount, Is.Zero);

            Press(UiAction.Cancel);
            Assert.That(_fake.SaveCount, Is.EqualTo(1));
            Assert.That(_fake.Stored.MasterVolume, Is.EqualTo(90));
            Assert.That(_options.IsOpen, Is.False);
        }

        [Test]
        public void ClosingFromElsewhere_StillSaves()
        {
            Press(UiAction.Left);
            _screens.Close(_options);
            Assert.That(_fake.Stored.MasterVolume, Is.EqualTo(90));
        }

        [Test]
        public void FailedSave_WarnsFirst_ThenLetsThePlayerLeave()
        {
            _fake.SaveSucceeds = false;
            Press(UiAction.Left);

            Press(UiAction.Cancel);
            Assert.That(_options.IsOpen, Is.True);
            Assert.That(_options.Message, Is.EqualTo(OptionsPresenter.SaveFailedMessage));

            Press(UiAction.Cancel);
            Assert.That(_options.IsOpen, Is.False);
            Assert.That(_settings.Current.MasterVolume, Is.EqualTo(90));

            _options.Open();
            Assert.That(_options.Message, Is.Empty);
        }

        [Test]
        public void Reopening_StartsAtTheTop()
        {
            Select(Display);
            Press(UiAction.Cancel);
            _options.Open();
            Assert.That(_options.SelectedIndex, Is.EqualTo(Master));
        }

        private void Select(int index)
        {
            while (_options.SelectedIndex != index)
            {
                Press(UiAction.Down);
            }
        }

        private void Press(UiAction action)
        {
            _screens.EndFrame();
            _screens.Handle(action);
        }
    }
}
