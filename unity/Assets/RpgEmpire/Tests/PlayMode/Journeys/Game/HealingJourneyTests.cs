using System.Collections;
using NUnit.Framework;
using RpgEmpire.Runtime.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    public sealed class HealingJourneyTests : JourneyFixture
    {
        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator PotionAndMeat_HealWhatTheyPromise() =>
            Play("soins", pilot => Healing.Run(pilot, ReadHealthGauge));

        private static float ReadHealthGauge() =>
            Object.FindAnyObjectByType<GameScreen>().Frame.Q("health-fill").style.width.value.value / 100f;
    }
}
