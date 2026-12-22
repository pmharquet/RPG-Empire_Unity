using System;
using System.Linq;
using RpgEmpire.Runtime.Save;

namespace RpgEmpire.Smoke
{
    /// <summary>Ligne de commande d'un essai. Il est refusé sans dossier de test : il écrirait dans les sauvegardes du joueur.</summary>
    public static class SmokeArguments
    {
        public static bool IsRequested(string[] arguments, string name) => Array.IndexOf(arguments, name) >= 0;

        /// <returns>La valeur de l'argument, ou null si elle manque ou si <c>-rpgSaveDir</c> n'est pas donné.</returns>
        public static string? FindValue(string[] arguments, string name)
        {
            int index = Array.IndexOf(arguments, name) + 1;
            bool hasValue = index > 0
                && index < arguments.Length
                && !arguments[index].StartsWith("-", StringComparison.Ordinal);
            return hasValue && arguments.Contains(SaveDirectory.Argument) ? arguments[index] : null;
        }
    }
}
