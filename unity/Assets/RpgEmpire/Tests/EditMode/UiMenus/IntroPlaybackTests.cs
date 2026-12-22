using NUnit.Framework;
using RpgEmpire.Runtime.UI.Menus;

namespace RpgEmpire.Tests.EditMode.UiMenus
{
    public sealed class IntroPlaybackTests
    {
        [Test]
        public void TheSoundGoesThroughTheAudioService()
        {
            var audio = new FakeAudio();
            var playback = new IntroPlayback(null!, null!, null!, audio);

            playback.PlaySound();
            playback.StopSound();

            Assert.That(audio.Calls, Is.EqualTo(new[] { "Play intro", "Stop intro" }));
        }
    }
}
