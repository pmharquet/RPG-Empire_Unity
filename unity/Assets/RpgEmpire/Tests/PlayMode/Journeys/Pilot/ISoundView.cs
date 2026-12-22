using System.Collections.Generic;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// Ce que le jeu fait entendre, en lecture seule. Lu sur les sources du moteur et non dans le code du son, qui est
    /// ce que le parcours vérifie.
    /// </summary>
    public interface ISoundView
    {
        /// <summary>Temps réel de l'image, en secondes : le son ne suit pas le temps de jeu.</summary>
        float Now { get; }

        /// <summary>Vrai si la scène a une seule oreille, active.</summary>
        bool HasListener { get; }

        /// <summary>Vrai si les trois réglages de volume sont au maximum, comme au premier lancement.</summary>
        bool IsFullVolume { get; }

        /// <summary>Avancée de la vidéo d'intro, en secondes ; négative sans vidéo.</summary>
        float VideoSeconds { get; }

        /// <summary>Toutes les sources de la scène, muettes comprises.</summary>
        IReadOnlyList<SoundSource> Sources { get; }
    }

    public readonly struct SoundSource
    {
        public SoundSource(
            int id, string clip, bool isPlaying, bool loops, float volume, float pitch, float position, float length)
        {
            Id = id;
            Clip = clip;
            IsPlaying = isPlaying;
            Loops = loops;
            Volume = volume;
            Pitch = pitch;
            Position = position;
            Length = length;
        }

        /// <summary>Identifie la source d'une image à l'autre.</summary>
        public int Id { get; }

        /// <summary>Nom du fichier son ; vide si la source n'a encore rien joué.</summary>
        public string Clip { get; }

        /// <summary>Faux si la source est arrêtée ou suspendue.</summary>
        public bool IsPlaying { get; }

        public bool Loops { get; }

        public float Volume { get; }

        public float Pitch { get; }

        /// <summary>Point de lecture dans le fichier, en secondes.</summary>
        public float Position { get; }

        /// <summary>Durée du fichier, en secondes.</summary>
        public float Length { get; }

        public override string ToString() => $"{Clip} (volume {Volume:0.00}, hauteur {Pitch:0.00})";
    }
}
