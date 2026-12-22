using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace RpgEmpire.Editor.Verification
{
    /// <summary>
    /// Point d'entrée de tools/verify.ps1 : tous les contrôles dans une seule session d'éditeur. Chaque étape écrit
    /// son résultat dans TestResults, et le script juge d'après ces fichiers : une session interrompue ne peut donc
    /// pas passer pour un succès.
    /// </summary>
    public static class VerifyCommands
    {
        private const string ResultsFolder = "TestResults";

        // SessionState survit aux rechargements de domaine, contrairement aux champs statiques.
        private const string PendingModeKey = "RpgEmpire.Verify.PendingMode";

        public static void Run()
        {
            Directory.CreateDirectory(ResultsFolder);
            if (!CompilePlayer())
            {
                EditorApplication.Exit(1);
                return;
            }

            File.WriteAllText(Path.Combine(ResultsFolder, "player.ok"), string.Empty);
            StartTests(TestMode.EditMode);
        }

        /// <summary>
        /// Compile les scripts comme pour un exécutable Windows : attrape l'usage d'API de l'éditeur dans le code de
        /// jeu, invisible quand on ne compile que pour l'éditeur.
        /// </summary>
        private static bool CompilePlayer()
        {
            var settings = new ScriptCompilationSettings
            {
                group = BuildTargetGroup.Standalone,
                target = BuildTarget.StandaloneWindows64,
            };
            string output = Path.Combine("Temp", "VerifyPlayerScripts");
            ScriptCompilationResult result = PlayerBuildInterface.CompilePlayerScripts(settings, output);
            return result.assemblies != null && result.assemblies.Contains("RpgEmpire.Runtime.dll");
        }

        private static void StartTests(TestMode mode)
        {
            SessionState.SetString(PendingModeKey, mode.ToString());
            RegisterCallbacks();
            ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter { testMode = mode }));
        }

        // Entrer et sortir du mode Play recharge le domaine et perd les abonnements : on les refait.
        [InitializeOnLoadMethod]
        private static void ResumeAfterReload()
        {
            if (SessionState.GetString(PendingModeKey, string.Empty).Length > 0)
            {
                RegisterCallbacks();
            }
        }

        /// <summary>
        /// Attend que le lanceur ait fini son ménage, une étape par image, après la fin annoncée des tests. Sinon il
        /// laisse sa scène temporaire dans Assets et des réglages du projet modifiés.
        /// </summary>
        private static void WhenCleanedUp(Action next)
        {
            const int quietUpdates = 30;
            int updates = 0;

            void Wait()
            {
                bool busy = EditorApplication.isPlayingOrWillChangePlaymode
                    || Directory.GetFiles("Assets", "InitTestScene*.unity").Length > 0;
                updates = busy ? 0 : updates + 1;
                if (updates >= quietUpdates)
                {
                    EditorApplication.update -= Wait;
                    next();
                }
            }

            EditorApplication.update += Wait;
        }

        private static void RegisterCallbacks()
        {
            TestRunnerApi.UnregisterTestCallback(Callbacks.Instance);
            TestRunnerApi.RegisterTestCallback(Callbacks.Instance);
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
                var mode = Enum.Parse<TestMode>(SessionState.GetString(PendingModeKey, string.Empty));
                TestRunnerApi.SaveResultToFile(result, Path.GetFullPath(Path.Combine(ResultsFolder, $"{mode}.xml")));

                if (mode == TestMode.EditMode)
                {
                    WhenCleanedUp(() => StartTests(TestMode.PlayMode));
                }
                else
                {
                    SessionState.EraseString(PendingModeKey);
                    WhenCleanedUp(() => EditorApplication.Exit(0));
                }
            }

            public void OnError(string message)
            {
                Debug.LogError($"[verify] {message}");
                EditorApplication.Exit(1);
            }
        }
    }
}
