using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>Refuse dans un relevé ce que l'import ne connaît pas : il l'ignorerait sans rien dire.</summary>
    internal static class SurveyFields
    {
        /// <param name="place">Fichier et élément, pour le message d'erreur.</param>
        /// <param name="known">Champs admis, séparés par des espaces, que l'import s'en serve ou non.</param>
        /// <exception cref="InvalidDataException">Champ inconnu, nommé dans le message.</exception>
        public static void Check(JToken item, string place, string known)
        {
            JProperty? unknown = ((JObject)item).Properties()
                .FirstOrDefault(field => !known.Split(' ').Contains(field.Name));
            if (unknown != null)
            {
                throw new InvalidDataException($"{place} : champ « {unknown.Name} » inconnu de l'import.");
            }
        }

        /// <summary>Éléments d'une liste, contrôlés un par un et désignés par leur id, sinon par leur rang.</summary>
        public static IEnumerable<JToken> CheckAll(JToken source, string place, string list, string known)
        {
            JToken items = source[list]!;
            int rank = 0;
            foreach (JToken item in items)
            {
                Check(item, $"{place}, {list}, {item["id"] ?? rank}", known);
                rank++;
            }

            return items;
        }

        /// <returns>Vrai pour <paramref name="yes"/>, faux pour <paramref name="no"/>.</returns>
        /// <exception cref="InvalidDataException">Toute autre valeur, nommée dans le message.</exception>
        public static bool Choose(JToken item, string field, string yes, string no)
        {
            string? value = (string?)item[field];
            return value == yes || (value == no
                ? false
                : throw new InvalidDataException($"{item["id"]} : {field} « {value} » inconnu de l'import."));
        }
    }
}
