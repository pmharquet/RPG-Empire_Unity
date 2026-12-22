using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace RpgEmpire.Editor.Build
{
    /// <summary>
    /// Applique les réglages du jeu publié le temps d'un build, puis rétablit ceux du projet
    /// pour ne laisser aucune modification dans ProjectSettings.
    /// </summary>
    internal sealed class PlayerSettingsScope : IDisposable
    {
        private const string ProductName = "RPG Empire";
        private const string IconFolder = "Assets/RpgEmpire/Content/App/Icons";

        private static readonly NamedBuildTarget Target = NamedBuildTarget.Standalone;
        private static readonly int[] IconSizes = { 16, 32, 64, 128 };
        private static readonly string[] SettingsFiles =
        {
            "ProjectSettings/ProjectSettings.asset", "ProjectSettings/QualitySettings.asset"
        };

        private readonly Dictionary<string, byte[]> _files = SettingsFiles.ToDictionary(path => path, File.ReadAllBytes);
        private readonly string _productName = PlayerSettings.productName;
        private readonly string _version = PlayerSettings.bundleVersion;
        private readonly FullScreenMode _fullScreenMode = PlayerSettings.fullScreenMode;
        private readonly bool _isNativeResolution = PlayerSettings.defaultIsNativeResolution;
        private readonly bool _runInBackground = PlayerSettings.runInBackground;
        private readonly ScriptingImplementation _backend = PlayerSettings.GetScriptingBackend(Target);
        private readonly Texture2D[] _icons = PlayerSettings.GetIcons(Target, IconKind.Application);
        private readonly int[] _vSyncCounts;

        public PlayerSettingsScope(string version, ScriptingImplementation backend)
        {
            _vSyncCounts = MapQualityLevels(_ => QualitySettings.vSyncCount);

            // Chargées avant toute modification : une icône absente ne laisse rien à rétablir.
            Texture2D[] icons = LoadIcons();

            PlayerSettings.productName = ProductName;
            PlayerSettings.bundleVersion = version;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;

            // Le jeu entier, son compris, se fige quand la fenêtre perd le focus.
            PlayerSettings.runInBackground = false;
            PlayerSettings.SetScriptingBackend(Target, backend);
            PlayerSettings.SetIcons(Target, icons, IconKind.Application);
            SetVSync(_ => 1);
        }

        public void Dispose()
        {
            PlayerSettings.productName = _productName;
            PlayerSettings.bundleVersion = _version;
            PlayerSettings.fullScreenMode = _fullScreenMode;
            PlayerSettings.defaultIsNativeResolution = _isNativeResolution;
            PlayerSettings.runInBackground = _runInBackground;
            PlayerSettings.SetScriptingBackend(Target, _backend);
            PlayerSettings.SetIcons(Target, _icons, IconKind.Application);
            SetVSync(level => _vSyncCounts[level]);
            AssetDatabase.SaveAssets();

            // Remettre une valeur par défaut l'écrit en toutes lettres : seul le contenu d'origine évite un diff.
            foreach (KeyValuePair<string, byte[]> file in _files)
            {
                File.WriteAllBytes(file.Key, file.Value);
            }
        }

        private static Texture2D[] LoadIcons()
        {
            return PlayerSettings.GetIconSizes(Target, IconKind.Application)
                .Select(size => LoadIcon(BuildChoices.PickIconSize(IconSizes, size)))
                .ToArray();
        }

        private static Texture2D LoadIcon(int size)
        {
            string path = $"{IconFolder}/rpg-icon{size}.png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                throw new BuildFailedException($"Icône absente : {path}");
            }

            // Type et forme laissés au choix de Unity, une image peut sortir en cubemap.
            if (importer.textureType != TextureImporterType.Default
                || importer.textureShape != TextureImporterShape.Texture2D
                || importer.mipmapEnabled
                || importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureType = TextureImporterType.Default;
                importer.textureShape = TextureImporterShape.Texture2D;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            return icon != null ? icon : throw new BuildFailedException($"Icône illisible : {path}");
        }

        private static void SetVSync(Func<int, int> countForLevel)
        {
            MapQualityLevels(level => QualitySettings.vSyncCount = countForLevel(level));
        }

        private static int[] MapQualityLevels(Func<int, int> visit)
        {
            int current = QualitySettings.GetQualityLevel();
            var results = new int[QualitySettings.names.Length];
            for (int level = 0; level < results.Length; level++)
            {
                QualitySettings.SetQualityLevel(level, false);
                results[level] = visit(level);
            }

            QualitySettings.SetQualityLevel(current, false);
            return results;
        }
    }
}
