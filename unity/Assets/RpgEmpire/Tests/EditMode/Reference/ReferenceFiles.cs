using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;

namespace RpgEmpire.Tests.EditMode.Reference
{
    /// <summary>
    /// Fichiers de unity/tools/comportement : ce que fait le vrai jeu Java, écrit par rejouer.py, et les écarts voulus,
    /// écrits par ecarts.py, ecarts_joueur.py et ecarts_monstres.py. Ces scripts décrivent le format des lignes.
    /// </summary>
    internal static class ReferenceFiles
    {
        public static IEnumerable<string> ReadRecording(string subject) => File.ReadLines(PathOf("enregistrements", subject));

        public static IEnumerable<string> ReadDifferences(string subject) => File.ReadLines(PathOf("ecarts", subject));

        /// <summary>Regroupe les lignes d'un même essai, découpées aux espaces.</summary>
        public static IEnumerable<IReadOnlyList<string[]>> SplitTrials(IEnumerable<string> lines)
        {
            var trial = new List<string[]>();
            foreach (string line in lines)
            {
                string[] fields = line.Split(' ');
                if (fields[0] == "S" && trial.Count > 0)
                {
                    yield return trial;
                    trial = new List<string[]>();
                }

                trial.Add(fields);
            }

            yield return trial;
        }

        public static int Integer(string text) => int.Parse(text, CultureInfo.InvariantCulture);

        public static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

        private static string PathOf(string folder, string subject, [CallerFilePath] string source = "") => Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(source))!,
            "../../../../../tools/comportement",
            folder,
            subject + ".txt");
    }
}
