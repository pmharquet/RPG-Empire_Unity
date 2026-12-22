using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Lighting;

namespace RpgEmpire.Tests.EditMode.Lighting
{
    public sealed class LightBudgetTests
    {
        private const float Day = 0f;
        private const float Night = 1f;

        [Test]
        public void SnapRetientLesPlusProches()
        {
            var budget = new LightBudget(Row(10), 3, 1);
            budget.Snap(0f, 0f, Night);
            Assert.That(ActiveIndices(budget), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(Slots(budget).All(s => s.Fade == 1f));
            Assert.That(ShadowCount(budget), Is.EqualTo(1));
        }

        [Test]
        public void LaDistanceTientCompteDeLaHauteurALEcran()
        {
            var kind = Kind(LightActivation.Always);
            var lights = new[]
            {
                new PointLightDefinition("haute", kind, 0f, 0f, 10f),
                new PointLightDefinition("visee", kind, 0f, 7f, 3f),
                new PointLightDefinition("au-sol", kind, 0f, 0f, 0f),
            };
            var budget = new LightBudget(lights, 2, 0);
            budget.Snap(0f, 10f, Day);
            Assert.That(ActiveIndices(budget), Is.EqualTo(new[] { 0, 1 }));
        }

        [Test]
        public void LesSourcesNocturnesSontIgnoreesLeJour()
        {
            var lights = new[]
            {
                new PointLightDefinition("fenetre", Kind(LightActivation.Night), 0f, 0f, 0f),
                new PointLightDefinition("forge", Kind(LightActivation.Always), 5f, 0f, 0f),
            };
            var budget = new LightBudget(lights, 2, 0);
            budget.Snap(0f, 0f, Day);
            Assert.That(ActiveIndices(budget), Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void UneNouvelleSourceApparaitEnFondu()
        {
            var budget = new LightBudget(Row(1), 1, 1, fadeSeconds: 1f);
            budget.Tick(0f, 0f, Night, 0.1f);
            Assert.That(budget.GetSlot(0).Fade, Is.EqualTo(0f));
            budget.Tick(0f, 0f, Night, 0.25f);
            Assert.That(budget.GetSlot(0).Fade, Is.EqualTo(0.25f).Within(0.001f));
            budget.Tick(0f, 0f, Night, 5f);
            Assert.That(budget.GetSlot(0).Fade, Is.EqualTo(1f));
        }

        [Test]
        public void NeChangePasPourUnFaibleEcart()
        {
            var budget = new LightBudget(Row(2, spacing: 10f), 1, 0, keepMargin: 1.5f);
            budget.Snap(0f, 0f, Night);
            for (var i = 0; i < 50; i++)
            {
                budget.Tick(5.5f, 0f, Night, 0.1f);
            }

            Assert.That(budget.GetSlot(0).LightIndex, Is.EqualTo(0));
            for (var i = 0; i < 50; i++)
            {
                budget.Tick(6f, 0f, Night, 0.1f);
            }

            Assert.That(budget.GetSlot(0).LightIndex, Is.EqualTo(1));
        }

        [Test]
        public void EnMouvementNiSautNiDepassementNiDoublon()
        {
            const float Delta = 1f / 60f;
            const float Fade = 0.5f;
            var budget = new LightBudget(Row(100, spacing: 1.3f), 8, 2, fadeSeconds: Fade);
            budget.Snap(0f, 0f, Night);
            var before = Slots(budget);
            for (var frame = 0; frame < 1200; frame++)
            {
                budget.Tick(frame * 0.1f, 0f, Night, Delta);
                var after = Slots(budget);
                var indices = after.Where(s => !s.IsEmpty).Select(s => s.LightIndex).ToArray();
                Assert.That(indices, Is.Unique);
                Assert.That(ShadowCount(budget), Is.LessThanOrEqualTo(2));
                for (var i = 0; i < after.Length; i++)
                {
                    var changed = after[i].LightIndex != before[i].LightIndex;
                    var fadeFrom = changed ? 0f : before[i].Fade;
                    var shadowFrom = changed ? 0f : before[i].Shadow;
                    Assert.That(Math.Abs(after[i].Fade - fadeFrom), Is.LessThan(Delta / Fade + 0.001f));
                    Assert.That(Math.Abs(after[i].Shadow - shadowFrom), Is.LessThan(Delta / Fade + 0.001f));
                    if (changed)
                    {
                        Assert.That(before[i].Fade, Is.LessThan(Delta / Fade + 0.001f), "source coupée net");
                    }
                }

                before = after;
            }
        }

        [Test]
        public void LOmbreSuitLaSourceLaPlusProche()
        {
            var budget = new LightBudget(Row(3, spacing: 5f), 3, 1, fadeSeconds: 0.5f);
            budget.Snap(0f, 0f, Night);
            for (var i = 0; i < 100; i++)
            {
                budget.Tick(10f, 0f, Night, 0.05f);
            }

            var shadowed = Slots(budget).Where(s => s.Shadow > 0f).ToArray();
            Assert.That(shadowed.Length, Is.EqualTo(1));
            Assert.That(shadowed[0].LightIndex, Is.EqualTo(2));
            Assert.That(shadowed[0].Shadow, Is.EqualTo(1f));
        }

        [Test]
        public void NAllouePasEnRegime()
        {
            var budget = new LightBudget(Row(200), 24, 2);
            budget.Snap(0f, 0f, Night);
            budget.Tick(1f, 0f, Night, 0.016f);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 1000; i++)
            {
                budget.Tick(i * 0.1f, 0f, Night, 0.016f);
            }

            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        }

        [Test]
        public void AccepteUneCarteSansLumiere()
        {
            var budget = new LightBudget(Array.Empty<PointLightDefinition>(), 4, 2);
            budget.Snap(0f, 0f, Night);
            budget.Tick(0f, 0f, Night, 0.1f);
            Assert.That(ActiveIndices(budget), Is.Empty);
        }

        [TestCase(0, 0)]
        [TestCase(2, 3)]
        [TestCase(2, -1)]
        public void RefuseUnBudgetIncoherent(int lights, int shadows) =>
            Assert.Throws<ArgumentOutOfRangeException>(() => new LightBudget(Row(1), lights, shadows));

        private static LightKind Kind(LightActivation activation) =>
            new LightKind("test", "#FFFFFF", 5f, 1f, 0f, 0f, true, activation, 0f, 0f);

        private static PointLightDefinition[] Row(int count, float spacing = 1f)
        {
            var kind = Kind(LightActivation.Always);
            return Enumerable.Range(0, count)
                .Select(i => new PointLightDefinition("l" + i, kind, i * spacing, 0f, 0f))
                .ToArray();
        }

        private static LightSlot[] Slots(LightBudget budget) =>
            Enumerable.Range(0, budget.SlotCount).Select(budget.GetSlot).ToArray();

        private static int[] ActiveIndices(LightBudget budget) =>
            Slots(budget).Where(s => !s.IsEmpty).Select(s => s.LightIndex).OrderBy(i => i).ToArray();

        private static int ShadowCount(LightBudget budget) => Slots(budget).Count(s => s.Shadow > 0f);
    }
}
