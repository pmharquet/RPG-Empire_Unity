using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace RpgEmpire.Editor.Capture
{
    /// <summary>
    /// Tests EditMode passés avant les captures, dans la même session : l'import de la carte ne se paie qu'une fois. Au
    /// premier échec, ou si un test demandé n'a pas tourné, l'éditeur se ferme sans rendre d'image.
    /// </summary>
    public static class CaptureGate
    {
        public const string ResultsFile = "tests.xml";

        /// <summary>Images laissées au lanceur pour finir son ménage après la fin annoncée des tests.</summary>
        private const int CleanupUpdates = 30;

        // SessionState survit à un rechargement des scripts, contrairement aux champs statiques.
        private const string NamesKey = "RpgEmpire.Capture.GateTests";
        private const string FolderKey = "RpgEmpire.Capture.GateFolder";

        /// <param name="names">Noms complets de classes ou de tests, séparés par des points-virgules.</param>
        /// <param name="folder">Dossier où écrire <see cref="ResultsFile"/>.</param>
        internal static void Run(string names, string folder)
        {
            SessionState.SetString(NamesKey, names);
            SessionState.SetString(FolderKey, folder);
            TestRunnerApi.RegisterTestCallback(Callbacks.Instance);
            ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter
            {
                testMode = TestMode.EditMode,
                groupNames = Split(names).Select(Pattern).ToArray(),
            }));
        }

        public static IReadOnlyList<string> Split(string names) =>
            names.Split(';').Select(name => name.Trim()).Where(name => name.Length > 0).ToArray();

        /// <summary>Raisons de ne pas prendre les images ; vide si chaque nom demandé a tourné et que tout passe.</summary>
        public static IEnumerable<string> Refusals(
            IReadOnlyList<string> names, IReadOnlyCollection<(string Name, TestStatus Status)> results)
        {
            foreach (string name in names)
            {
                if (!results.Any(result => result.Status == TestStatus.Passed && Regex.IsMatch(result.Name, Pattern(name))))
                {
                    yield return $"{name} : aucun test réussi";
                }
            }

            foreach ((string name, TestStatus _) in results.Where(result => result.Status == TestStatus.Failed))
            {
                yield return $"{name} : échec";
            }
        }

        // Une classe avec ses tests, ou un test avec ses cas, mais pas un nom plus long qui commence pareil.
        private static string Pattern(string name) => "^" + Regex.Escape(name) + "([.(+]|$)";

        [InitializeOnLoadMethod]
        private static void ResumeAfterReload()
        {
            if (SessionState.GetString(NamesKey, "").Length > 0)
            {
                TestRunnerApi.RegisterTestCallback(Callbacks.Instance);
            }
        }

        private static IEnumerable<(string Name, TestStatus Status)> Leaves(ITestResultAdaptor result) =>
            result.HasChildren ? result.Children.SelectMany(Leaves) : new[] { (result.FullName, result.TestStatus) };

        private static void AfterCleanup(Action next)
        {
            int updates = 0;

            void Wait()
            {
                if (++updates >= CleanupUpdates)
                {
                    EditorApplication.update -= Wait;
                    next();
                }
            }

            EditorApplication.update += Wait;
        }

        private sealed class Callbacks : IErrorCallbacks
        {
            public static readonly Callbacks Instance = new Callbacks();

            public void RunStarted(ITestAdaptor testsToRun)
            {
            }

            public void TestStarted(ITestAdaptor test)
            {
            }

            public void TestFinished(ITestResultAdaptor result)
            {
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                IReadOnlyList<string> names = Split(SessionState.GetString(NamesKey, ""));
                string folder = SessionState.GetString(FolderKey, "");
                SessionState.EraseString(NamesKey);
                TestRunnerApi.UnregisterTestCallback(this);
                TestRunnerApi.SaveResultToFile(result, Path.GetFullPath(Path.Combine(folder, ResultsFile)));

                (string, TestStatus)[] leaves = Leaves(result).ToArray();
                string[] refusals = Refusals(names, leaves).ToArray();
                foreach (string refusal in refusals)
                {
                    Debug.LogError($"[capture] {refusal}");
                }

                Debug.Log($"[capture] tests préalables : {leaves.Length}, {refusals.Length} raison(s) d'arrêt");
                if (refusals.Length > 0)
                {
                    AfterCleanup(() => EditorApplication.Exit(2));
                }
                else
                {
                    AfterCleanup(CaptureCommands.RunCaptures);
                }
            }

            public void OnError(string message)
            {
                Debug.LogError($"[capture] tests préalables : {message}");
                EditorApplication.Exit(2);
            }
        }
    }
}
