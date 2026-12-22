using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Vitesse du texte des dialogues, jouée en temps réel.</summary>
    public sealed class DialoguePaceJourneyTests : JourneyFixture
    {
        protected override bool IsRealTime => true;

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Dialogue_RevealsTextAtItsOwnPace() => Play("dialogue-vitesse", DialoguePace.Run);
    }
}
