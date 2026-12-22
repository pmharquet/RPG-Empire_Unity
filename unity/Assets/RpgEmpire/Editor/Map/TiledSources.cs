using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RpgEmpire.Editor.Map
{
    /// <summary>
    /// Suit la carte Tiled, ses tilesets et leurs images. Ils sont hors du projet Unity, où DependsOnSourceAsset ne
    /// les voit pas : leur empreinte est déclarée à Unity, qui réimporte la carte quand elle change.
    /// </summary>
    public static class TiledSources
    {
        public const string Dependency = "rpg-empire/tiled";

        private static readonly string[] Folders = { "assets/Images", "assets/Spritesheets" };

        /// <summary>Racine du dépôt.</summary>
        public static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        /// <summary>Vrai si l'empreinte couvre ce fichier, relatif à la racine du dépôt.</summary>
        public static bool Covers(string path) =>
            path.EndsWith(".tmx", StringComparison.Ordinal)
                ? Path.GetDirectoryName(path) == "assets"
                : Folders.Any(folder => path.StartsWith(folder + "/", StringComparison.Ordinal));

        /// <summary>Réimporte la carte si ses fichiers ont changé. L'import est fini au retour.</summary>
        public static void Refresh()
        {
            Register();
            AssetDatabase.Refresh();
        }

        [InitializeOnLoadMethod]
        private static void Watch()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess())
            {
                return;
            }

            // À l'ouverture de l'éditeur : la carte a pu changer pendant qu'il était fermé. Une méthode lancée par
            // -executeMethod peut passer avant ce delayCall : elle appelle Refresh elle-même.
            if (Register())
            {
                EditorApplication.delayCall += AssetDatabase.Refresh;
            }

            EditorApplication.focusChanged += focused =>
            {
                if (focused && Register())
                {
                    AssetDatabase.Refresh();
                }
            };
        }

        /// <returns>Vrai si l'empreinte a changé depuis le dernier appel de la session.</returns>
        private static bool Register()
        {
            Hash128 hash = ComputeHash();
            AssetDatabase.RegisterCustomDependency(Dependency, hash);
            string previous = SessionState.GetString(Dependency, "");
            SessionState.SetString(Dependency, hash.ToString());
            return previous != hash.ToString();
        }

        private static Hash128 ComputeHash()
        {
            IEnumerable<string> files = Directory.GetFiles(Path.Combine(Root, "assets"), "*.tmx")
                .Concat(Folders.SelectMany(folder =>
                    Directory.GetFiles(Path.Combine(Root, folder), "*", SearchOption.AllDirectories)));
            var hash = new Hash128();
            foreach (string file in files.OrderBy(file => file, StringComparer.Ordinal))
            {
                hash.Append(Path.GetFileName(file));
                hash.Append(File.ReadAllBytes(file));
            }

            return hash;
        }
    }
}
