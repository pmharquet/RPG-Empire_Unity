using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Shadows;

namespace RpgEmpire.Tests.EditMode.Shadows
{
    public sealed class PlateMeshBuilderTests
    {
        private static readonly Dictionary<string, PlateTile[]> Patterns = new Dictionary<string, PlateTile[]>
        {
            ["mannequin"] = new[] { new PlateTile(0, 0, "Smith", 4), new PlateTile(0, 1, "Smith", 9) },
            ["auvent"] = new[] { new PlateTile(0, 0, "Signs", 1), new PlateTile(1, 0, "Decoration", 2) },
        };

        [Test]
        public void Build_MakesOneMeshPerTileset()
        {
            IReadOnlyList<PlateMesh> meshes = PlateMeshBuilder.Build(
                new[] { Plate("mannequin", 3f), Plate("auvent", 5f, 2, 1), Plate("mannequin", 9f) },
                Patterns,
                Everywhere);

            Assert.That(meshes.Select(mesh => mesh.Tileset), Is.EqualTo(new[] { "Decoration", "Signs", "Smith" }));
            Assert.That(meshes.Select(mesh => mesh.Mesh.TriangleCount), Is.EqualTo(new[] { 2, 2, 8 }));
            foreach (PlateMesh mesh in meshes)
            {
                Assert.That(mesh.Texels.Count, Is.EqualTo(mesh.Mesh.Vertices.Count));
                Assert.That(mesh.Mesh.Triangles.Max(), Is.EqualTo(mesh.Mesh.Vertices.Count - 1));
            }
        }

        [Test]
        public void Build_PutsTheTopRowOfThePatternAtTheTop()
        {
            PlateMesh mesh = PlateMeshBuilder.Build(
                new[] { Plate("mannequin", 3f) }, Patterns, Everywhere).Single();

            Assert.That(At(mesh, 3f, 2.5f), Is.EqualTo((0f, 1f, 4)), "haut gauche, tuile du haut");
            Assert.That(At(mesh, 4f, 0.5f), Is.EqualTo((1f, 0f, 9)), "bas droite, tuile du bas");
            Assert.That(mesh.Mesh.Vertices.Select(vertex => vertex.Z), Is.All.EqualTo(7f));
        }

        [Test]
        public void Build_MirrorsColumnsAndTexels()
        {
            IReadOnlyList<PlateMesh> meshes = PlateMeshBuilder.Build(
                new[] { Plate("auvent", 5f, 2, 1, mirrored: true) }, Patterns, Everywhere);

            PlateMesh left = meshes.Single(mesh => mesh.Tileset == "Decoration");
            PlateMesh right = meshes.Single(mesh => mesh.Tileset == "Signs");
            Assert.That(At(left, 5f, 0.5f), Is.EqualTo((1f, 0f, 2)));
            Assert.That(At(left, 6f, 0.5f), Is.EqualTo((0f, 0f, 2)));
            Assert.That(At(right, 6f, 1.5f), Is.EqualTo((1f, 1f, 1)));
        }

        [Test]
        public void Build_AcceptsASingleTileWithoutPattern()
        {
            PlateMesh mesh = PlateMeshBuilder.Build(
                new[] { Plate("Fantasy_Outside_C:217", 3f, 1, 1) }, Patterns, Everywhere).Single();

            Assert.That(mesh.Tileset, Is.EqualTo("Fantasy_Outside_C"));
            Assert.That(mesh.Texels.Select(texel => texel.LocalId), Is.All.EqualTo(217));
        }

        [TestCase("inconnu")]
        [TestCase("Smith:")]
        [TestCase(":4")]
        public void Build_RejectsAnUnknownPattern(string id) =>
            Assert.Throws<ArgumentException>(
                () => PlateMeshBuilder.Build(new[] { Plate(id, 0f) }, Patterns, Everywhere));

        [TestCase(false, 5, 6)]
        [TestCase(true, 6, 5)]
        public void Build_KeepsOnlyTheVariantOnTheMap(bool mirrored, int first, int second)
        {
            // Deux variantes par case. Pied à la ligne 8 : la rangée du haut est à la ligne 9.
            var patterns = new Dictionary<string, PlateTile[]>
            {
                ["tonneaux"] = new[]
                {
                    new PlateTile(0, 0, "Decoration", 1), new PlateTile(0, 0, "Decoration", 2),
                    new PlateTile(1, 1, "Decoration", 3), new PlateTile(1, 1, "Decoration", 4),
                },
            };
            var map = new HashSet<(int Column, int Line, int LocalId)> { (first, 9, 2), (second, 8, 3) };

            PlateMesh mesh = PlateMeshBuilder.Build(
                new[] { new CutoutPlate("tonneaux", 5.02f, 0.96f, 7.04f, 2, 2, mirrored) },
                patterns,
                (column, line, tile) => map.Contains((column, line, tile.LocalId))).Single();

            Assert.That(mesh.Mesh.TriangleCount, Is.EqualTo(4));
            Assert.That(mesh.Texels.Select(texel => texel.LocalId).Distinct(), Is.EqualTo(new[] { 2, 3 }));
            Assert.That(mesh.Mesh.Vertices.Take(4).Min(vertex => vertex.X), Is.EqualTo(first + 0.02f).Within(1e-5));
            Assert.That(mesh.Mesh.Vertices.Take(4).Min(vertex => vertex.Y), Is.EqualTo(1.96f).Within(1e-5));
        }

        [Test]
        public void Build_RejectsAPlateAbsentFromTheMap() =>
            Assert.Throws<ArgumentException>(() => PlateMeshBuilder.Build(
                new[] { Plate("mannequin", 3f) }, Patterns, (column, line, tile) => false));

        private static bool Everywhere(int column, int line, PlateTile tile) => true;

        private static CutoutPlate Plate(
            string id, float x, int width = 1, int height = 2, bool mirrored = false) =>
            new CutoutPlate(id, x, 0.5f, 7f, width, height, mirrored);

        /// <summary>Texel du seul sommet du maillage à cet endroit, un bord commun à deux tuiles exclu.</summary>
        private static (float U, float V, int LocalId) At(PlateMesh mesh, float x, float y)
        {
            int index = Enumerable.Range(0, mesh.Mesh.Vertices.Count)
                .Single(i => mesh.Mesh.Vertices[i].X.Equals(x) && mesh.Mesh.Vertices[i].Y.Equals(y));
            PlateTexel texel = mesh.Texels[index];
            return (texel.U, texel.V, texel.LocalId);
        }
    }
}
