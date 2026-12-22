using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Parcours d'une partie ordinaire, du premier lancement à la mort.</summary>
    public sealed class JourneyTests : JourneyFixture
    {
        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Opening_StartsAnUntouchedGame() => Play("1-debut", Opening.Run);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator GoblinQuest_IsPlayableToItsReward() => Play("2-quete", GoblinQuest.Run);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Shop_SellsWeaponsThatHitHarder() => Play("3-boutique", Shopping.Run);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Save_RestoresTheSameGame() => Play("4-sauvegarde", SaveAndLoad.Run);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Death_BringsThePlayerBackToThePort() => Play("5-mort", DeathAndRespawn.Run);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Map_IsCrossedZoneByZone() => Play("6-carte", MapTour.Run);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Npcs_AreAllReachedAndAnswer() => Play("7-habitants", MeetEveryone.Run);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Combo_AcceptsALateSecondClick() => Play("8-combo", JavaRegressions.Combo);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator QuestBoard_SurvivesRunningOutOfQuests() => Play("9-tableau", JavaRegressions.EmptyQuestBoard);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator BlockingScreens_FreezeTheWorld() => Play("10-ecrans", JavaRegressions.BlockingScreens);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Gamepad_IsEnoughToPlay() => Play("11-manette", GamepadOnly.Run);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator FullGame_LeavesNothingBehind() => Play("12-partie-complete", FullGame.Run);
    }
}
