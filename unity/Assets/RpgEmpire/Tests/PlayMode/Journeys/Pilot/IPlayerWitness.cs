using System.Collections.Generic;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Ce que l'écran montre du joueur et ce que l'on entend, en lecture seule.</summary>
    public interface IPlayerWitness
    {
        /// <summary>
        /// Temps écoulé, en secondes de jeu. En temps réel, les images n'ont pas toutes la même durée : les compter ne
        /// suffit pas pour tomber sur un instant précis.
        /// </summary>
        float Seconds { get; }

        /// <summary>Animation affichée. Celle d'une attaque porte l'identifiant de l'attaque.</summary>
        string Clip { get; }

        /// <summary>Orientation de l'image affichée.</summary>
        LookDirection Direction { get; }

        /// <summary>Calques dessinés. Les outils en ajoutent pendant une attaque seulement.</summary>
        int DrawnLayers { get; }

        /// <summary>Clips audibles qui ont commencé depuis l'appel précédent. À appeler à chaque image.</summary>
        IReadOnlyList<string> TakeStartedSounds();

        /// <summary>Garde une image de ce qui entoure cette position, à regarder après coup.</summary>
        void Photograph(string name, MapPosition around);

        /// <summary>Joint une mesure au résultat du test, réussi ou non.</summary>
        void Record(string measure);
    }
}
