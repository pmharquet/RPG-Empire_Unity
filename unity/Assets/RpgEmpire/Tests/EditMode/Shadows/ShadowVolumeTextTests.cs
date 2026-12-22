using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Shadows;

namespace RpgEmpire.Tests.EditMode.Shadows
{
    public sealed class ShadowVolumeTextTests
    {
        private const string Triangle = "ombres 1 20\nb 2 3\ns 0 0 0\ns 1.5 0 0\ns 0 -2.0417 1\nt 0 1 2\n";

        [Test]
        public void Read_GivesBlocksMeshesAndPlates()
        {
            IReadOnlyList<ShadowBlock> blocks = Read(Triangle + "p tonneau 48.0208 -0.5417 42.0417 1 2 1\nb 4 0\n");

            Assert.That(blocks.Select(block => (block.Column, block.Row)), Is.EqualTo(new[] { (2, 3), (4, 0) }));
            Assert.That(blocks[0].Mesh.Vertices[2], Is.EqualTo(new ShadowVertex(0f, -2.0417f, 1f)));
            Assert.That(blocks[0].Mesh.Triangles, Is.EqualTo(new[] { 0, 1, 2 }));
            CutoutPlate plate = blocks[0].Plates.Single();
            Assert.That(plate.ObjectId, Is.EqualTo("tonneau"));
            Assert.That((plate.X, plate.Bottom, plate.Z), Is.EqualTo((48.0208f, -0.5417f, 42.0417f)));
            Assert.That((plate.Width, plate.Height, plate.Mirrored), Is.EqualTo((1, 2, true)));
            Assert.That(blocks[1].Mesh.Vertices, Is.Empty);
        }

        [TestCase("")]
        [TestCase("ombres 2 20\n")]
        [TestCase(Triangle + "t 0 1 3\n")]
        [TestCase(Triangle + "s 0 0\n")]
        [TestCase(Triangle + "x 1\n")]
        public void Read_RefusesABrokenFile(string text) =>
            Assert.That(() => Read(text), Throws.InstanceOf<FormatException>());

        [TestCase("ombres 1 20 0\n")]
        [TestCase(Triangle + "b 4 0 0\n")]
        [TestCase(Triangle + "s 0 0 0 0\n")]
        [TestCase(Triangle + "t 0 1 2 0\n")]
        [TestCase(Triangle + "p tonneau 1 0 1 1 2 1 0\n")]
        public void Read_RefusesAnExtraWord(string text) =>
            Assert.That(() => Read(text), Throws.InstanceOf<FormatException>());

        [TestCase("2")]
        [TestCase("oui")]
        public void Read_RefusesAnUnknownMirror(string mirror) =>
            Assert.That(
                () => Read(Triangle + $"p tonneau 1 0 1 1 2 {mirror}\n"),
                Throws.InstanceOf<FormatException>().With.Message.Contains("ligne 7"));

        /// <summary>Après un changement du générateur ou des relevés, réécrire le fichier avec WriteDataFile.</summary>
        [Test]
        public void DataFile_IsWhatTheGeneratorGives()
        {
            ShadowSources sources = SurveyReader.ReadMap(out bool hasObjects);
            if (!hasObjects)
            {
                Assert.Ignore("objets.json absent de cette branche : " + SurveyReader.ObjectsPath);
            }

            string delivered = File.ReadAllText(SurveyReader.VolumesPath).Replace("\r\n", "\n");
            Assert.That(delivered == Write(sources), Is.True, "fichier périmé");
            foreach (ShadowBlock block in Read(delivered))
            {
                ShadowMeshChecks.AssertClosed(block.Mesh, $"bloc {block.Column}, {block.Row}");
            }
        }

        [Test]
        [Explicit("Réécrit Data/ombres/volumes.txt.")]
        public void WriteDataFile()
        {
            ShadowSources sources = SurveyReader.ReadMap(out bool hasObjects);
            Assert.That(hasObjects, Is.True, "objets.json est nécessaire");
            File.WriteAllText(SurveyReader.VolumesPath, Write(sources));
        }

        private static IReadOnlyList<ShadowBlock> Read(string text) => ShadowVolumeText.Read(new StringReader(text));

        private static string Write(ShadowSources sources)
        {
            var writer = new StringWriter();
            ShadowVolumeText.Write(writer, ShadowVolumeGenerator.Generate(sources));
            return writer.ToString();
        }
    }
}
