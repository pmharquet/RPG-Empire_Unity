using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.World;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.UI.Common;
using RpgEmpire.Runtime.UI.Hud;
using static RpgEmpire.Tests.EditMode.Adapters.TestDefinitions;

namespace RpgEmpire.Tests.EditMode.Adapters
{
    public sealed class HudAdapterTests
    {
        [Test]
        public void Refresh_ShowsHealthWeaponAndZone()
        {
            var game = new TestGame();
            game.Session.Health.TakeDamage(25);
            game.Session.Tick(0.016f);
            game.Hud.Refresh();
            Assert.That(game.HudView.HealthRatio, Is.EqualTo(0.75f));
            Assert.That(game.HudView.Weapon, Is.EqualTo("sw01"));
            Assert.That(game.HudView.Zone, Is.EqualTo("Port"));

            game.Session.Combat.Tick(0.016f, new PlayerInput(selectedSet: 1), TileRect.FromSize(0f, 0f, 1f, 1f));
            game.Hud.Refresh();
            Assert.That(game.HudView.Weapon, Is.EqualTo("bo02"));
        }

        [Test]
        public void QuestSteps_AreAnnounced()
        {
            var game = new TestGame();
            game.Session.Inventory.Add(Pickaxe, 5);

            game.Session.Quests.Accept(8, QuestPlace.Board);
            game.Session.Quests.TurnIn(8, QuestPlace.Board);

            Assert.That(game.HudView.Notifications, Is.EqualTo(new[]
            {
                "Quête acceptée Quête 8", "Quête prête à rendre Quête 8", "Quête rendue Quête 8"
            }));
        }

        [Test]
        public void HarvestedHerb_IsAnnouncedOnce_ButPurchaseIsNot()
        {
            var game = new TestGame { Nearby = TestGame.Target(InteractionKind.Herb, TestGame.HerbSpotId) };
            game.Shop.Buy(Potion);
            Assert.That(game.HudView.Notifications, Is.Empty);

            game.Press(UiAction.Interact, UiAction.Interact);

            Assert.That(game.Session.Inventory.Count(Herb), Is.EqualTo(1));
            Assert.That(game.HudView.Notifications, Is.EqualTo(new[] { "+1 Herbe de soin" }));
        }

        /// <summary>
        /// Les présentateurs durent d'une partie à l'autre. La seconde commence dans la zone où finit la première,
        /// bannière encore visible ou déjà éteinte.
        /// </summary>
        [TestCase(1f)]
        [TestCase(ZoneBannerPresenter.Duration)]
        public void NewGame_StartsWithACleanHud(float firstGameSeconds)
        {
            var view = new FakeHudView();
            var status = new PlayerStatusPresenter(view);
            var zone = new ZoneBannerPresenter(view);
            var notifications = new NotificationPresenter(view);

            GameSession first = new TestGame().Session;
            first.Tick(0.016f);
            var firstHud = new HudAdapter(status, zone, notifications, first);
            firstHud.Refresh();
            first.Quests.Accept(3, QuestPlace.Board);
            zone.Tick(firstGameSeconds);
            Assert.That(view.Zone, Is.EqualTo("Port"));
            Assert.That(view.Notifications, Is.Not.Empty);

            GameSession second = new TestGame().Session;
            second.Tick(0.016f);
            var secondHud = new HudAdapter(status, zone, notifications, second);
            firstHud.Dispose();
            Assert.That(view.ZoneOpacity, Is.Zero);
            Assert.That(view.Notifications, Is.Empty);

            secondHud.Refresh();
            zone.Tick(ZoneBannerPresenter.FadeIn);
            Assert.That(view.Zone, Is.EqualTo("Port"));
            Assert.That(view.ZoneOpacity, Is.EqualTo(1f));
        }

        [Test]
        public void Dispose_StopsAnnouncements()
        {
            var game = new TestGame();

            game.Hud.Dispose();
            game.Session.Quests.Accept(3, QuestPlace.Board);

            Assert.That(game.HudView.Notifications, Is.Empty);
        }
    }
}
