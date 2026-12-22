using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using RpgEmpire.Domain.Lighting;

namespace RpgEmpire.Runtime.Lighting
{
    /// <summary>
    /// Lit <c>Data/lights.json</c>. Passe par l'arbre JSON plutôt que par des DTO : aucune réflexion,
    /// donc rien à protéger de l'élagage de code IL2CPP.
    /// </summary>
    public static class LightCatalogParser
    {
        private const int SupportedVersion = 1;

        public static IReadOnlyList<PointLightDefinition> Parse(string json)
        {
            var root = JObject.Parse(json);
            var version = Read<int>(root, "version");
            if (version != SupportedVersion)
            {
                throw new FormatException($"lights.json : version {version} non prise en charge.");
            }

            var kinds = new Dictionary<string, LightKind>();
            foreach (var pair in Read<JObject>(root, "kinds"))
            {
                kinds.Add(pair.Key, ToKind(pair.Key, pair.Value));
            }

            var entries = Read<JArray>(root, "lights");
            var lights = new PointLightDefinition[entries.Count];
            for (var i = 0; i < lights.Length; i++)
            {
                var entry = entries[i];
                var id = Read<string>(entry, "id");
                var kindName = Read<string>(entry, "kind");
                if (!kinds.TryGetValue(kindName, out var kind))
                {
                    throw new FormatException($"lights.json : type « {kindName} » inconnu pour {id}.");
                }

                lights[i] = new PointLightDefinition(
                    id, kind, Read<float>(entry, "x"), Read<float>(entry, "y"), Read<float>(entry, "height"),
                    entry.Value<float?>("intensity"), entry.Value<float?>("forward"));
            }

            return lights;
        }

        private static LightKind ToKind(string name, JToken source) => new LightKind(
            name,
            Read<string>(source, "color"),
            Read<float>(source, "range"),
            Read<float>(source, "intensity"),
            Read<float>(source, "flickerAmplitude"),
            Read<float>(source, "flickerSpeed"),
            Read<bool>(source, "shadows"),
            ToActivation(Read<string>(source, "activation")),
            Read<float>(source, "forward"),
            Read<float>(source, "lift"));

        private static LightActivation ToActivation(string value)
        {
            switch (value)
            {
                case "night":
                    return LightActivation.Night;
                case "always":
                    return LightActivation.Always;
                default:
                    throw new FormatException($"lights.json : activation « {value} » inconnue.");
            }
        }

        private static T Read<T>(JToken source, string field)
        {
            var token = source[field] ?? throw new FormatException($"lights.json : champ « {field} » manquant ({source.Path}).");
            return token.Value<T>();
        }
    }
}
