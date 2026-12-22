using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>L'intro jusqu'au bout, en temps réel. Demande une sortie audio.</summary>
    public sealed class IntroJourneyTests : JourneyFixture
    {
        private IntroLink? _intro;

        protected override bool IsRealTime => true;

        [TearDown]
        public void ReleaseScreen()
        {
            _intro?.Dispose();
            _intro = null;
        }

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Intro_PlaysToItsEndThenOpensTheMenu() =>
            Play("intro", pilot => Intro.Run(pilot, _intro = new IntroLink()));
    }
}
