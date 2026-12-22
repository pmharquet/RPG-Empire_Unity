using System;
using RpgEmpire.Runtime.UI.Quests.Contracts;

namespace RpgEmpire.Runtime.UI.Quests
{
    public static class QuestTexts
    {
        /// <summary>« 3/10 », plafonné à l'objectif ; vide sans objectif chiffré.</summary>
        public static string Progress(QuestEntry quest)
        {
            if (quest.Target <= 0)
            {
                return string.Empty;
            }

            var current = Math.Max(0, Math.Min(quest.Current, quest.Target));
            return $"{current}/{quest.Target}";
        }

        /// <summary>Étape à afficher sous la description, vide tant que rien n'a commencé (BUG-02).</summary>
        public static string Step(QuestEntry quest)
        {
            if (quest.Status == QuestUiStatus.ReadyToTurnIn)
            {
                return "Prête à rendre";
            }

            return quest.Status == QuestUiStatus.Accepted && quest.Current > 0 ? Progress(quest) : string.Empty;
        }

        public static string BoardRow(QuestEntry quest) =>
            quest.Status == QuestUiStatus.ReadyToTurnIn ? $"{quest.Title} (à rendre)" : quest.Title;

        public static string BoardAction(QuestBoardAction action)
        {
            switch (action)
            {
                case QuestBoardAction.None: return string.Empty;
                case QuestBoardAction.Accept: return "APPUYEZ SUR {Confirm} POUR ACCEPTER";
                case QuestBoardAction.TurnIn: return "APPUYEZ SUR {Confirm} POUR RENDRE";
                default: throw new ArgumentOutOfRangeException(nameof(action), action, null);
            }
        }
    }
}
