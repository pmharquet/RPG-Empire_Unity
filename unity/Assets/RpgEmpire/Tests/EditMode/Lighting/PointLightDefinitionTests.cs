using NUnit.Framework;
using RpgEmpire.Domain.Lighting;

namespace RpgEmpire.Tests.EditMode.Lighting
{
    public sealed class PointLightDefinitionTests
    {
        private static readonly LightKind Night = Kind(LightActivation.Night);

        [Test]
        public void ReprendLesReglagesDuType()
        {
            var light = new PointLightDefinition("a", Night, 1f, 2f, 3f);
            Assert.That(light.Intensity, Is.EqualTo(1.8f));
            Assert.That(light.Forward, Is.EqualTo(1.6f));
            Assert.That(light.ScreenY, Is.EqualTo(5f));
        }

        [Test]
        public void UneSourcePeutRemplacerLesReglagesDuType()
        {
            var light = new PointLightDefinition("a", Night, 1f, 2f, 3f, intensity: 0f, forward: 0.4f);
            Assert.That(light.Intensity, Is.EqualTo(0f));
            Assert.That(light.Forward, Is.EqualTo(0.4f));
        }

        [TestCase(0f)]
        [TestCase(8f)]
        public void UnSolSureleveNeDeplacePasLaLumiereALEcran(float ground)
        {
            var kind = new LightKind("test", "#FFFFFF", 7f, 1.8f, 0f, 0f, false, LightActivation.Night, 1.6f, -0.6f);
            var (x, height, depth) = new PointLightDefinition("a", kind, 1f, 20f, 2.2f).PositionAbove(ground);
            Assert.That(x, Is.EqualTo(1f));
            Assert.That(height, Is.EqualTo(ground + 1.6f).Within(1e-4f));
            Assert.That(height + depth, Is.EqualTo(20f).Within(1e-4f));
        }

        [TestCase(LightActivation.Night, 0f, 0f)]
        [TestCase(LightActivation.Night, 0.4f, 0.4f)]
        [TestCase(LightActivation.Always, 0f, 1f)]
        public void LePoidsSuitLHeure(LightActivation activation, float nightFactor, float expected) =>
            Assert.That(Kind(activation).Weight(nightFactor), Is.EqualTo(expected));

        private static LightKind Kind(LightActivation activation) =>
            new LightKind("test", "#FFFFFF", 7f, 1.8f, 0f, 0f, false, activation, 1.6f, 0f);
    }
}
