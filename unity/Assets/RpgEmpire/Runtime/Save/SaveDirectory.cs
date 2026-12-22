using System;
using System.Collections.Generic;
using System.IO;

namespace RpgEmpire.Runtime.Save
{
    /// <summary>
    /// Dossier des sauvegardes et des réglages, que la ligne de commande peut remplacer. Un argument inutilisable
    /// est refusé, jamais ignoré : un essai mal lancé écrirait dans le dossier du joueur.
    /// </summary>
    public static class SaveDirectory
    {
        public const string Argument = "-rpgSaveDir";

        /// <summary>Sous-dossier du mode Play : l'éditeur et le jeu installé partagent le même dossier du joueur.</summary>
        public const string EditorFolder = "essais-editeur";

        /// <param name="arguments">Ligne de commande du jeu ou de l'éditeur.</param>
        /// <param name="playerDirectory">Dossier du joueur, pris sans l'argument, sauf dans l'éditeur.</param>
        /// <param name="isEditor">Vrai dans l'éditeur, qui n'écrit jamais dans le dossier du joueur.</param>
        /// <returns>Le dossier à utiliser. Celui de l'argument est créé au besoin.</returns>
        /// <exception cref="ArgumentException">Argument mal écrit, répété ou sans valeur, ou dossier inutilisable.</exception>
        public static string Resolve(IReadOnlyList<string> arguments, string playerDirectory, bool isEditor = false)
        {
            var requested = FindRequested(arguments);
            if (requested == null) return isEditor ? Path.Combine(playerDirectory, EditorFolder) : playerDirectory;

            var created = Create(requested);
            if (isEditor && AreSame(created, playerDirectory)) throw Refused("l'éditeur n'écrit pas dans le dossier du joueur");
            return created;
        }

        private static string? FindRequested(IReadOnlyList<string> arguments)
        {
            string? requested = null;
            for (var i = 0; i < arguments.Count; i++)
            {
                var argument = arguments[i];
                if (!argument.TrimStart('-', '/').StartsWith(Argument.Substring(1), StringComparison.OrdinalIgnoreCase)) continue;
                if (!argument.Equals(Argument, StringComparison.OrdinalIgnoreCase)) throw Refused($"argument « {argument} » mal écrit");
                if (requested != null) throw Refused("argument donné deux fois");
                if (i + 1 == arguments.Count || arguments[i + 1].StartsWith("-", StringComparison.Ordinal))
                {
                    throw Refused("dossier manquant");
                }

                requested = arguments[++i];
            }

            return requested;
        }

        private static string Create(string path)
        {
            // Un chemin relatif dépendrait du dossier d'où le jeu est lancé.
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
            {
                throw Refused($"« {path} » n'est pas un chemin absolu");
            }

            try
            {
                return Directory.CreateDirectory(path).FullName;
            }
            catch (Exception exception)
            {
                throw Refused($"« {path} » ne peut pas servir de dossier ({exception.Message})", exception);
            }
        }

        private static bool AreSame(string first, string second) =>
            string.Equals(Normalize(first), Normalize(second), StringComparison.OrdinalIgnoreCase);

        private static string Normalize(string path) => Path.GetFullPath(path).TrimEnd('\\', '/');

        private static ArgumentException Refused(string reason, Exception? cause = null) =>
            new ArgumentException($"Dossier de sauvegarde refusé : {reason}. Forme attendue : {Argument} \"D:\\dossier\".", cause);
    }
}
