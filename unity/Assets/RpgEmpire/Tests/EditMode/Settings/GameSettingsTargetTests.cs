using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Domain.Save;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.Save;
using RpgEmpire.Runtime.Settings;
using RpgEmpire.Runtime.UI.Dialogue;
using RpgEmpire.Tests.EditMode.Adapters;
using RpgEmpire.Tests.EditMode.UiMenus;

namespace RpgEmpire.Tests.EditMode.Settings
{
    public sealed class GameSettingsTargetTests
    {
        private FakeDisplay _display = null!;
        private FakeAudio _audio = null!;
        private GameSettingsTarget _target = null!;

        [SetUp]
        public void SetUp()
        {
            _display = new FakeDisplay { IsFullscreen = true };
            _display.Changes.Clear();
            _audio = new FakeAudio();
            _target = new GameSettingsTarget(_audio, new DialogueSettings(), _display);
        }

        [Test]
        public void PermanentDay_AppliesToEveryGame()
        {
            SettingsService settings = Start(permanentDay: true);
            var clocks = new List<GameClock>();
            GameDefinitions definitions = TestDefinitions.Create();
            string directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            var games = new SavedGameAdapter(
                definitions,
                new SaveRepository(directory, new SaveValidator(definitions.SaveCatalog)),
                new HerbPatches(new[] { new HerbSpot(TestGame.HerbSpotId, default) }),
                TestDefinitions.Map(),
                session =>
                {
                    _target.Bind(session.Clock);
                    clocks.Add(session.Clock);
                },
                _ => { });

            games.StartNewGame("Pol");
            games.StartNewGame("Ana");

            Assert.That(clocks.Distinct().Count(), Is.EqualTo(2));
            Assert.That(clocks.Select(clock => clock.PermanentDay), Is.All.True);

            GameSettings changed = settings.Current;
            changed.PermanentDay = false;
            settings.Change(changed);
            Assert.That(clocks[1].PermanentDay, Is.False);
        }

        [Test]
        public void AnotherSetting_KeepsTheDisplayChosenWithAltEnter()
        {
            SettingsService settings = Start();
            _display.IsFullscreen = false;
            _display.Changes.Clear();

            GameSettings changed = settings.Current;
            changed.MasterVolume = 50;
            settings.Change(changed);

            Assert.That(_audio.MasterVolume, Is.EqualTo(0.5f));
            Assert.That(_display.Changes, Is.Empty);
        }

        [Test]
        public void AfterAltEnter_TheOptionsCanGoBackToFullscreen()
        {
            SettingsService settings = Start();
            _display.IsFullscreen = false;
            _display.Changes.Clear();

            settings.Refresh();
            GameSettings changed = settings.Current;
            Assert.That(changed.Fullscreen, Is.False);
            changed.Fullscreen = true;
            settings.Change(changed);

            Assert.That(_display.Changes, Is.EqualTo(new[] { true }));
        }

        [TestCase(true, new bool[0])]
        [TestCase(false, new[] { false })]
        public void AtStartup_TheDisplayChangesOnlyIfNeeded(bool fullscreen, bool[] expected)
        {
            Start(fullscreen: fullscreen);
            Assert.That(_display.Changes, Is.EqualTo(expected));
        }

        private SettingsService Start(bool permanentDay = false, bool fullscreen = true)
        {
            GameSettings stored = GameSettings.Default;
            stored.PermanentDay = permanentDay;
            stored.Fullscreen = fullscreen;
            return new SettingsService(new FakeSettings { Stored = stored }, _target);
        }

        private sealed class FakeDisplay : IDisplayMode
        {
            private bool _isFullscreen;

            public List<bool> Changes { get; } = new List<bool>();

            public bool IsFullscreen
            {
                get => _isFullscreen;
                set
                {
                    _isFullscreen = value;
                    Changes.Add(value);
                }
            }
        }
    }
}
