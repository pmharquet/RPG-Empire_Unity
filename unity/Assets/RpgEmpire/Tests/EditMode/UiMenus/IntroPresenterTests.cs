using NUnit.Framework;
using RpgEmpire.Runtime.Flow;
using RpgEmpire.Runtime.UI.Menus;

namespace RpgEmpire.Tests.EditMode.UiMenus
{
    public sealed class IntroPresenterTests
    {
        private GameFlow _flow = null!;
        private FakePlayback _playback = null!;
        private IntroPresenter _intro = null!;

        [SetUp]
        public void SetUp()
        {
            _flow = Flows.AtIntro();
            _playback = new FakePlayback { IsReady = true };
            _intro = new IntroPresenter(_flow, _playback);
            _flow.Screens.Open(_intro);
        }

        [Test]
        public void Sound_StartsOnce_ATenthOfASecondAfterTheVideo()
        {
            _intro.Tick(0f);
            Assert.That(_playback.VideoPlayCount, Is.EqualTo(1));

            _intro.Tick(0.09f);
            Assert.That(_playback.SoundPlayCount, Is.Zero);

            _intro.Tick(0.02f);
            _intro.Tick(0.02f);
            Assert.That(_playback.SoundPlayCount, Is.EqualTo(1));
        }

        [Test]
        public void Intro_LastsAsLongAsTheOriginal()
        {
            _intro.Tick(0f);
            _intro.Tick(5.06f);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Intro));

            _intro.Tick(0.01f);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
            Assert.That(_playback.VideoStopCount, Is.EqualTo(1));
            Assert.That(_playback.SoundStopCount, Is.Zero);
        }

        [Test]
        public void Intro_Ends_EvenWhenALongFrameJumpsOverTheLastImage()
        {
            _intro.Tick(0f);
            _intro.Tick(60f);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
        }

        [Test]
        public void Skip_StopsEverything_OnlyOnce()
        {
            _intro.Tick(0f);
            _intro.Tick(1f);
            _intro.Skip();
            _intro.Skip();
            _intro.Tick(10f);

            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
            Assert.That(_playback.VideoStopCount, Is.EqualTo(1));
            Assert.That(_playback.SoundStopCount, Is.EqualTo(1));
        }

        [Test]
        public void Clock_WaitsForTheVideo_ButNotForever()
        {
            _playback.IsReady = false;
            _intro.Tick(2.9f);
            Assert.That(_playback.VideoPlayCount, Is.Zero);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Intro));

            _intro.Tick(0.2f);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
        }

        [Test]
        public void LoadingTime_IsNotCountedAsPlayback()
        {
            _playback.IsReady = false;
            _intro.Tick(2f);
            _playback.IsReady = true;
            _intro.Tick(0f);
            _intro.Tick(4f);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.Intro));
        }

        [Test]
        public void PlaybackFailure_GoesToTheMenu()
        {
            _intro.Tick(0f);
            _playback.HasFailed = true;
            _intro.Tick(0.01f);
            Assert.That(_flow.Phase, Is.EqualTo(GamePhase.MainMenu));
        }
    }
}
