using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using RpgEmpire.Domain.Save;

namespace RpgEmpire.Runtime.Save
{
    /// <summary>Conversion entre une sauvegarde et son JSON en UTF-8, migrations comprises.</summary>
    internal sealed class SaveSerializer
    {
        private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);

        private readonly SaveMigrationChain migrations;
        private readonly JsonSerializer serializer;

        public SaveSerializer(SaveMigrationChain migrations)
        {
            this.migrations = migrations;

            // Create ignore les réglages globaux JsonConvert.DefaultSettings.
            serializer = JsonSerializer.Create(new JsonSerializerSettings
            {
                ContractResolver = new CamelCasePropertyNamesContractResolver(),
                Formatting = Formatting.Indented,
                TypeNameHandling = TypeNameHandling.None,
            });
        }

        public byte[] Serialize(SaveData data)
        {
            using (var writer = new StringWriter())
            {
                serializer.Serialize(writer, data);
                return StrictUtf8.GetBytes(writer.ToString());
            }
        }

        /// <summary>Ne lève pas d'exception : en cas d'échec, <paramref name="error"/> est renseigné.</summary>
        /// <param name="version">Version lue dans le fichier, 0 si elle est illisible.</param>
        public bool TryDeserialize(
            byte[] content,
            [NotNullWhen(true)] out SaveData? data,
            out int version,
            [NotNullWhen(false)] out SaveError? error)
        {
            data = null;
            version = 0;
            error = null;
            JObject json;
            try
            {
                json = Parse(content);
                var token = json[SaveMigrationChain.VersionKey];
                if (token == null || token.Type != JTokenType.Integer)
                {
                    error = new SaveError(SaveErrorCode.Corrupted, "Numéro de version absent ou invalide.");
                    return false;
                }

                version = token.Value<int>();
            }
            catch (Exception exception)
            {
                error = new SaveError(SaveErrorCode.Corrupted, "Le fichier n'est pas un JSON valide.", exception);
                return false;
            }

            if (version > migrations.TargetVersion)
            {
                error = new SaveError(
                    SaveErrorCode.FutureVersion, "Sauvegarde créée par une version plus récente du jeu (format " + version + ").");
                return false;
            }

            if (version < migrations.OldestVersion)
            {
                error = new SaveError(
                    SaveErrorCode.UnsupportedVersion, "Format de sauvegarde non pris en charge (" + version + ").");
                return false;
            }

            if (version < migrations.TargetVersion)
            {
                try
                {
                    var document = (IDictionary<string, object?>)ToPlain(json)!;
                    migrations.Migrate(document, version);
                    json = (JObject)ToToken(document);
                }
                catch (Exception exception)
                {
                    error = new SaveError(
                        SaveErrorCode.MigrationFailed, "Conversion impossible depuis le format " + version + ".", exception);
                    return false;
                }
            }

            try
            {
                data = json.ToObject<SaveData>(serializer);
                if (data != null) return true;

                error = new SaveError(SaveErrorCode.Corrupted, "La sauvegarde est vide.");
                return false;
            }
            catch (Exception exception)
            {
                error = new SaveError(SaveErrorCode.Corrupted, "Le contenu de la sauvegarde est invalide.", exception);
                return false;
            }
        }

        private static JObject Parse(byte[] content)
        {
            using (var stream = new MemoryStream(content, false))
            using (var text = new StreamReader(stream, StrictUtf8))
            using (var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None, MaxDepth = 32 })
            {
                var json = JObject.Load(reader);
                while (reader.Read())
                {
                    if (reader.TokenType != JsonToken.Comment)
                    {
                        throw new JsonReaderException("Contenu inattendu après la fin de la sauvegarde.");
                    }
                }

                return json;
            }
        }

        private static object? ToPlain(JToken token)
        {
            switch (token)
            {
                case JObject source:
                    var dictionary = new Dictionary<string, object?>(StringComparer.Ordinal);
                    foreach (var property in source.Properties()) dictionary[property.Name] = ToPlain(property.Value);
                    return dictionary;
                case JArray source:
                    var list = new List<object?>();
                    foreach (var item in source) list.Add(ToPlain(item));
                    return list;
                default:
                    return ((JValue)token).Value;
            }
        }

        private static JToken ToToken(object? value)
        {
            switch (value)
            {
                case IDictionary<string, object?> dictionary:
                    var json = new JObject();
                    foreach (var pair in dictionary) json[pair.Key] = ToToken(pair.Value);
                    return json;
                case IEnumerable<object?> list:
                    var array = new JArray();
                    foreach (var item in list) array.Add(ToToken(item));
                    return array;
                default:
                    return new JValue(value);
            }
        }
    }
}
