using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RpgEmpire.Runtime.Save;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>Empêche un test qui joue une vraie partie d'écrire dans les sauvegardes et les réglages du joueur.</summary>
    internal static class SaveSandbox
    {
        /// <summary>
        /// Ignore le test si Unity n'a pas reçu de dossier de test. À appeler avant de charger la scène : le jeu
        /// choisit son dossier en démarrant.
        /// </summary>
        public static void Require()
        {
            if (!IsSafe(Environment.GetCommandLineArgs(), Application.persistentDataPath))
            {
                Assert.Ignore(
                    "Ce test écraserait la sauvegarde du joueur : relancer Unity avec "
                    + $"{SaveDirectory.Argument} \"D:\\dossier-de-test\", comme unity/tools/verify.ps1.");
            }
        }

        /// <summary>Vrai si ces arguments envoient les sauvegardes hors du dossier du joueur.</summary>
        /// <exception cref="ArgumentException">Argument que le jeu refuserait aussi.</exception>
        internal static bool IsSafe(IReadOnlyList<string> arguments, string playerDirectory)
        {
            string player = Normalize(playerDirectory);
            string used = Normalize(SaveDirectory.Resolve(arguments, playerDirectory));
            return !used.StartsWith(player, StringComparison.OrdinalIgnoreCase);
        }

        private static string Normalize(string directory)
        {
            return Path.GetFullPath(directory).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        }
    }
}
