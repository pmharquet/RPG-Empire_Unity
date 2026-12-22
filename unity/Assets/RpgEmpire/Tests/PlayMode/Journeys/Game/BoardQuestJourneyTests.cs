using System.Collections;
using NUnit.Framework;
using RpgEmpire.Runtime.App;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Quêtes 2 à 8, chacune dans sa partie sauf la 3 et la 7, prises ensemble.</summary>
    public sealed class BoardQuestJourneyTests : JourneyFixture
    {
        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Quest2_IsPlayableToItsReward() =>
            Play("quete-2-herbes", pilot => BoardQuests.GatherHerbs(pilot, HerbLink.Find()));

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Quests3And7_ArePlayableToTheirRewards() => Play("quetes-3-7-lapins", BoardQuests.HuntRabbits);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Quest4_IsPlayableToItsReward() =>
            Play("quete-4-lapins-cornus", pilot => BoardQuests.HuntHornedRabbits(pilot, Receive));

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Quest5_IsPlayableToItsReward() => Play("quete-5-oreilles", BoardQuests.CollectGoblinEars);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Quest6_IsPlayableToItsReward() => Play("quete-6-orcs", BoardQuests.CollectOrcSkins);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Quest8_IsPlayableToItsReward() => Play("quete-8-pioches", BoardQuests.BringPickaxes);

        /// <summary>Montage de la quête 4, seule exception à la règle 3 de <c>docs/parcours.md</c>.</summary>
        private static void Receive(string itemId, int quantity) =>
            Object.FindAnyObjectByType<GameBootstrap>().Session!.Inventory.Add(itemId, quantity);
    }
}
