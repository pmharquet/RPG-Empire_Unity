using NUnit.Framework;
using RpgEmpire.Runtime.Audio;

namespace RpgEmpire.Tests.EditMode.Audio
{
    public class AmbienceVoicesTests
    {
        [Test]
        public void HorsDePorteeAucuneVoixNEstPrise()
        {
            AmbienceVoices voices = Create(2, 0f, 10f);
            voices.Update(100f, 0f);

            Assert.That(voices.EmitterOf(0), Is.EqualTo(AmbienceVoices.None));
            Assert.That(voices.EmitterOf(1), Is.EqualTo(AmbienceVoices.None));
        }

        [Test]
        public void LesEmetteursLesPlusFortsSontServisDAbord()
        {
            AmbienceVoices voices = Create(2, 6f, 1f, 3f);
            voices.Update(0f, 0f);

            Assert.That(voices.EmitterOf(0), Is.EqualTo(1));
            Assert.That(voices.EmitterOf(1), Is.EqualTo(2));
            Assert.That(voices.Gain(0), Is.GreaterThan(voices.Gain(1)));
        }

        [Test]
        public void UnEmetteurGardeSaVoixTantQuIlEstAudible()
        {
            AmbienceVoices voices = Create(1, 0f, 6f);
            voices.Update(0f, 0f);
            voices.Update(5f, 0f);
            Assert.That(voices.EmitterOf(0), Is.EqualTo(0));

            voices.Update(8.5f, 0f);
            Assert.That(voices.EmitterOf(0), Is.EqualTo(1));
        }

        [Test]
        public void LaStereoSuitLeCoteDeLEmetteur()
        {
            AmbienceVoices voices = Create(1, 5f);
            voices.Update(2f, 0f);
            Assert.That(voices.Pan(0), Is.GreaterThan(0f));
            voices.Update(8f, 0f);
            Assert.That(voices.Pan(0), Is.LessThan(0f));
        }

        private static AmbienceVoices Create(int voiceCount, params float[] x) =>
            new AmbienceVoices(x, new float[x.Length], 1f, 8f, voiceCount);
    }
}
