using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Audio
{
    /// <summary>Le jeu livre les échantillons exacts des WAV : sans réglage, Unity les compresse avec perte.</summary>
    public sealed class ClipImportTests
    {
        private const string Folder = "Assets/RpgEmpire/Content";

        private static readonly string[] SoundExtensions = { ".wav", ".aif", ".aiff", ".flac", ".mp3", ".ogg" };

        private static IEnumerable<string> Clips() =>
            Directory.Exists(Folder)
                ? Directory.GetFiles(Folder, "*", SearchOption.AllDirectories)
                    .Where(path => SoundExtensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
                    .Select(path => path.Replace('\\', '/'))
                : Enumerable.Empty<string>();

        [TestCaseSource(nameof(Clips))]
        public void Clip_IsNeverCompressed(string path)
        {
            Assert.That(Path.GetExtension(path), Is.EqualTo(".wav"), "fichier d'origine sans perte");

            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            Assert.That(settings.compressionFormat, Is.EqualTo(AudioCompressionFormat.PCM), "compression");
            Assert.That(
                settings.sampleRateSetting, Is.EqualTo(AudioSampleRateSetting.PreserveSampleRate), "fréquence");
            Assert.That(importer.forceToMono, Is.False, "stéréo");
            Assert.That(importer.ContainsSampleSettingsOverride("Standalone"), Is.False, "réglage propre à Windows");
        }
    }
}
