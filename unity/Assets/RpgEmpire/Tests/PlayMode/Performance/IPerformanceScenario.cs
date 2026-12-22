using System.Collections;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Tests.PlayMode.Performance
{
    /// <summary>Ce que le parcours de mesure attend du jeu.</summary>
    internal interface IPerformanceScenario
    {
        /// <summary>Taille de la carte, en tuiles.</summary>
        float MapWidth { get; }

        float MapHeight { get; }

        /// <summary>Charge le jeu et attend que la carte soit affichée, sans menu par-dessus.</summary>
        IEnumerator Load();

        /// <summary>Appelé en fin d'image, après la caméra du jeu, qu'il remplace.</summary>
        void LookAt(MapPosition center);
    }
}
