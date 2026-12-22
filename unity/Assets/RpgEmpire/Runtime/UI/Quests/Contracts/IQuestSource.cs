using System;
using System.Collections.Generic;

namespace RpgEmpire.Runtime.UI.Quests.Contracts
{
    /// <summary>Lecture de toutes les quêtes du jeu ; chaque écran filtre celles qui le concernent.</summary>
    public interface IQuestSource
    {
        /// <summary>Un état, une progression ou la liste a changé.</summary>
        event Action Changed;

        /// <summary>Toutes les quêtes, dans l'ordre d'affichage.</summary>
        IReadOnlyList<QuestEntry> GetQuests();
    }
}
