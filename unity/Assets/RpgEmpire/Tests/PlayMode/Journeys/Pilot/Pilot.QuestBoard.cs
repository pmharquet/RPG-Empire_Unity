using System.Collections;
using System.Collections.Generic;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    public sealed partial class Pilot
    {
        public IEnumerator OpenQuestBoard()
        {
            yield return WalkTo("le tableau de quêtes", View.QuestBoard, InteractionReach);
            yield return Tap(PhysicalKey.F);
            yield return WaitForScreen(ScreenKind.QuestBoard, 2f);
        }

        /// <summary>Descend jusqu'à la ligne qui porte exactement ce texte.</summary>
        public IEnumerator SelectQuest(string row)
        {
            for (int i = 0; View.SelectedText != row; i++)
            {
                Check(i <= GameReport.QuestCount, $"« {row} » au tableau");
                yield return Tap(PhysicalKey.S);
            }
        }

        /// <summary>Ajoute à la liste toutes les lignes du tableau ouvert, de haut en bas.</summary>
        public IEnumerator ReadQuestBoard(List<string> rows)
        {
            yield return Tap(PhysicalKey.S);
            while (!rows.Contains(View.SelectedText))
            {
                rows.Add(View.SelectedText);
                yield return Tap(PhysicalKey.S);
            }
        }
    }
}
