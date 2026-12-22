using System.Collections;
using NUnit.Framework;
using RpgEmpire.Runtime.App;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Un parcours ne laisse rien au test suivant, même arrêté au menu avec le clavier dans le champ du nom.</summary>
    public sealed class JourneyClosingTests : JourneyFixture
    {
        private static bool _hasPlayed;

        [UnityTest, Order(1), Timeout(MaxMilliseconds)]
        public IEnumerator Journey_StopsWhileTheNameIsAsked()
        {
            _hasPlayed = false;
            yield return Play("fermeture", AskName);
            _hasPlayed = true;
        }

        [Test, Order(2)]
        public void NextTest_FindsNoGameOpen()
        {
            Assume.That(_hasPlayed, Is.True, "à lancer avec toute la classe");
            Assert.That(FindAll<GameBootstrap>(), Is.Empty);
            Assert.That(FindAll<UIDocument>(), Is.Empty);
        }

        private static T[] FindAll<T>()
            where T : Object => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        private static IEnumerator AskName(Pilot pilot)
        {
            yield return Opening.ReachMenu(pilot);
            yield return pilot.ChooseOption("Nouvelle Partie");
            yield return pilot.WaitUntil("champ de nom", () => pilot.View.IsEnteringName, 2f);
        }
    }
}
