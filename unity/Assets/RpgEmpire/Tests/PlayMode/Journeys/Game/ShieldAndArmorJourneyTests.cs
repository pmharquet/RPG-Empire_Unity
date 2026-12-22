using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Ce que le bouclier et chaque armure retirent d'un vrai coup de gobelin. Un cas par test, donc une limite de
    /// temps par cas.
    /// </summary>
    public sealed class ShieldAndArmorJourneyTests : JourneyFixture
    {
        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Shield_ReducesOnlyFrontalHits(
            [Values(HitSide.Front, HitSide.Side, HitSide.Back)] HitSide side) =>
            Play($"bouclier-{side}", pilot => ShieldAndArmor.Shield(pilot, new PlayerWitness(), side));

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator IronArmor_ReducesHits() => PlayArmor("armure-fer", 10, 9, 4);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator SteelArmor_ReducesHits() => PlayArmor("armure-acier", 20, 8, 3);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator CarbonArmor_ReducesHits() => PlayArmor("armure-carbone", 30, 7, 3);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator IronShield_BlocksMore_WithAndWithoutArmor() => PlayShield("bouclier-fer", 75, 3, 2);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator CarbonShield_BlocksMost_WithAndWithoutArmor() => PlayShield("bouclier-carbone", 90, 1, 1);

        [UnityTest, Timeout(MaxMilliseconds)]
        public IEnumerator Shield_RisesOnlyWithTheSwordAndBetweenStrikes() =>
            Play("bouclier-leve", pilot => ShieldAndArmor.Raising(pilot, new PlayerWitness()));

        private IEnumerator PlayShield(string shield, int percent, int blocked, int armored) =>
            Play(shield, pilot => ShieldAndArmor.BetterShield(
                pilot, new PlayerWitness(), shield, percent, blocked, armored));

        private IEnumerator PlayArmor(string armor, int percent, int worn, int blocked) =>
            Play(armor, pilot => ShieldAndArmor.Armor(pilot, new PlayerWitness(), armor, percent, worn, blocked));
    }
}
