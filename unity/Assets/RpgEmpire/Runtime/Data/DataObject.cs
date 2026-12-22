using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace RpgEmpire.Runtime.Data
{
    /// <summary>
    /// Lecture stricte d'un objet JSON. Une erreur est notée avec son chemin et la lecture continue
    /// avec une valeur neutre, pour signaler toutes les erreurs en une fois.
    /// </summary>
    internal sealed class DataObject
    {
        private readonly JObject _json;
        private readonly List<string> _errors;
        private readonly int _errorsBefore;
        private readonly HashSet<string> _read = new HashSet<string>(StringComparer.Ordinal);

        private DataObject(JObject json, string path, List<string> errors)
        {
            _json = json;
            Path = path;
            _errors = errors;
            _errorsBefore = errors.Count;
        }

        public string Path { get; }

        /// <summary>Vrai si une erreur a été notée depuis le début de la lecture de cet objet.</summary>
        public bool HasErrors => _errors.Count > _errorsBefore;

        /// <summary>Null si le texte est absent ou n'est pas un objet JSON.</summary>
        public static DataObject? Parse(string file, string? text, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                errors.Add($"{file} : texte absent");
                return null;
            }

            try
            {
                using (var reader = new JsonTextReader(new StringReader(text.TrimStart('\uFEFF'))))
                {
                    reader.DateParseHandling = DateParseHandling.None;
                    var token = JToken.ReadFrom(reader, new JsonLoadSettings
                    {
                        DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                    });
                    while (reader.Read())
                    {
                        if (reader.TokenType != JsonToken.Comment)
                        {
                            throw new JsonReaderException("Texte après la fin du document.");
                        }
                    }

                    if (token is JObject json)
                    {
                        return new DataObject(json, file, errors);
                    }

                    errors.Add($"{file} : objet attendu à la racine");
                }
            }
            catch (JsonException exception)
            {
                errors.Add($"{file} : JSON invalide. {exception.Message}");
            }

            return null;
        }

        public void Error(string message)
        {
            _errors.Add($"{Path} : {message}");
        }

        public void Error(string field, string message)
        {
            _errors.Add($"{PathOf(field)} : {message}");
        }

        /// <summary>Vide seulement en cas d'erreur.</summary>
        public string Text(string field)
        {
            return ReadText(field, Get(field, true)) ?? "";
        }

        public string? OptionalText(string field)
        {
            return ReadText(field, Get(field, false));
        }

        public int Int(string field, int minimum = int.MinValue)
        {
            return ReadInt(field, Get(field, true), minimum) ?? 0;
        }

        public int? OptionalInt(string field)
        {
            return ReadInt(field, Get(field, false), int.MinValue);
        }

        public double Number(string field)
        {
            var token = Get(field, true);
            return token == null ? 0d : ReadNumber(field, token);
        }

        public bool Flag(string field)
        {
            return ReadFlag(field, Get(field, true));
        }

        /// <summary>Faux si le champ est absent.</summary>
        public bool OptionalFlag(string field)
        {
            return ReadFlag(field, Get(field, false));
        }

        public T Choice<T>(string field, IReadOnlyDictionary<string, T> choices) where T : struct
        {
            return ReadChoice(field, ReadText(field, Get(field, true)), choices) ?? default;
        }

        public T? OptionalChoice<T>(string field, IReadOnlyDictionary<string, T> choices) where T : struct
        {
            return ReadChoice(field, OptionalText(field), choices);
        }

        /// <summary>Null en cas d'erreur.</summary>
        public DataObject? Object(string field)
        {
            return ReadObject(field, Get(field, true));
        }

        public DataObject? OptionalObject(string field)
        {
            return ReadObject(field, Get(field, false));
        }

        /// <summary>Éléments lus un par un : terminer la lecture de chacun avant de passer au suivant.</summary>
        public IEnumerable<DataObject> Objects(string field)
        {
            return Elements(field, ReadObject).OfType<DataObject>();
        }

        public List<string> Texts(string field)
        {
            return Elements(field, ReadText).OfType<string>().ToList();
        }

        public List<double> Numbers(string field)
        {
            return Elements(field, ReadNumber).ToList();
        }

        /// <summary>Signale les champs présents mais jamais lus.</summary>
        public void End()
        {
            foreach (var property in _json.Properties())
            {
                if (!_read.Contains(property.Name))
                {
                    Error(property.Name, "champ inconnu");
                }
            }
        }

        private string PathOf(string field)
        {
            return _json.Parent == null ? $"{Path} > {field}" : $"{Path}.{field}";
        }

        private JToken? Get(string field, bool required)
        {
            _read.Add(field);
            var token = _json[field];
            if (token != null && token.Type != JTokenType.Null)
            {
                return token;
            }

            if (required)
            {
                Error(field, "champ manquant");
            }

            return null;
        }

        private IEnumerable<T> Elements<T>(string field, Func<string, JToken, T> read)
        {
            var token = Get(field, true);
            if (token == null)
            {
                yield break;
            }

            if (!(token is JArray array))
            {
                Error(field, "liste attendue");
                yield break;
            }

            for (var i = 0; i < array.Count; i++)
            {
                yield return read($"{field}[{i}]", array[i]);
            }
        }

        private string? ReadText(string field, JToken? token)
        {
            if (token == null)
            {
                return null;
            }

            if (token.Type != JTokenType.String)
            {
                Error(field, "texte attendu");
                return null;
            }

            var text = (string?)token;
            if (string.IsNullOrWhiteSpace(text))
            {
                Error(field, "texte vide");
                return null;
            }

            return text;
        }

        private int? ReadInt(string field, JToken? token, int minimum)
        {
            if (token == null)
            {
                return null;
            }

            if (token.Type != JTokenType.Integer || !int.TryParse(token.ToString(Formatting.None), out var value))
            {
                Error(field, "entier attendu");
                return null;
            }

            if (value < minimum)
            {
                Error(field, $"{value} est inférieur à {minimum}");
                return null;
            }

            return value;
        }

        private double ReadNumber(string field, JToken token)
        {
            if (token.Type == JTokenType.Integer || token.Type == JTokenType.Float)
            {
                var value = (double)token;
                if (!double.IsNaN(value) && !double.IsInfinity(value))
                {
                    return value;
                }
            }

            Error(field, "nombre attendu");
            return 0d;
        }

        private bool ReadFlag(string field, JToken? token)
        {
            if (token == null)
            {
                return false;
            }

            if (token.Type == JTokenType.Boolean)
            {
                return (bool)token;
            }

            Error(field, "booléen attendu");
            return false;
        }

        private T? ReadChoice<T>(string field, string? text, IReadOnlyDictionary<string, T> choices) where T : struct
        {
            if (text == null)
            {
                return null;
            }

            if (choices.TryGetValue(text, out var value))
            {
                return value;
            }

            Error(field, $"« {text} » inconnu, valeurs admises : {string.Join(", ", choices.Keys)}");
            return null;
        }

        private DataObject? ReadObject(string field, JToken? token)
        {
            if (token == null)
            {
                return null;
            }

            if (token is JObject json)
            {
                return new DataObject(json, PathOf(field), _errors);
            }

            Error(field, "objet attendu");
            return null;
        }
    }
}
