using System.Collections.Generic;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Ce que le joueur lit des quêtes, en lecture seule. Un texte caché, transparent, coupé ou hors de l'écran est
    /// absent. Les retours à la ligne sont rendus par des espaces.
    /// </summary>
    public interface IQuestWatch
    {
        /// <summary>
        /// Annonces de quête en bas à droite, « titre : quête », de la plus ancienne à la plus récente. Les étiquettes
        /// de butin n'en font pas partie.
        /// </summary>
        IReadOnlyList<string> Notices { get; }

        /// <summary>Lignes du tableau ou du journal ouvert, « -> » compris devant la ligne choisie.</summary>
        IReadOnlyList<string> Rows { get; }

        /// <summary>Textes du détail, de haut en bas ; vide s'il est replié.</summary>
        IReadOnlyList<string> Details { get; }

        /// <summary>Ce que le bas du tableau propose de faire ; vide sans quête choisie.</summary>
        string Action { get; }
    }
}
