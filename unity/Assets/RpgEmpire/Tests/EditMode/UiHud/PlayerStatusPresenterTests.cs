using NUnit.Framework;
using RpgEmpire.Runtime.UI.Hud;

namespace RpgEmpire.Tests.EditMode.UiHud
{
    public class PlayerStatusPresenterTests
    {
        [TestCase(100, 100, 1f)]
        [TestCase(25, 100, 0.25f)]
        [TestCase(-10, 100, 0f)]
        [TestCase(150, 100, 1f)]
        [TestCase(0, 0, 0f)]
        public void HealthIsShownAsABoundedRatio(int current, int max, float expected)
        {
            var view = new FakeHudView();

            new PlayerStatusPresenter(view).SetHealth(current, max);

            Assert.That(view.HealthRatios, Is.EqualTo(new[] { expected }));
        }

        [Test]
        public void ViewIsTouchedOnlyWhenAValueChanges()
        {
            var view = new FakeHudView();
            var presenter = new PlayerStatusPresenter(view);

            for (int i = 0; i < 3; i++)
            {
                presenter.SetHealth(50, 100);
                presenter.SetWeapon("SW01");
            }

            presenter.SetWeapon(null);

            Assert.That(view.HealthRatios.Count, Is.EqualTo(1));
            Assert.That(view.Weapons, Is.EqualTo(new[] { "sw01", "" }));
        }
    }
}
