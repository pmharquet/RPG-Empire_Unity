using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Runtime.Audio
{
    public enum AudioBus
    {
        Effects,
        Ambience
    }

    /// <summary>Contenu de Data/audio.json.</summary>
    public sealed class AudioTable
    {
        public int Version { get; set; }

        public List<AudioEventDefinition> Events { get; set; } = new List<AudioEventDefinition>();

        public List<AmbienceDefinition> Ambiences { get; set; } = new List<AmbienceDefinition>();

        /// <summary>Clips cités par la table mais absents de <paramref name="available"/>, avec les sons concernés.</summary>
        public List<string> MissingClips(ICollection<string> available) =>
            Events.SelectMany(e => e.Clips.Select(clip => (Clip: clip, e.Id)))
                .Where(use => !available.Contains(use.Clip))
                .GroupBy(use => use.Clip, use => use.Id)
                .Select(uses => $"{uses.Key} ({string.Join(", ", uses)})")
                .ToList();
    }

    public sealed class AudioEventDefinition
    {
        public string Id { get; set; } = "";

        /// <summary>Variantes, tirées au hasard sans répétition immédiate.</summary>
        public List<string> Clips { get; set; } = new List<string>();

        public AudioBus Bus { get; set; }

        /// <summary>Niveau mesuré du clip (momentané maximal), écrit par unity/tools/audio/convertir_clips.py.</summary>
        public float LoudnessLufs { get; set; }

        /// <summary>Gain d'équilibrage, 0 à 1, écrit par le même script.</summary>
        public float Volume { get; set; } = 1f;

        public float PitchMin { get; set; } = 1f;

        public float PitchMax { get; set; } = 1f;

        public int MaxVoices { get; set; } = 1;

        /// <summary>Silence de tête à sauter, en secondes.</summary>
        public float StartOffset { get; set; }

        /// <summary>Délai minimal entre deux déclenchements, en secondes.</summary>
        public float MinInterval { get; set; }

        /// <summary>Distance en tuiles jusqu'à laquelle le son est à plein volume.</summary>
        public float Near { get; set; }

        /// <summary>Distance en tuiles où le son devient inaudible ; 0 = son non localisé.</summary>
        public float Far { get; set; }

        /// <summary>Ambiance : pause tirée entre deux lectures. PauseMax à 0 = lecture en boucle.</summary>
        public float PauseMin { get; set; }

        public float PauseMax { get; set; }
    }

    public sealed class AmbienceDefinition
    {
        public string Event { get; set; } = "";

        public List<EmitterPosition> Emitters { get; set; } = new List<EmitterPosition>();
    }

    /// <summary>Position logique en tuiles : x vers la droite, l vers le haut de la carte.</summary>
    public sealed class EmitterPosition
    {
        public float X { get; set; }

        public float L { get; set; }
    }
}
