using NUnit.Framework;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.UI.Hud;
using RpgEmpire.Tests.EditMode.Adapters;
using RpgEmpire.Tests.EditMode.Session;

namespace RpgEmpire.Tests.EditMode.GameLoop
{
    /// <summary>Le HUD sert à toutes les parties : rien de la précédente ne doit y réapparaître.</summary>
    public sealed class SuccessiveGamesTests
    {
        private const string Potion = "potion";

        [Test]
        public void Notifications_StayInTheGameThatRaisedThem()
        {
            var view = new FakeHudView();
            var notifications = new NotificationPresenter(view);
            using (HudAdapter first = CreateHud(view, notifications))
            {
                first.NotifyLoot(Potion, 1);
                Assert.That(view.Notifications, Has.Count.EqualTo(1));
            }

            // Au menu, le HUD est éteint et n'avance plus : c'est la partie suivante qui vide la file.
            using HudAdapter second = CreateHud(view, notifications);
            second.Refresh();
            notifications.Tick(1f / 60f);
            Assert.That(view.Notifications, Is.Empty);

            second.NotifyLoot(Potion, 1);
            Assert.That(view.Notifications[0], Does.StartWith("+1 "), "quantité de cette partie seulement");
        }

        private static HudAdapter CreateHud(FakeHudView view, NotificationPresenter notifications) =>
            new HudAdapter(
                new PlayerStatusPresenter(view),
                new ZoneBannerPresenter(view),
                notifications,
                SessionFixtures.NewSession());
    }
}
