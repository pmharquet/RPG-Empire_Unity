#nullable enable

using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Interaction;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    public sealed class InteractionSelectorTests
    {
        private static InteractionTarget Target(string id, float x, int priority = 0, System.Func<bool>? available = null) =>
            new InteractionTarget(id, InteractionKind.Npc, new MapPosition(x, 0f), 1.5f, 1f, priority, available);

        private static string? Select(InteractionSelector selector, float x) =>
            selector.Select(new MapPosition(x, 0f))?.Id;

        [Test]
        public void ChoisitLaCibleLaPlusProcheAPortee()
        {
            var selector = new InteractionSelector(new[] { Target("a", 0f), Target("b", 2f) });
            Assert.That(Select(selector, -5f), Is.Null);
            Assert.That(Select(selector, 0.5f), Is.EqualTo("a"));
            Assert.That(Select(selector, 1.8f), Is.EqualTo("b"));
        }

        [Test]
        public void NeClignotePas_EntreDeuxCibles()
        {
            var selector = new InteractionSelector(new[] { Target("a", 0f), Target("b", 2f) });
            Select(selector, 0.9f);
            for (int i = 0; i < 10; i++)
            {
                Assert.That(Select(selector, i % 2 == 0 ? 1.05f : 0.95f), Is.EqualTo("a"));
            }

            Assert.That(Select(selector, 1.2f), Is.EqualTo("b"));
            Assert.That(Select(selector, 0.95f), Is.EqualTo("b"));
        }

        [Test]
        public void NeClignotePas_ALaLimiteDePortee()
        {
            var selector = new InteractionSelector(new[] { Target("a", 0f) });
            Assert.That(Select(selector, 1.55f), Is.Null);
            Assert.That(Select(selector, 1.45f), Is.EqualTo("a"));
            Assert.That(Select(selector, 1.55f), Is.EqualTo("a"));
            Assert.That(Select(selector, 1.65f), Is.Null);
            Assert.That(Select(selector, 1.55f), Is.Null);
        }

        [Test]
        public void LaPrioritePasseAvantLaDistance_MemePourLaCibleCourante()
        {
            var selector = new InteractionSelector(new[] { Target("bas", 0f, -1), Target("haut", 2f) });
            Assert.That(Select(selector, 0f), Is.EqualTo("bas"));
            Assert.That(Select(selector, 0.6f), Is.EqualTo("haut"));
        }

        [Test]
        public void UneCibleIndisponibleEstLacheeAussitot()
        {
            bool available = true;
            var selector = new InteractionSelector(new List<InteractionTarget> { Target("a", 0f, 0, () => available) });
            Assert.That(Select(selector, 0f), Is.EqualTo("a"));
            available = false;
            Assert.That(Select(selector, 0f), Is.Null);
        }
    }
}
