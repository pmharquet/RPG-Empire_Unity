using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    public sealed class HerbJourneyTests : JourneyFixture
    {
        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Herbs_GrowBackAfterTwoMinutes() =>
            Play("herbes", pilot => Herbs.Run(pilot, HerbLink.Find()));
    }
}
