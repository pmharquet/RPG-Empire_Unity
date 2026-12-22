using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RpgEmpire.Editor.Build
{
    /// <summary>Décisions du build qui ne dépendent pas de l'éditeur.</summary>
    public static class BuildChoices
    {
        /// <param name="variations">Dossiers de <c>windowsstandalonesupport/Variations</c>.</param>
        public static bool HasIl2Cpp(IEnumerable<string> variations)
        {
            return variations.Contains("win64_player_nondevelopment_il2cpp", StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Plus petite icône couvrant la taille demandée, sinon la plus grande.</summary>
        public static int PickIconSize(IReadOnlyCollection<int> available, int requested)
        {
            return available.Where(size => size >= requested).DefaultIfEmpty(available.Max()).Min();
        }

        /// <summary>
        /// Un <c>.gitignore</c> qui ignore tout cacherait des sources ailleurs que dans <c>Builds</c> ; hors du dépôt,
        /// il ne gêne personne.
        /// </summary>
        /// <param name="project">Dossier du projet Unity, à la racine du dépôt.</param>
        /// <param name="output">Dossier où le jeu est construit.</param>
        public static bool CanIgnoreOutput(string project, string output)
        {
            return !Contains(Path.Combine(project, ".."), output) || Contains(Path.Combine(project, "Builds"), output);
        }

        private static bool Contains(string folder, string path)
        {
            return Normalize(path).StartsWith(Normalize(folder), StringComparison.OrdinalIgnoreCase);
        }

        private static string Normalize(string folder)
        {
            char separator = Path.DirectorySeparatorChar;
            return Path.GetFullPath(folder).TrimEnd(separator, Path.AltDirectorySeparatorChar) + separator;
        }
    }
}
