using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using RpgEmpire.Editor.Map;
using RpgEmpire.Editor.Scenes;
using RpgEmpire.Editor.Sprites;
using RpgEmpire.Runtime.Animation;
using RpgEmpire.Runtime.World;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RpgEmpire.Editor.Build
{
    /// <summary>Build Windows x64, depuis le menu ou <c>unity/tools/build.ps1</c>.</summary>
    public static class WindowsBuild
    {
        private const string ResultFile = "build-result.txt";

        [MenuItem("RPG Empire/Construire pour Windows")]
        public static void BuildFromMenu()
        {
            Build(new BuildArguments(BuildArguments.DefaultOutput, BuildArguments.DefaultVersion));
        }

        /// <summary>Point d'entrée de <c>-executeMethod</c> ; une exception donne un code de sortie non nul.</summary>
        public static void BuildFromCommandLine()
        {
            Build(BuildArguments.Parse(Environment.GetCommandLineArgs()));
        }

        private static void Build(BuildArguments arguments)
        {
            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();
            if (scenes.Length == 0)
            {
                throw new BuildFailedException("Aucune scène active dans les Build Settings.");
            }

            PrepareContent(WorldMapImporter.AssetPath, CharacterSpriteImporter.LibraryPath, scenes);

            string output = Path.GetFullPath(arguments.Output);
            string folder = Path.GetDirectoryName(output)!;
            PrepareOutput(folder);

            ScriptingImplementation backend = SelectBackend();
            Debug.Log($"[build] Version {arguments.Version}, {backend}, {scenes.Length} scène(s)");

            BuildSummary summary;
            using (new PlayerSettingsScope(arguments.Version, backend))
            {
                summary = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = output,
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.CompressWithLz4HC
                }).summary;
            }

            if (summary.result != BuildResult.Succeeded)
            {
                throw new BuildFailedException($"Build {summary.result}, {summary.totalErrors} erreur(s).");
            }

            string size = (summary.totalSize / (1024d * 1024d)).ToString("F1", CultureInfo.InvariantCulture);
            Debug.Log($"[build] Réussi : {output}");
            string result = $"Taille {size} Mo, durée {summary.totalTime:hh\\:mm\\:ss}";
            Debug.Log($"[build] {result}");

            // En tout dernier, réglages du projet rétablis : build.ps1 peut alors fermer un éditeur figé en quittant.
            File.WriteAllText(Path.Combine(folder, ResultFile), result + "\n");
        }

        /// <summary>
        /// Met la carte à jour, puis refuse un jeu incomplet : Unity construirait l'un et l'autre sans erreur.
        /// </summary>
        /// <exception cref="BuildFailedException">Carte, personnages ou scène incomplets.</exception>
        public static void PrepareContent(string map, string characters, IEnumerable<string> scenes)
        {
            TiledSources.Refresh();
            RequireAsset<WorldMapAsset>(map);
            RequireAsset<CharacterSpriteLibrary>(characters);
            foreach (string scene in scenes)
            {
                RequireCompleteScene(scene);
            }
        }

        private static void RequireAsset<T>(string path)
            where T : Object
        {
            if (AssetDatabase.LoadAssetAtPath<T>(path) == null)
            {
                throw new BuildFailedException($"{path} : absent ou import en échec, voir les erreurs plus haut.");
            }
        }

        private static void RequireCompleteScene(string path)
        {
            // Une scène d'aperçu : celles que l'utilisateur a ouvertes restent en place.
            Scene scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                IReadOnlyList<string> defects = SceneReferences.FindDefects(scene);
                if (defects.Count > 0)
                {
                    string list = string.Join(", ", defects);
                    throw new BuildFailedException($"{path} : champ vide ou script manquant : {list}");
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static ScriptingImplementation SelectBackend()
        {
            string engine = BuildPipeline.GetPlaybackEngineDirectory(
                BuildTarget.StandaloneWindows64, BuildOptions.None);
            string variations = Path.Combine(engine, "Variations");
            return BuildChoices.HasIl2Cpp(Directory.GetDirectories(variations).Select(Path.GetFileName))
                ? ScriptingImplementation.IL2CPP
                : ScriptingImplementation.Mono2x;
        }

        /// <summary>Crée le dossier, que git ignore s'il ne contient que des builds.</summary>
        private static void PrepareOutput(string directory)
        {
            Directory.CreateDirectory(directory);
            string ignore = Path.Combine(directory, ".gitignore");
            if (!File.Exists(ignore) && BuildChoices.CanIgnoreOutput(Directory.GetCurrentDirectory(), directory))
            {
                File.WriteAllText(ignore, "*\n");
            }
        }
    }
}
