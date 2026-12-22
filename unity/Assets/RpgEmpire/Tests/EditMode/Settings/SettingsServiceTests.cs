using NUnit.Framework;
using RpgEmpire.Runtime.Settings;

namespace RpgEmpire.Tests.EditMode.Settings
{
    public sealed class SettingsServiceTests
    {
        private FakeSettings _fake;
        private SettingsService _service;

        [SetUp]
        public void SetUp()
        {
            var stored = GameSettings.Default;
            stored.PermanentDay = true;
            _fake = new FakeSettings { Stored = stored };
            _service = new SettingsService(_fake, _fake);
        }

        [Test]
        public void StoredSettings_AreAppliedAtStartup()
        {
            Assert.That(_service.Current, Is.EqualTo(_fake.Stored));
            Assert.That(_fake.Applied, Is.EqualTo(new[] { _fake.Stored }));
        }

        [Test]
        public void Change_IsAppliedAtOnce_ButWrittenOnDemand()
        {
            var changed = _service.Current;
            changed.EffectsVolume = 20;
            _service.Change(changed);

            Assert.That(_fake.Applied.Count, Is.EqualTo(2));
            Assert.That(_fake.Applied[1].EffectsVolume, Is.EqualTo(20));
            Assert.That(_fake.SaveCount, Is.Zero);

            Assert.That(_service.TrySave(), Is.True);
            Assert.That(_fake.Stored.EffectsVolume, Is.EqualTo(20));
        }

        [Test]
        public void NothingIsWritten_WhenNothingChanged()
        {
            _service.Change(_service.Current);
            Assert.That(_service.TrySave(), Is.True);
            Assert.That(_fake.SaveCount, Is.Zero);
            Assert.That(_fake.Applied.Count, Is.EqualTo(1));
        }

        [Test]
        public void FailedSave_IsRetriedNextTime()
        {
            var changed = _service.Current;
            changed.MasterVolume = 0;
            _service.Change(changed);
            _fake.SaveSucceeds = false;
            Assert.That(_service.TrySave(), Is.False);

            _fake.SaveSucceeds = true;
            Assert.That(_service.TrySave(), Is.True);
            Assert.That(_fake.Stored.MasterVolume, Is.Zero);
        }

        [Test]
        public void Volumes_AreClamped()
        {
            var settings = new GameSettings { MasterVolume = 250, AmbienceVolume = -3 };
            Assert.That(settings.MasterVolume, Is.EqualTo(100));
            Assert.That(settings.AmbienceVolume, Is.Zero);
        }
    }
}
