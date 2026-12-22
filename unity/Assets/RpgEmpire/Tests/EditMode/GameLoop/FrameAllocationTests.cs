using System;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.App.Adapters;
using RpgEmpire.Runtime.Interaction;
using RpgEmpire.Runtime.UI.Hud;
using RpgEmpire.Tests.EditMode.Adapters;
using RpgEmpire.Tests.EditMode.Combat;
using RpgEmpire.Tests.EditMode.Session;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace RpgEmpire.Tests.EditMode.GameLoop
{
    /// <summary>Ce que la boucle appelle à chaque image, hors du joueur et des monstres, ne doit rien allouer.</summary>
    public sealed class FrameAllocationTests
    {
        private const int WarmUpFrames = 1000;

        private HerbPatches _herbs = null!;

        [SetUp]
        public void SetUp()
        {
            _herbs = new HerbPatches(new[]
            {
                new HerbSpot("herbe-1", new MapPosition(10f, 10f)), new HerbSpot("herbe-2", new MapPosition(12f, 10f)),
            });
        }

        [Test]
        public void Interactions()
        {
            var controller = new InteractionController(new InteractionSelector(
                InteractionPlaces.CreateTargets(new[] { TestDefinitions.Duke, TestDefinitions.Merchant }, _herbs)));

            AssertNoAllocation(() => controller.Tick(new MapPosition(10f, 10f), true, false));
        }

        [Test]
        public void HerbRegrowth() => AssertNoAllocation(() => _herbs.Tick(1f / 60f));

        [Test]
        public void Hud()
        {
            // Les vraies armes, dont l'identifiant est en majuscules.
            GameDefinitions data = SessionFixtures.Definitions();
            GameSession session = GameSession.StartNew(
                new GameDefinitions(
                    data.Items, data.Quests, CombatTestData.LoadCatalog(), data.Dialogues, data.Zones,
                    data.ShopItemIds, data.NewGame),
                "Pol",
                SessionFixtures.PlayerId);
            var view = new FakeHudView();
            using var hud = new HudAdapter(
                new PlayerStatusPresenter(view), new ZoneBannerPresenter(view), new NotificationPresenter(view),
                session);

            AssertNoAllocation(hud.Refresh);
        }

        private static void AssertNoAllocation(Action frame)
        {
            for (int i = 0; i < WarmUpFrames; i++)
            {
                frame();
            }

            Assert.That(() => frame(), Is.Not.AllocatingGCMemory());
        }
    }
}
