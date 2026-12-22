using NUnit.Framework;
using RpgEmpire.Runtime.UI.Hud;

namespace RpgEmpire.Tests.EditMode.UiHud
{
    public class ZoneBannerPresenterTests
    {
        private FakeHudView _view = null!;
        private ZoneBannerPresenter _banner = null!;

        [SetUp]
        public void SetUp()
        {
            _view = new FakeHudView();
            _banner = new ZoneBannerPresenter(_view);
        }

        private void Stay(string? zone, float seconds)
        {
            const float step = 1f / 64f;
            for (float t = 0f; t < seconds; t += step)
            {
                _banner.SetZone(zone);
                _banner.Tick(step);
            }
        }

        [Test]
        public void BannerFadesInThenOutWithinThreeSeconds()
        {
            _banner.SetZone("Port");
            Assert.That(_view.ZoneOpacity, Is.Zero);

            _banner.Tick(0.125f);
            Assert.That(_view.ZoneOpacity, Is.EqualTo(0.5f).Within(0.001f));

            _banner.Tick(1.375f);
            Assert.That(_view.Zone, Is.EqualTo("Port"));
            Assert.That(_view.ZoneOpacity, Is.EqualTo(1f));

            _banner.Tick(1.25f);
            Assert.That(_view.ZoneOpacity, Is.EqualTo(0.5f).Within(0.001f));

            _banner.Tick(0.25f);
            Assert.That(_view.ZoneOpacity, Is.Zero);
        }

        [Test]
        public void BannerDoesNotComeBackWhileStayingInTheZone()
        {
            Stay("Port", 3.1f);

            for (int i = 0; i < 20; i++)
            {
                Stay("Port", 0.5f);
                Assert.That(_view.ZoneOpacity, Is.Zero);
            }
        }

        [Test]
        public void ReenteringTheZoneShowsTheBannerAgain()
        {
            Stay("Port", 4f);
            Stay(null, 1f);
            Assert.That(_view.ZoneOpacity, Is.Zero);

            Stay("Port", 1f);
            Assert.That(_view.ZoneOpacity, Is.EqualTo(1f));
        }

        [Test]
        public void CrossingTheBorderBackAndForthDoesNotRestartTheBanner()
        {
            Stay("Port", 2f);
            Stay(null, 0.25f);
            Stay("Port", 1f);

            Assert.That(_view.ZoneOpacity, Is.Zero);
        }

        [Test]
        public void AnotherZoneReplacesTheBannerWithoutBlinking()
        {
            Stay("Port", 1f);

            _banner.SetZone("Plaine");
            Assert.That(_view.Zone, Is.EqualTo("Plaine"));
            Assert.That(_view.ZoneOpacity, Is.EqualTo(1f));

            Stay("Plaine", 2.75f);
            Assert.That(_view.ZoneOpacity, Is.GreaterThan(0f));

            Stay("Plaine", 0.5f);
            Assert.That(_view.ZoneOpacity, Is.Zero);
        }
    }
}
