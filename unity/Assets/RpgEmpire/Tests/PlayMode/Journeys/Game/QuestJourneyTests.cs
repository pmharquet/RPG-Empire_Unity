using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Textes des quêtes, lus à l'écran : tableau, journal et annonces.</summary>
    public sealed class QuestJourneyTests : JourneyFixture
    {
        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator QuestDetails_AreTheTextsOfTheOriginal() =>
            Play("detail-des-quetes", pilot => QuestDetails.Run(pilot, QuestLink.Find()));

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator QuestSteps_AreAnnouncedAndListedInTheJournal() =>
            Play("suivi-des-quetes", pilot => QuestTracking.Follow(pilot, QuestLink.Find()));

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator QuestProgress_ComesBackFromTheSave() =>
            Play("sauvegarde-en-pleine-quete", pilot => QuestTracking.ReloadMidway(pilot, QuestLink.Find()));
    }
}
