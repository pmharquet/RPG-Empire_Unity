#nullable enable

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Save;
using RpgEmpire.Runtime.Interaction;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    public sealed class HerbPatchesTests
    {
        private static HerbPatches Create() => new HerbPatches(new[]
        {
            new HerbSpot("herbe-1", new MapPosition(1f, 1f)),
            new HerbSpot("herbe-2", new MapPosition(5f, 1f))
        });

        [Test]
        public void Recolte_AjouteUneHerbePuisRepousseApres120Secondes()
        {
            HerbPatches herbs = Create();
            var items = new FakeItemStore();
            Assert.That(herbs.TryHarvest("herbe-1", items), Is.True);
            Assert.That(herbs.TryHarvest("herbe-1", items), Is.False);
            Assert.That(herbs.TryHarvest("inconnue", items), Is.False);
            Assert.That(items.Count("herbe-soin"), Is.EqualTo(1));
            Assert.That(herbs.IsGrown("herbe-2"), Is.True);

            herbs.Tick(119f);
            Assert.That(herbs.IsGrown("herbe-1"), Is.False);
            herbs.Tick(1f);
            Assert.That(herbs.IsGrown("herbe-1"), Is.True);
        }

        [Test]
        public void Sauvegarde_ConserveLaRepousse()
        {
            HerbPatches source = Create();
            source.TryHarvest("herbe-1", new FakeItemStore());
            source.Tick(100f);
            List<SaveHerb> state = source.Capture();
            Assert.That(state.Single().HerbId, Is.EqualTo("herbe-1"));
            Assert.That(state.Single().RemainingSeconds, Is.EqualTo(20f));

            HerbPatches restored = Create();
            restored.TryHarvest("herbe-2", new FakeItemStore());
            restored.Restore(state);
            Assert.That(restored.IsGrown("herbe-2"), Is.True);
            restored.Tick(19f);
            Assert.That(restored.IsGrown("herbe-1"), Is.False);
            restored.Tick(1f);
            Assert.That(restored.IsGrown("herbe-1"), Is.True);
        }

        [Test]
        public void Restore_TolereDesDonneesInvalides()
        {
            HerbPatches herbs = Create();
            herbs.Restore(new[]
            {
                new SaveHerb { HerbId = "inconnue", RemainingSeconds = 5f },
                new SaveHerb { HerbId = "herbe-1", RemainingSeconds = 9999f },
                new SaveHerb { HerbId = "herbe-2", RemainingSeconds = double.NaN }
            });
            Assert.That(herbs.Capture().Single().RemainingSeconds, Is.EqualTo(120f));
        }
    }
}
