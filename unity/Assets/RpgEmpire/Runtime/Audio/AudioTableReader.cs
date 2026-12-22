using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace RpgEmpire.Runtime.Audio
{
    /// <summary>Lit et valide audio.json : une table incohérente échoue au chargement, pas en jeu.</summary>
    public static class AudioTableReader
    {
        public const int SupportedVersion = 1;

        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error
        };

        public static AudioTable Read(string json)
        {
            AudioTable table = JsonConvert.DeserializeObject<AudioTable>(json, Settings)
                ?? throw new InvalidDataException("audio.json est vide.");
            Require(table.Version == SupportedVersion, $"version {table.Version} non prise en charge");

            var events = new Dictionary<string, AudioEventDefinition>(StringComparer.Ordinal);
            foreach (AudioEventDefinition e in table.Events)
            {
                Require(!string.IsNullOrEmpty(e.Id), "événement sans identifiant");
                Require(events.TryAdd(e.Id, e), $"événement « {e.Id} » en double");
                Require(e.Clips.Count > 0, $"« {e.Id} » n'a aucun clip");
                Require(e.Volume >= 0f && e.Volume <= 1f, $"volume de « {e.Id} » hors de [0 ; 1]");
                Require(e.PitchMin > 0f && e.PitchMin <= e.PitchMax, $"hauteurs de « {e.Id} » invalides");
                Require(e.MaxVoices > 0, $"« {e.Id} » n'a aucune voix");
                Require(e.StartOffset >= 0f && e.MinInterval >= 0f, $"durées de « {e.Id} » négatives");
                Require(e.Far == 0f || (e.Near >= 0f && e.Near < e.Far), $"portée de « {e.Id} » invalide");
                Require(e.PauseMin >= 0f && e.PauseMin <= e.PauseMax, $"pauses de « {e.Id} » invalides");
            }

            foreach (AmbienceDefinition a in table.Ambiences)
            {
                Require(events.TryGetValue(a.Event, out AudioEventDefinition? e), $"ambiance « {a.Event} » inconnue");
                Require(e!.Far > 0f, $"l'ambiance « {a.Event} » n'a pas de portée");
            }

            return table;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidDataException("audio.json : " + message + ".");
            }
        }
    }
}
