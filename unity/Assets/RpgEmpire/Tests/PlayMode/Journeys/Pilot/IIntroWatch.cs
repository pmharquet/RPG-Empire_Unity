using System.Collections.Generic;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Ce que le joueur voit et entend de l'intro, en lecture seule.</summary>
    public interface IIntroWatch
    {
        /// <summary>Secondes réelles.</summary>
        float Now { get; }

        /// <summary>Image de la vidéo en cours, à partir de 0 ; -1 hors de sa lecture.</summary>
        int Frame { get; }

        /// <summary>Avancée du son de l'intro, en secondes ; 0 s'il ne joue pas.</summary>
        float SoundSeconds { get; }

        /// <summary>
        /// Photographie l'écran et la garde sous ce nom dans <c>TestResults/captures</c>. Rend la luminosité moyenne,
        /// de 0 à 255, de six rangées de six cases, de haut en bas, dans le carré central aussi haut que l'écran.
        /// </summary>
        IReadOnlyList<float> Photograph(string name);
    }
}
