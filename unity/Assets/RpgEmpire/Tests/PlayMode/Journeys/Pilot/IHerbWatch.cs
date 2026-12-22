using System.Collections.Generic;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Ce que le joueur voit des herbes et des étiquettes de butin, en lecture seule.</summary>
    public interface IHerbWatch
    {
        IReadOnlyList<PlaceView> Spots { get; }

        /// <summary>Herbe que désigne l'invite F ; vide si l'invite est cachée ou désigne autre chose.</summary>
        string PromptedSpot { get; }

        /// <summary>Textes des étiquettes affichées, de la plus ancienne à la plus récente.</summary>
        IReadOnlyList<string> Labels { get; }

        /// <summary>Vrai si l'herbe est dessinée poussée, faux si elle est dessinée cueillie.</summary>
        bool LooksGrown(string spotId);
    }
}
