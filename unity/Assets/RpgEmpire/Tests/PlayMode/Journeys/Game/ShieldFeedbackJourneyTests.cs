using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Retour visible et sonore du blocage, joué en temps réel. Demande une sortie audio.</summary>
    public sealed class ShieldFeedbackJourneyTests : JourneyFixture
    {
        protected override bool IsRealTime => true;

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator BlockedHit_IsSeenAndHeard() =>
            Play("bouclier-retour", pilot => ShieldAndArmor.Feedback(pilot, new PlayerWitness()));
    }
}
