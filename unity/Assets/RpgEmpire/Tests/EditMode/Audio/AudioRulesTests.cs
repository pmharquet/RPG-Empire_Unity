using NUnit.Framework;
using RpgEmpire.Runtime.Audio;

namespace RpgEmpire.Tests.EditMode.Audio
{
    public class AudioRulesTests
    {
        [TestCase(0f, 0f)]
        [TestCase(0.5f, 0.25f)]
        [TestCase(1f, 1f)]
        [TestCase(2f, 1f)]
        [TestCase(-1f, 0f)]
        public void LeReglageSuitUneLoiQuadratiqueBornee(float slider, float expected)
        {
            Assert.That(AudioRules.SliderGain(slider), Is.EqualTo(expected).Within(1e-6f));
        }

        [TestCase(0f, 1f)]
        [TestCase(2f, 1f)]
        [TestCase(5f, 0.25f)]
        [TestCase(8f, 0f)]
        [TestCase(20f, 0f)]
        public void LAttenuationVaDePleinVolumeAuSilence(float distance, float expected)
        {
            Assert.That(AudioRules.Attenuation(distance, 0f, 2f, 8f), Is.EqualTo(expected).Within(1e-5f));
            Assert.That(AudioRules.Attenuation(0f, -distance, 2f, 8f), Is.EqualTo(expected).Within(1e-5f));
        }

        [Test]
        public void SansPorteeLeSonNEstPasAttenue()
        {
            Assert.That(AudioRules.Attenuation(100f, 100f, 0f, 0f), Is.EqualTo(1f));
        }

        [Test]
        public void LaStereoEstSymetriqueEtBornee()
        {
            Assert.That(AudioRules.Pan(0f), Is.Zero);
            Assert.That(AudioRules.Pan(4f), Is.GreaterThan(0f));
            Assert.That(AudioRules.Pan(-4f), Is.EqualTo(-AudioRules.Pan(4f)));
            Assert.That(AudioRules.Pan(500f), Is.EqualTo(0.6f).Within(1e-6f));
        }

        [Test]
        public void UneVarianteNeSeRepetePasImmediatement([Values(2, 3, 5)] int count)
        {
            var random = new FakeRandom(0.0, 0.3, 0.5, 0.7, 0.99);
            int previous = -1;
            for (int i = 0; i < 50; i++)
            {
                int pick = AudioRules.PickVariation(count, previous, random);
                Assert.That(pick, Is.InRange(0, count - 1));
                Assert.That(pick, Is.Not.EqualTo(previous));
                previous = pick;
            }
        }

        [Test]
        public void UneVarianteUniqueNeTirePas()
        {
            var random = new FakeRandom(0.5);
            Assert.That(AudioRules.PickVariation(1, 0, random), Is.Zero);
            Assert.That(random.Draws, Is.Zero);
        }

        [Test]
        public void LaHauteurResteDansSesBornes()
        {
            Assert.That(AudioRules.Range(0.9f, 1.1f, new FakeRandom(0.0)), Is.EqualTo(0.9f).Within(1e-6f));
            Assert.That(AudioRules.Range(0.9f, 1.1f, new FakeRandom(0.5)), Is.EqualTo(1f).Within(1e-6f));
            Assert.That(AudioRules.Range(1f, 1f, new FakeRandom(0.5)), Is.EqualTo(1f));
        }
    }
}
