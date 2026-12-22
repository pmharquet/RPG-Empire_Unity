using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Le tableau d'une partie neuve (TAB-03, TAB-04) : ses sept lignes, puis le détail de chacune, lu à l'écran.
    /// </summary>
    public static class QuestDetails
    {
        private const string Accept = "APPUYEZ SUR ENTRÉE POUR ACCEPTER";

        public static IEnumerator Run(Pilot pilot, IQuestWatch quests)
        {
            yield return Opening.StartNewGame(pilot);
            yield return pilot.OpenQuestBoard();
            IReadOnlyDictionary<string, string> before = GameReport.Capture(pilot.View);
            CheckBoard(quests, null, false);

            // Le détail resté ouvert doit suivre la sélection, dans les deux sens et d'un bout à l'autre.
            QuestSheet first = QuestSheet.Board[0];
            QuestSheet last = QuestSheet.Board[QuestSheet.Board.Count - 1];
            yield return pilot.Tap(PhysicalKey.S);
            CheckBoard(quests, first, false);
            yield return pilot.Tap(PhysicalKey.D);
            CheckBoard(quests, first, true);
            foreach (QuestSheet quest in QuestSheet.Board.Skip(1).Append(first))
            {
                pilot.Note($"détail de « {quest.Title} »");
                yield return pilot.Tap(PhysicalKey.S);
                CheckBoard(quests, quest, true);
            }

            yield return pilot.Tap(PhysicalKey.W);
            CheckBoard(quests, last, true);
            yield return pilot.Tap(PhysicalKey.D);
            CheckBoard(quests, last, false);

            // Comme dans le Java, le tableau rouvre sur la quête choisie.
            yield return pilot.CloseWith(PhysicalKey.F);
            yield return pilot.OpenQuestBoard();
            CheckBoard(quests, last, false);
            yield return pilot.CloseWith(PhysicalKey.F);
            Pilot.CheckEqual(
                string.Empty, GameReport.Compare(before, GameReport.Capture(pilot.View)), "écarts après la lecture");
        }

        private static void CheckBoard(IQuestWatch quests, QuestSheet? selected, bool isDetailed)
        {
            string subject = selected == null ? "sans sélection" : $"sur « {selected.Title} »";
            Pilot.CheckEqual(
                string.Join(
                    " | ", QuestSheet.Board.Select(quest => quest == selected ? $"-> {quest.Title}" : quest.Title)),
                string.Join(" | ", quests.Rows),
                $"lignes du tableau, {subject}");
            Pilot.CheckEqual(selected == null ? string.Empty : Accept, quests.Action, $"action proposée, {subject}");
            Pilot.CheckEqual(
                isDetailed
                    ? $"Description : | {selected!.Description} | Auteur : {selected.Author} "
                        + $"| Récompenses : Astrales: {selected.Reward}"
                    : string.Empty,
                string.Join(" | ", quests.Details),
                $"détail affiché, {subject}");
        }
    }
}
