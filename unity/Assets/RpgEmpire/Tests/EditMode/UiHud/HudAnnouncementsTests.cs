using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Hud;

namespace RpgEmpire.Tests.EditMode.UiHud
{
    public class HudAnnouncementsTests
    {
        private const float LongerThanAnyAnnouncement = 10f;

        private readonly FakeScreen _screen = new FakeScreen();
        private UiScreenStack _screens = null!;
        private FakeHudView _view = null!;
        private ZoneBannerPresenter _zoneBanner = null!;
        private NotificationPresenter _notifications = null!;
        private HudAnnouncements _announcements = null!;

        [SetUp]
        public void SetUp()
        {
            _screens = new UiScreenStack();
            _view = new FakeHudView();
            _zoneBanner = new ZoneBannerPresenter(_view);
            _notifications = new NotificationPresenter(_view);
            _announcements = new HudAnnouncements(_screens, _zoneBanner, _notifications);
        }

        private float[] Opacities => _view.Notifications.Select(n => n.Opacity).ToArray();

        private void Wait(float seconds)
        {
            const float step = 1f / 64f;
            for (float t = 0f; t < seconds; t += step)
            {
                _announcements.Tick(step);
            }
        }

        [Test]
        public void QuestsAcceptedAtTheBoard_AreAnnouncedOnceItIsClosed()
        {
            _screens.Open(_screen);
            _notifications.NotifyQuest(QuestNotice.Accepted, "Chasse aux lapins cornus");
            _notifications.NotifyQuest(QuestNotice.Accepted, "Herbes de soin");
            Wait(LongerThanAnyAnnouncement);
            Assert.That(Opacities, Is.EqualTo(new[] { 0f, 0f }));

            _screens.Close(_screen);
            Wait(1f);
            Assert.That(Opacities, Is.EqualTo(new[] { 1f, 1f }));

            Wait(NotificationPresenter.Duration);
            Assert.That(Opacities, Is.Empty);
        }

        [Test]
        public void AnnouncementsHiddenByThePause_ResumeWhereTheyWere()
        {
            _zoneBanner.SetZone("Port");
            _notifications.NotifyLoot("Potion", 1);
            Wait(1f);

            _screens.Open(_screen);
            Wait(LongerThanAnyAnnouncement);
            _screens.Close(_screen);
            Wait(1f);
            Assert.That(_view.ZoneOpacity, Is.EqualTo(1f));
            Assert.That(Opacities, Is.EqualTo(new[] { 1f }));

            Wait(ZoneBannerPresenter.Duration - 2f);
            Assert.That(_view.ZoneOpacity, Is.Zero);
            Assert.That(Opacities, Is.EqualTo(new[] { 1f }));
        }

        private sealed class FakeScreen : IUiScreen
        {
            public bool BlocksGameplay => true;

            public void OnOpened()
            {
            }

            public void OnClosed()
            {
            }

            public bool Handle(UiAction action) => false;
        }
    }
}
