using System.Linq;
using NUnit.Framework;
using RpgEmpire.Runtime.UI.Hud;

namespace RpgEmpire.Tests.EditMode.UiHud
{
    public class NotificationPresenterTests
    {
        private FakeHudView _view = null!;
        private NotificationPresenter _notifications = null!;

        [SetUp]
        public void SetUp()
        {
            _view = new FakeHudView();
            _notifications = new NotificationPresenter(_view);
        }

        private string[] Texts => _view.Notifications.Select(n => n.Text).ToArray();

        [Test]
        public void LootIsShownThenRemoved()
        {
            _notifications.NotifyLoot("Peau de Gobelin", 1);
            _notifications.Tick(1f);

            Assert.That(Texts, Is.EqualTo(new[] { "+1 Peau de Gobelin" }));
            Assert.That(_view.Notifications[0].Opacity, Is.EqualTo(1f));

            _notifications.Tick(NotificationPresenter.Duration);
            Assert.That(Texts, Is.Empty);
        }

        [Test]
        public void SameLootAddsUpAndStaysLonger()
        {
            _notifications.NotifyLoot("Peau d'Orc", 1);
            _notifications.Tick(3f);
            _notifications.NotifyLoot("Peau d'Orc", 2);
            _notifications.Tick(3f);

            Assert.That(Texts, Is.EqualTo(new[] { "+3 Peau d'Orc" }));
        }

        [Test]
        public void EmptyLootIsIgnored()
        {
            _notifications.NotifyLoot("Potion", 0);

            Assert.That(Texts, Is.Empty);
        }

        [TestCase(QuestNotice.Accepted, "Quête acceptée")]
        [TestCase(QuestNotice.ReadyToTurnIn, "Quête prête à rendre")]
        [TestCase(QuestNotice.TurnedIn, "Quête rendue")]
        public void QuestNoticeHasAHeading(QuestNotice notice, string heading)
        {
            _notifications.NotifyQuest(notice, "La Menace Gobeline");

            NotificationData data = _view.Notifications.Single();
            Assert.That(data.Kind, Is.EqualTo(NotificationKind.Quest));
            Assert.That(data.Heading, Is.EqualTo(heading));
            Assert.That(data.Text, Is.EqualTo("La Menace Gobeline"));
        }

        [Test]
        public void ExtraNotificationsWaitForTheirFullDuration()
        {
            for (int i = 1; i <= 5; i++)
            {
                _notifications.NotifyLoot($"Objet {i}", 1);
            }

            _notifications.Tick(1f);
            Assert.That(Texts, Is.EqualTo(new[] { "+1 Objet 1", "+1 Objet 2", "+1 Objet 3", "+1 Objet 4" }));

            _notifications.Tick(2.5f);
            Assert.That(Texts, Is.EqualTo(new[] { "+1 Objet 5" }));

            _notifications.Tick(3f);
            Assert.That(Texts, Is.EqualTo(new[] { "+1 Objet 5" }));
        }
    }
}
