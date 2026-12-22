using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Chaque son part au bon moment, une seule fois et au bon volume, dans une vraie partie.</summary>
    public sealed class SoundJourneyTests : JourneyFixture
    {
        protected override bool IsRealTime => true;

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator EverySound_StartsOnceAtTheRightTimeAndVolume() =>
            Play("sons", pilot => EverySound.Run(pilot, new SceneSounds()));
    }
}
