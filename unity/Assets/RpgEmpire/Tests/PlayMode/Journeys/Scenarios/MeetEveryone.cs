using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Chaque habitant est rejoint à pied et répond, du plus proche au plus lointain.</summary>
    public static class MeetEveryone
    {
        private const int NpcCount = 12;

        public static IEnumerator Run(Pilot pilot)
        {
            yield return Opening.StartNewGame(pilot);
            List<PlaceView> remaining = pilot.View.Npcs.ToList();
            Pilot.CheckEqual(NpcCount, remaining.Count, "nombre d'habitants");
            while (remaining.Count > 0)
            {
                PlaceView npc = remaining.OrderBy(place => place.Position.DistanceTo(pilot.View.Player.Position)).First();
                remaining.Remove(npc);
                yield return pilot.TalkTo(npc);
                if (npc.IsMerchant)
                {
                    yield return pilot.CloseWith(PhysicalKey.F);
                    continue;
                }

                Pilot.CheckEqual(npc.DisplayName, pilot.View.Speaker, "interlocuteur");
                yield return pilot.ReadDialogue();
                if (pilot.View.CanAnswer)
                {
                    yield return pilot.Tap(PhysicalKey.N);
                }

                yield return pilot.WaitForScreen(ScreenKind.Playing, 2f);
                Pilot.CheckEqual(QuestStage.Available, pilot.View.Quest(1), "quête 1 refusée");
            }
        }
    }
}
