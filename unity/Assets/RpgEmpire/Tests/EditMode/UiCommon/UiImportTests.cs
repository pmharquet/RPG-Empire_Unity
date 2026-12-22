using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RpgEmpire.Tests.EditMode.UiCommon
{
    /// <summary>
    /// Ce que seul l'éditeur sait dire des UXML et USS : erreurs et avertissements d'import, puis de création.
    /// Les fichiers sont listés sur le disque, car un fichier dont l'import échoue manque à la base d'assets.
    /// </summary>
    public sealed class UiImportTests
    {
        private const string Folder = "Assets/RpgEmpire/Content/UI";

        private static IEnumerable<string> Templates() => Files("*.uxml");

        private static IEnumerable<string> Styles() => Files("*.uss");

        private static IEnumerable<string> Images() => Files("*.png").Concat(Files("*.jpg"));

        [TestCaseSource(nameof(Templates))]
        public void Template_ImportsAndInstantiatesWithoutMessage(string path)
        {
            var template = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path);
            Assert.That(template != null, Is.True, "import échoué");
            Assert.That(template!.importedWithErrors, Is.False, "erreurs d'import");
            Assert.That(template.importedWithWarnings, Is.False, "avertissements d'import");

            var messages = new List<string>();
            void Record(string message, string stackTrace, LogType type) => messages.Add(message);
            Application.logMessageReceived += Record;
            try
            {
                template.Instantiate();
            }
            finally
            {
                Application.logMessageReceived -= Record;
            }

            Assert.That(messages, Is.Empty);
        }

        [TestCaseSource(nameof(Styles))]
        public void Style_ImportsWithoutMessage(string path)
        {
            var style = AssetDatabase.LoadAssetAtPath<StyleSheet>(path);
            Assert.That(style != null, Is.True, "import échoué");
            Assert.That(style!.importedWithErrors, Is.False, "erreurs d'import");
            Assert.That(style.importedWithWarnings, Is.False, "avertissements d'import");
        }

        /// <summary>L'USS n'accepte qu'une texture 2D, et l'image doit garder ses pixels.</summary>
        [TestCaseSource(nameof(Images))]
        public void Image_ImportsAsAnUntouchedTexture2D(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            Assert.That(texture, Is.InstanceOf<Texture2D>(), $"{path} : forme");

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            Assert.That((texture.width, texture.height), Is.EqualTo((width, height)), $"{path} : taille");
            Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Point), $"{path} : lissage");
            Assert.That(texture.mipmapCount, Is.EqualTo(1), $"{path} : versions réduites");
        }

        private static IEnumerable<string> Files(string pattern) =>
            Directory.Exists(Folder)
                ? Directory.GetFiles(Folder, pattern, SearchOption.AllDirectories)
                    .Select(path => path.Replace('\\', '/'))
                : Enumerable.Empty<string>();
    }
}
