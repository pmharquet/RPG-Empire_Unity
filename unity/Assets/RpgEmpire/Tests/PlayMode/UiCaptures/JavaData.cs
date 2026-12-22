using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace RpgEmpire.Tests.PlayMode.UiCaptures
{
    /// <summary>Données de départ du jeu Java, dont partent ses images de référence.</summary>
    internal static class JavaData
    {
        /// <summary>
        /// Objets d'un fichier écrit par libGDX, sans guillemets ni virgules : leurs champs simples, à plat. Le
        /// premier l'emporte si un nom revient plus bas.
        /// </summary>
        public static IEnumerable<JObject> ReadRecords(string assets, string file) =>
            Regex.Split(File.ReadAllText(Path.Combine(assets, file)), @"^\{\s*$", RegexOptions.Multiline).Skip(1).Select(ParseRecord);

        private static JObject ParseRecord(string block)
        {
            var record = new JObject();
            foreach (Match field in Regex.Matches(block, @"^\t+(\w+): ([^\r\n]+)", RegexOptions.Multiline))
            {
                string name = field.Groups[1].Value;
                if (!record.ContainsKey(name))
                {
                    record[name] = field.Groups[2].Value.Trim('"');
                }
            }

            return record;
        }
    }
}
