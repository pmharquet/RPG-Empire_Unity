using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace RpgEmpire.Editor.Capture
{
    /// <summary>
    /// Point d'entrée de tools/captures/valider.ps1. Options : <c>-captureOutput dossier</c> (obligatoire),
    /// <c>-captureViews id,id</c>, où <c>*</c> remplace n'importe quel texte, et <c>-captureTests nom;nom</c>, les tests
    /// de <see cref="CaptureGate"/>. Les vues sont rendues d'abord, puis les écrans du jeu en mode Play, dans la même
    /// session. Code de sortie : 0 si tout est rendu, 1 si une partie a échoué, 2 si rien n'a pu être lancé.
    /// </summary>
    public static class CaptureCommands
    {
        public static void Run() => Guard(arguments =>
        {
            string? tests = ReadOption(arguments, "-captureTests");
            if (string.IsNullOrWhiteSpace(tests))
            {
                Capture(arguments);
                return;
            }

            // Un nom de vue faux se dit avant les tests, pas après.
            Select(LoadCatalog(), ReadOption(arguments, "-captureViews"));
            CaptureGate.Run(tests!, OutputFolder(arguments));
        });

        /// <summary>Suite de <see cref="Run"/>, une fois les tests préalables passés.</summary>
        internal static void RunCaptures() => Guard(Capture);

        private static void Guard(Action<string[]> action)
        {
            try
            {
                action(Environment.GetCommandLineArgs());
            }
            catch (Exception exception)
            {
                Debug.LogError($"[capture] {exception.Message}");
                Debug.LogException(exception);
                EditorApplication.Exit(2);
            }
        }

        /// <summary>Valeur qui suit l'option, ou null si elle est absente.</summary>
        public static string? ReadOption(IReadOnlyList<string> arguments, string name)
        {
            for (int i = 0; i < arguments.Count - 1; i++)
            {
                if (arguments[i] == name)
                {
                    return arguments[i + 1];
                }
            }

            return null;
        }

        /// <summary>Vues et écrans demandés, dans l'ordre du catalogue ; tous sans filtre.</summary>
        /// <exception cref="ArgumentException">Un motif demandé ne correspond à rien.</exception>
        public static (IReadOnlyList<CaptureView> Views, IReadOnlyList<CaptureScreen> Screens) Select(
            CaptureCatalog catalog, string? filter)
        {
            if (string.IsNullOrWhiteSpace(filter))
            {
                return (catalog.Views, catalog.Screens);
            }

            string[] wanted = filter!.Split(',').Select(id => id.Trim()).ToArray();
            string? unknown = wanted.FirstOrDefault(pattern =>
                !catalog.Views.Any(v => Matches(v.Id, pattern)) && !catalog.Screens.Any(s => Matches(s.Id, pattern)));
            if (unknown != null)
            {
                throw new ArgumentException($"Vue inconnue : {unknown}.");
            }

            return (
                catalog.Views.Where(view => wanted.Any(pattern => Matches(view.Id, pattern))).ToList(),
                catalog.Screens.Where(screen => wanted.Any(pattern => Matches(screen.Id, pattern))).ToList());
        }

        public static CaptureCatalog LoadCatalog() =>
            CaptureCatalog.Parse(File.ReadAllText(Path.Combine(Application.dataPath, CaptureCatalog.PathInAssets)));

        private static bool Matches(string id, string pattern) =>
            Regex.IsMatch(id, "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$");

        private static string OutputFolder(string[] arguments)
        {
            string folder = ReadOption(arguments, "-captureOutput")
                ?? throw new ArgumentException("Option -captureOutput manquante.");
            Directory.CreateDirectory(folder);
            return folder;
        }

        private static void Capture(string[] arguments)
        {
            string folder = OutputFolder(arguments);
            CaptureCatalog catalog = LoadCatalog();
            (IReadOnlyList<CaptureView> views, IReadOnlyList<CaptureScreen> screens) =
                Select(catalog, ReadOption(arguments, "-captureViews"));
            var report = new CaptureReport(folder);
            if (views.Count > 0)
            {
                using var session = new CaptureSession(catalog);
                foreach (CaptureView view in views)
                {
                    report.Run(view.Id, () => session.Capture(view, folder));
                }

                foreach (KeyValuePair<string, double> time in session.Times)
                {
                    report.Times[time.Key] = time.Value;
                }
            }

            if (screens.Count > 0)
            {
                GameScreenCapture.Begin(catalog, screens, report);
            }
            else
            {
                report.Finish();
            }
        }
    }
}
