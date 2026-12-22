using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>La quête du Duc de bout en bout, avec les trois armes. Couvre BUG-02, BUG-03, BUG-07 et BUG-09.</summary>
    public static class GoblinQuest
    {
        private const int QuestId = 1;
        private const int SkinsNeeded = 10;
        private const int Reward = 180;
        private const int MaxDeaths = 3;
        private const int Halberd = 2;
        private const string Skin = "peau-gobelin";
        private const string Coins = "piece-astrale";

        public static IEnumerator Run(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot);
            yield return RefuseEarlyAnswers(pilot);
            yield return AcceptFromDuke(pilot);
            yield return HuntGoblins(pilot);
            yield return TurnIn(pilot);
        }

        public static IEnumerator AcceptFromDuke(Pilot pilot)
        {
            pilot.Note("accepte la quête du Duc");
            if (pilot.View.Screen != ScreenKind.Dialogue)
            {
                yield return pilot.TalkTo(pilot.Npc("duc-michel"));
            }

            yield return pilot.ReadDialogue();
            Pilot.Check(pilot.View.CanAnswer, "le Duc attend une réponse à sa dernière réplique");
            yield return pilot.Tap(PhysicalKey.O);
            yield return pilot.WaitUntil("quête 1 acceptée", () => pilot.View.Quest(QuestId) == QuestStage.Accepted, 1f);
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
        }

        /// <summary>BUG-09 : O n'accepte rien chez un autre PNJ, ni avant la question du Duc.</summary>
        private static IEnumerator RefuseEarlyAnswers(Pilot pilot)
        {
            yield return pilot.TalkTo(pilot.Npc("jean"));
            yield return pilot.Tap(PhysicalKey.O);
            Pilot.CheckEqual(QuestStage.Available, pilot.View.Quest(QuestId), "quête 1 après O chez Jean");
            yield return pilot.ReadDialogue();
            yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);

            yield return pilot.TalkTo(pilot.Npc("duc-michel"));
            yield return pilot.Tap(PhysicalKey.O);
            Pilot.CheckEqual(QuestStage.Available, pilot.View.Quest(QuestId), "quête 1 après O dès la première réplique");
        }

        private static IEnumerator HuntGoblins(Pilot pilot)
        {
            var killsBySet = new Dictionary<int, int> { [1] = 0, [2] = 0, [3] = 0 };
            while (pilot.Count(Skin) < SkinsNeeded)
            {
                Pilot.Check(pilot.Deaths <= MaxDeaths, $"moins de {MaxDeaths + 1} morts pendant la chasse");
                Pilot.CheckEqual(QuestStage.Accepted, pilot.View.Quest(QuestId), $"quête 1 à {pilot.Count(Skin)} peaux");

                // La hallebarde en touche plusieurs ; l'épée et l'arc ont chacun un gobelin isolé.
                int weaponSet = killsBySet.Where(entry => entry.Value == 0).Select(entry => entry.Key)
                    .OrderByDescending(set => set).FirstOrDefault(set => set != Halberd);
                int goblin = weaponSet == 0
                    ? -1
                    : pilot.FindNearest(monster => monster.Type == "goblin" && pilot.IsAlone(monster));
                if (goblin < 0)
                {
                    weaponSet = Halberd;
                    goblin = pilot.FindNearest(monster => monster.Type == "goblin");
                }

                Pilot.Check(goblin >= 0, "il reste des gobelins");
                yield return pilot.WalkTo("un gobelin", pilot.View.Monsters[goblin].Center, 7f);
                int skins = pilot.Count(Skin);
                yield return pilot.Defeat(goblin, weaponSet);
                if (pilot.View.Monsters[goblin].IsAlive)
                {
                    continue;
                }

                killsBySet[weaponSet]++;
                yield return pilot.WaitUntil("peau ramassée", () => pilot.Count(Skin) > skins, 3f);
            }

            Pilot.Check(killsBySet.Values.All(kills => kills > 0), "un gobelin tué avec chaque arme");
            Pilot.CheckEqual(QuestStage.Ready, pilot.View.Quest(QuestId), "quête 1 à 10 peaux");
        }

        /// <summary>Rend la quête 1, déjà prête, au Duc : 10 peaux de moins et la récompense.</summary>
        public static IEnumerator TurnIn(Pilot pilot)
        {
            int coins = pilot.Count(Coins);
            int skins = pilot.Count(Skin);
            yield return pilot.TalkTo(pilot.Npc("duc-michel"));
            yield return pilot.ReadDialogue();
            if (pilot.View.CanAnswer)
            {
                yield return pilot.Tap(PhysicalKey.O);
            }

            yield return pilot.WaitUntil("quête 1 rendue", () => pilot.View.Quest(QuestId) == QuestStage.TurnedIn, 1f);
            Pilot.CheckEqual(coins + Reward, pilot.Count(Coins), "pièces après la récompense");
            Pilot.CheckEqual(skins - SkinsNeeded, pilot.Count(Skin), "peaux après le rendu");
        }
    }
}
