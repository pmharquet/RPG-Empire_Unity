using NUnit.Framework;
using RpgEmpire.Runtime.Audio;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace RpgEmpire.Tests.EditMode.Audio
{
    public class VoicePoolTests
    {
        [Test]
        public void ALaLimiteLaVoixLaPlusAncienneDeLEvenementEstReprise()
        {
            var pool = new VoicePool(4, 2);
            int other = pool.Acquire(1, 1, 10f);
            pool.Tick(0.1f);
            int first = pool.Acquire(0, 2, 10f);
            pool.Tick(0.1f);
            int second = pool.Acquire(0, 2, 10f);
            pool.Tick(0.1f);

            Assert.That(new[] { other, first, second }, Is.Unique);
            Assert.That(pool.Acquire(0, 2, 10f), Is.EqualTo(first));
            Assert.That(pool.Acquire(0, 2, 10f), Is.EqualTo(second));
        }

        [Test]
        public void ReservePleineLaPlusAncienneDeToutesEstReprise()
        {
            var pool = new VoicePool(2, 3);
            int oldest = pool.Acquire(0, 1, 10f);
            pool.Tick(0.1f);
            pool.Acquire(1, 1, 10f);
            pool.Tick(0.1f);

            Assert.That(pool.Acquire(2, 1, 10f), Is.EqualTo(oldest));
        }

        [Test]
        public void UneVoixSeLibereALaFinDuSon()
        {
            var pool = new VoicePool(1, 1);
            int voice = pool.Acquire(0, 1, 0.5f);
            pool.Tick(0.4f);
            Assert.That(pool.IsActive(voice), Is.True);
            pool.Tick(0.2f);
            Assert.That(pool.IsActive(voice), Is.False);
        }

        [Test]
        public void AbregerUneVoixAvanceSaFinSansJamaisLaRetarder()
        {
            var pool = new VoicePool(2, 2);
            int voice = pool.Acquire(1, 1, 5f);
            Assert.That(pool.IsPlaying(voice, 1), Is.True);
            Assert.That(pool.IsPlaying(voice, 0), Is.False);

            pool.EndWithin(voice, 0.05f);
            pool.EndWithin(voice, 1f);
            pool.Tick(0.03f);
            Assert.That(pool.Remaining(voice), Is.EqualTo(0.02f).Within(1e-5f));

            pool.Tick(0.03f);
            Assert.That(pool.IsActive(voice), Is.False);
            Assert.That(pool.Remaining(voice), Is.Zero);
        }

        [Test]
        public void LeDelaiMinimalEcarteLesDoublonsDeLaMemeFrame()
        {
            var pool = new VoicePool(4, 2);
            Assert.That(pool.CanTrigger(0, 0.04f), Is.True);
            pool.Acquire(0, 3, 1f);

            Assert.That(pool.CanTrigger(0, 0.04f), Is.False);
            Assert.That(pool.CanTrigger(0, 0f), Is.True);
            Assert.That(pool.CanTrigger(1, 0.04f), Is.True);
            pool.Tick(0.05f);
            Assert.That(pool.CanTrigger(0, 0.04f), Is.True);
        }

        [Test]
        public void AucuneAllocationEnRegime()
        {
            var pool = new VoicePool(12, 4);
            var ambience = new AmbienceVoices(new[] { 0f, 5f, 9f }, new[] { 0f, 1f, 2f }, 1f, 8f, 2);
            Exercise(pool, ambience);

            Assert.That(() => Exercise(pool, ambience), Is.Not.AllocatingGCMemory());
        }

        private static void Exercise(VoicePool pool, AmbienceVoices ambience)
        {
            for (int i = 0; i < 200; i++)
            {
                pool.Tick(0.016f);
                if (pool.CanTrigger(i % 4, 0.01f))
                {
                    pool.Acquire(i % 4, 2, 0.3f);
                }

                ambience.Update(i * 0.1f, 0f);
            }
        }
    }
}
