using System;
using System.Collections.Generic;

namespace RpgEmpire.Editor.Build
{
    /// <summary>Options passées par <c>unity/tools/build.ps1</c> sur la ligne de commande.</summary>
    public sealed class BuildArguments
    {
        public const string DefaultOutput = "Builds/Windows/RPG Empire.exe";
        public const string DefaultVersion = "1.0.0";

        public BuildArguments(string output, string version)
        {
            Output = output;
            Version = version;
        }

        /// <summary>Chemin de l'exécutable, relatif au projet Unity ou absolu.</summary>
        public string Output { get; }

        public string Version { get; }

        public static BuildArguments Parse(IReadOnlyList<string> arguments)
        {
            return new BuildArguments(
                Find(arguments, "-rpgOutput") ?? DefaultOutput,
                Find(arguments, "-rpgVersion") ?? DefaultVersion);
        }

        private static string? Find(IReadOnlyList<string> arguments, string name)
        {
            for (int i = 0; i < arguments.Count; i++)
            {
                if (arguments[i] != name)
                {
                    continue;
                }

                if (i + 1 == arguments.Count || arguments[i + 1].Length == 0 || arguments[i + 1][0] == '-')
                {
                    throw new ArgumentException($"Valeur manquante après {name}.");
                }

                return arguments[i + 1];
            }

            return null;
        }
    }
}
