using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Domain.Shadows;
using RpgEmpire.Editor.Map.Planning;
using RpgEmpire.Tiled;
using Import = RpgEmpire.Editor.Map.Planning.MapImport;

namespace RpgEmpire.Tests.EditMode.MapImport
{
    public sealed class ReliefImportTests
    {
        private static readonly byte[] Solid = { 255 };
        private static readonly byte[] Cutout = { 0, 255 };
        private static readonly byte[] Glass = { 128 };
        private static readonly byte[] Mixed = { 0, 128, 255 };

        [TestCase("floor", new byte[] { 255 }, DecorSurface.Decor)]
        [TestCase("wall", new byte[] { 0, 255 }, DecorSurface.Decor)]
        [TestCase("floor", new byte[] { 128 }, DecorSurface.BlendedBelow)]
        [TestCase("floor", new byte[] { 128, 255 }, DecorSurface.Decor, DecorSurface.BlendedBelow)]
        [TestCase("water", new byte[] { 128, 255 }, DecorSurface.Decor, DecorSurface.BlendedBelow)]
        public void SplitsEachTileByMaterial(string kind, byte[] alphas, params DecorSurface[] expected)
        {
            Import import = Build(SampleMap.Create("1,0,0,0"), SampleMap.Surveys(new[] { kind }), alphas);

            Assert.That(import.Blocks.Select(block => block.Surface), Is.EqualTo(expected));
            Assert.That(import.Blocks.Select(block => block.Vertices.Count), Is.All.EqualTo(4));
        }

        [Test]
        public void KeepsTheReliefMeshAsItIs()
        {
            // Tuile 1 retournée horizontalement, sur un mur au-dessus d'un sol de niveau 3.
            TiledMap map = SampleMap.Create(
                "", SampleMap.NoObjects, ("sol", "1,1,1,1"), ("toit-1", "0,2147483650,0,0"));
            MapSurveys surveys = SampleMap.Surveys(new[] { "floor", "wall" }, "'33','33'");
            TileAtlas atlas = SampleMap.BuildAtlas(map, (_, id) => SampleMap.Pixels(id, id == 0 ? Solid : Cutout));
            ReliefPlan relief = ReliefPlan.Create(map, atlas, surveys);
            Import import = Import.Build(map, surveys, (_, id) => SampleMap.Pixels(id, id == 0 ? Solid : Cutout));

            BlockGeometry block = import.Blocks.Single();
            ReliefMeshPart part = relief.Blocks.Single().Parts.Single();
            Assert.That(block.Vertices.Select(v => v.Position), Is.EqualTo(part.Positions));
            Assert.That(block.Vertices.Select(v => v.Normal), Is.EqualTo(part.Normals));
            Assert.That(block.Vertices.Select(v => v.TilePosition), Is.EqualTo(part.TilePositions));
            Assert.That(block.Vertices.Select(v => v.DepthOffset), Is.EqualTo(part.DepthOffsets));
            Assert.That(block.Triangles, Is.EqualTo(part.Indices));

            DecorVertex[] wall = block.Vertices.Skip(16).ToArray();
            Assert.That(wall.Select(v => v.Tile.Frames[0]), Is.All.EqualTo(1));
            Assert.That(wall.Select(v => (v.TilePosition.X, v.TilePosition.Y)),
                Is.EqualTo(new[] { (1f, 0f), (1f, 1f), (0f, 1f), (0f, 0f) }));
            Assert.That(wall[0].Position.Y, Is.EqualTo(3f + DepthOrder.Lift(1)));
            Assert.That(wall[1].Position.Y, Is.EqualTo(4f + DepthOrder.Lift(1)));
            Assert.That(wall[1].Position.Y + wall[1].DepthOffset, Is.EqualTo(DepthOrder.TileLevel(1, true)));
        }

        [Test]
        public void DrawsBlendedTilesInLayerOrder()
        {
            TiledMap map = SampleMap.Create(
                "", SampleMap.NoObjects, ("sol-1", "2,3,0,0"), ("sol-2", "1,0,0,0"), ("sol-3", "2,0,0,0"));
            Import import = Import.Build(
                map, SampleMap.Surveys(new[] { "floor", "water", "prop" }),
                (_, id) => SampleMap.Pixels(100 * id, Glass));

            BlockGeometry blended = import.Blocks.Single();
            Assert.That(blended.Surface, Is.EqualTo(DecorSurface.BlendedBelow));
            Assert.That(
                blended.Vertices.Where((v, i) => i % 4 == 0 && v.Position.X == 0f).Select(v => v.Tile.Frames[0]),
                Is.EqualTo(new[] { 1, 0, 1 }));
        }

        /// <summary>L'ombre ovale des personnages se dessine entre ces deux maillages.</summary>
        [Test]
        public void SplitsBlendedTilesAroundTheCharacters()
        {
            TiledMap map = SampleMap.Create(
                "", SampleMap.NoObjects, ("sol", "1,1,1,1"), ("deco-1", "2,2,0,0"), ("toit-1", "0,2,2,0"));
            Import import = Import.Build(
                map, SampleMap.Surveys(new[] { "floor", "overlay" }),
                (_, id) => SampleMap.Pixels(id, id == 0 ? Solid : Glass));

            Assert.That(
                import.Blocks.Select(block => (block.Surface, block.Vertices.Count)),
                Is.EqualTo(new[]
                {
                    (DecorSurface.Decor, 16), (DecorSurface.BlendedBelow, 8), (DecorSurface.BlendedAbove, 8),
                }));
            Assert.That(Levels(import.Blocks[1]), Is.All.EqualTo(DepthOrder.TileLevel(1, false)));
            Assert.That(Levels(import.Blocks[2]), Is.All.EqualTo(DepthOrder.TileLevel(2, true)));
        }

        [Test]
        public void KeepsTheForestVeilAndRemovesPaintedShadows()
        {
            TiledMap map = SampleMap.Create("", SampleMap.NoObjects, ("sol", "1,1,1,1"), ("toit-1", "0,0,2,2"));
            MapSurveys surveys = SampleMap.Surveys(
                new[] { "floor", "shadow" }, veil: "'toit-1':[[1,0,1,1,0]],'toit-2':[[0,0,1,1,0]]");
            Import import = Import.Build(map, surveys, (_, id) => SampleMap.Pixels(id, id == 0 ? Solid : Glass));

            BlockGeometry veil = import.Blocks.Single(block => block.Surface == DecorSurface.BlendedAbove);
            Assert.That(veil.Vertices.Count, Is.EqualTo(4));
            Assert.That(veil.Vertices[0].Position.X, Is.EqualTo(1f));
            Assert.That(Levels(veil), Is.All.EqualTo(DepthOrder.TileLevel(1, true)));
            Assert.That(import.Report.ToMarkdown(),
                Does.Contain("1 tuiles d'ombre peinte gardées").And.Contain("1 tuiles d'ombre peinte, remplacées"));
        }

        /// <summary>Halo de l'arbre lumineux, et poses d'ombre qui gardent leur dessin.</summary>
        [TestCase("rien", "", 0)]
        [TestCase("translucide", "", 1)]
        [TestCase("rien", "'toit-1':[[1,1,'A',1]]", 1)]
        public void DrawsAShadowTileWhereSomethingRemains(string rest, string kept, int drawn)
        {
            MapSurveys surveys = SampleMap.Surveys(
                new[] { "canopy", "shadow" },
                painted: $"'tuiles':{{'A':{{'1':{{'reste':'{rest}','pixels':[0,1]}}}}}},'exceptions':{{{kept}}}");
            Import import = Build(SampleMap.Create("1,2,0,0", layer: "toit-1"), surveys, Solid);

            // La tuile de gauche s'arrête à x = 1 : au-delà, seuls les deux sommets de droite de l'ombre.
            Assert.That(
                import.Blocks.Where(block => block.Surface == DecorSurface.Decor)
                    .SelectMany(block => block.Vertices).Count(vertex => vertex.Position.X > 1),
                Is.EqualTo(drawn * 2));
        }

        [Test]
        public void ErasesShadowsPaintedInTilesExceptWhereListed()
        {
            // Pixels numérotés depuis le haut : 1 est en haut à droite, 2 en bas à gauche.
            MapSurveys surveys = SampleMap.Surveys(
                new[] { "canopy" },
                painted: "'tuiles':{'A':{'0':{'reste':'translucide','pixels':[1,1],'halo':[2,1,57]}}},"
                    + "'exceptions':{'toit-1':[[1,1,'A',0]]}");
            TiledMap map = SampleMap.Create("1,1,0,0", layer: "toit-1");
            Import import = Import.Build(map, surveys, (_, id) => SampleMap.Pixels(9, 255));

            AtlasTile erased = import.Blocks.First(b => b.Surface == DecorSurface.Decor).Vertices[0].Tile;
            Assert.That(import.Atlas.TryGetTile(0, 0, out AtlasTile? tile), Is.True);
            Assert.That(erased, Is.SameAs(tile));
            Assert.That(erased.Opacity, Is.EqualTo(TileOpacity.Blended));
            byte[] image = import.Atlas.ToImage();
            byte[] Pixel(int x, int y) => image.Skip(((y * import.Atlas.Width) + x) * 4).Take(4).ToArray();
            Assert.That(Pixel(0, 0), Is.EqualTo(new byte[] { 255, 144, 0, 57 }));
            Assert.That(Pixel(1, 0), Is.EqualTo(new byte[] { 9, 0, 0, 255 }));
            Assert.That(Pixel(1, 1), Is.EqualTo(new byte[] { 0, 0, 0, 0 }));

            AtlasTile kept = import.Blocks.First(b => b.Surface == DecorSurface.Decor).Vertices[4].Tile;
            Assert.That(kept.Opacity, Is.EqualTo(TileOpacity.Opaque));
            Assert.That(import.Atlas.Count, Is.EqualTo(2));
        }

        [Test]
        public void EmissionFollowsTheAtlas()
        {
            // Trois tuiles de mêmes pixels : éteinte, toujours allumée, allumée la nuit.
            MapSurveys surveys = SampleMap.Surveys(
                new[] { "prop", "prop", "prop" },
                emissive: "{'tileset':'A','id':1,'cell':0,'activation':'always'},"
                    + "{'tileset':'A','id':2,'cell':1,'activation':'night'}");
            TileAtlas atlas = Import.Build(
                SampleMap.Create("1,2,3,0"), surveys, (_, id) => SampleMap.Pixels(9, 255)).Atlas;

            Assert.That((atlas.Count, atlas.EmissiveCount), Is.EqualTo((3, 2)));
            byte[] emission = atlas.ToEmission();
            Assert.That(emission.Length, Is.EqualTo(atlas.Width * atlas.Height * 2));
            byte[] Row(int y, int channel) => Enumerable.Range(0, 6)
                .Select(x => emission[(((y * atlas.Width) + x) * 2) + channel]).ToArray();
            Assert.That(Row(0, 0), Is.EqualTo(new byte[] { 0, 0, 10, 11, 0, 0 }));
            Assert.That(Row(1, 0), Is.EqualTo(new byte[] { 0, 0, 12, 13, 0, 0 }));
            Assert.That(Row(0, 1), Is.EqualTo(new byte[] { 0, 0, 0, 0, 20, 21 }));
            Assert.That(Row(1, 1), Is.EqualTo(new byte[] { 0, 0, 0, 0, 22, 23 }));
        }

        /// <summary>Les hauteurs relevées passent telles quelles au relief, qui les vérifie lui-même.</summary>
        [Test]
        public void ReadsSurveyedConstructions()
        {
            MapSurveys surveys = SampleMap.Surveys(
                new[] { "floor" },
                constructions: "'auvents':[{'x0':5,'x1':7,'pied':2,'niveauPied':0,'hauteur':2,"
                    + "'toit':'pan','toitL1':5}],'batiments':[{'x0':1,'x1':4,'pied':2,'niveauPied':0,'hauteurFacade':2,"
                    + "'toit':'deux-pans-faitage-est-ouest','toitL1':6,'lignesToit':3}],"
                    + "'tours':[{'x0':8,'x1':9,'pied':2,'niveauPied':1,'hauteurFut':4,'sommet':'cone'}],"
                    + "'remparts':[{'x0':0,'x1':9,'l0':10,'l1':12,'niveauPied':0,'hauteur':3,'pied':9}]");

            Assert.That(surveys.Constructions.Count, Is.EqualTo(4));
        }

        /// <summary>Un champ ajouté au relevé et ignoré laisserait la carte fausse sans que rien ne le dise.</summary>
        [TestCase("'auvents':[],'batiments':[],'tours':[],'remparts':[],'halles':[]", "constructions.json", "halles")]
        [TestCase("'auvents':[],'batiments':[{'id':'moulin','etage':2}],'tours':[],'remparts':[]", "moulin", "etage")]
        [TestCase("'auvents':[],'batiments':[],'tours':[{'id':'phare','etage':2}],'remparts':[]", "phare", "etage")]
        [TestCase("'auvents':[],'batiments':[],'tours':[],'remparts':[{'id':'nord','etage':2}]", "nord", "etage")]
        [TestCase("'batiments':[],'tours':[],'remparts':[],'auvents':[{'id':'halle','etage':2}]", "halle", "etage")]
        [TestCase(
            "'batiments':[],'tours':[],'remparts':[],'auvents':[{'id':'halle','x0':5,'x1':7,'pied':2,'niveauPied':0,"
            + "'hauteur':2,'toitL1':5,'toit':'dome'}]",
            "halle", "dome")]
        [TestCase(
            "'auvents':[],'batiments':[],'remparts':[],'tours':[{'id':'phare','x0':8,'x1':9,'pied':2,'niveauPied':1,"
            + "'hauteurFut':4,'sommet':'dome'}]",
            "phare", "dome")]
        public void RejectsUnknownConstructionFields(string constructions, string place, string field)
        {
            Assert.That(
                () => SampleMap.Surveys(new[] { "floor" }, constructions: constructions),
                Throws.TypeOf<InvalidDataException>()
                    .With.Message.Contains(place).And.Message.Contains("« " + field + " »"));
        }

        [Test]
        public void RejectsUnknownReliefFields()
        {
            Assert.That(
                () => SampleMap.Surveys(new[] { "floor" }, levels: "'00','00'],'pentes':["),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("« pentes »"));
        }

        [Test]
        public void RejectsUnknownFieldsInTheOtherSurveys()
        {
            string[] floor = { "floor" };
            Rejects(() => SampleMap.Surveys(new[] { "floor','etage':'2" }), "A, tuile 0");
            Rejects(() => SampleMap.Surveys(floor, objects: "{'id':'lampe','etage':2}"), "lampe");
            Rejects(() => SampleMap.Surveys(floor, objects: Lamp("toit").Replace("'dx':0", "'etage':2")), "tuiles, 0");
            Rejects(
                () => SampleMap.Surveys(floor, objects: Lamp("toit").Replace("'x':0", "'etage':2")), "occurrences, 0");
            Rejects(() => SampleMap.Surveys(floor, objects: "],'etage':["), "objets.json");
            Rejects(() => SampleMap.Surveys(floor, veil: "},'etage':{"), "ombres-ambiantes.json");
            Rejects(() => SampleMap.Surveys(floor, painted: "'tuiles':{},'exceptions':{},'etage':2"), "ombres-peintes");
            Rejects(
                () => SampleMap.Surveys(floor, painted: "'tuiles':{'A':{'7':{'etage':2}}},'exceptions':{}"), "A, 7");
            Rejects(() => SampleMap.Surveys(floor, emissive: "],'etage':["), "emissif.json");
            Rejects(() => SampleMap.Surveys(floor, emissive: "{'id':3,'etage':2}"), "tiles, 3");

            static void Rejects(TestDelegate read, string place) => Assert.That(
                read,
                Throws.TypeOf<InvalidDataException>()
                    .With.Message.Contains(place).And.Message.Contains("« etage »"));
        }

        [Test]
        public void RejectsAnUnknownShadowRemainder()
        {
            Assert.That(
                () => SampleMap.Surveys(new[] { "shadow" }, painted: "'tuiles':{'A':{'0':{'reste':'flou'}}}"),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("A, 0").And.Message.Contains("flou"));
        }

        [Test]
        public void RejectsAnUnknownPose()
        {
            Assert.That(
                () => SampleMap.Surveys(new[] { "prop", "prop" }, objects: Lamp("penche")),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("lampe").And.Message.Contains("penche"));
        }

        [Test]
        public void ReportsTilesWithoutKind()
        {
            Import import = Build(SampleMap.Create("1,3,0,0"), SampleMap.Surveys(new[] { "floor" }), Solid);

            Assert.That(import.Report.ToMarkdown(), Does.Contain("sans nature connue, posées à plat (1) : A:2."));
        }

        [Test]
        public void ShadowVolumesKeepTheirShapeAndAvoidTransparentTiles()
        {
            const string volumes = "ombres 1 20\nb 0 1\ns 0 -2 21\ns 0 1 21\ns 1.5 1 21\nt 0 1 2\n";
            Import import = Import.Build(
                SampleMap.Create("1,2,0,0"), SampleMap.Surveys(new[] { "prop", "floor" }, volumes: volumes),
                (_, id) => SampleMap.Pixels(id, id == 0 ? Mixed : Solid));

            BlockGeometry block = import.Blocks.Single(item => item.Surface == DecorSurface.ShadowCaster);
            Assert.That((block.Column, block.Line), Is.EqualTo((0, 1)));
            Assert.That(block.Triangles, Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(block.Vertices.Select(v => (v.Position.X, v.Position.Y, v.Position.Z)),
                Is.EqualTo(new[] { (0f, -2f, 21f), (0f, 1f, 21f), (1.5f, 1f, 21f) }));
            Assert.That(block.Vertices.Select(v => v.Tile.Opacity), Is.All.EqualTo(TileOpacity.Opaque));
            Assert.That(block.Vertices.Select(v => (v.Normal.X, v.Normal.Y, v.Normal.Z)), Is.All.EqualTo((0f, 0f, 0f)));
        }

        [TestCase(0, "1,2,0,0", new[] { 0, 1 }, 0f)]
        [TestCase(1, "2,1,0,0", new[] { 1, 0 }, 1f)]
        public void ShadowPlatesShowTheObject(int mirrored, string cells, int[] expectedTiles, float expectedU)
        {
            Import import = Build(
                SampleMap.Create(cells),
                SampleMap.Surveys(
                    new[] { "prop", "prop" }, objects: Lamp("debout"),
                    volumes: $"ombres 1 20\nb 0 0\np lampe 0 0.25 0.75 2 1 {mirrored}\n"),
                Cutout);

            BlockGeometry block = import.Blocks.Single(item => item.Surface == DecorSurface.ShadowCaster);
            DecorVertex[] corners = block.Vertices.Where((_, i) => i % 4 == 0).OrderBy(v => v.Position.X).ToArray();
            Assert.That(corners.Select(v => (v.Position.X, v.Position.Y, v.Position.Z)),
                Is.EqualTo(new[] { (0f, 0.25f, 0.75f), (1f, 0.25f, 0.75f) }));
            Assert.That(corners.Select(v => v.Tile.Frames[0]), Is.EqualTo(expectedTiles));
            Assert.That(corners.Select(v => v.TilePosition.X), Is.All.EqualTo(expectedU));
        }

        [Test]
        public void AShadowPlateMayBeASingleTile()
        {
            MapSurveys surveys = SampleMap.Surveys(
                new[] { "prop", "prop" }, volumes: "ombres 1 20\nb 0 0\np A:1 3 0.5 7 1 1 0\n");
            Import import = Build(SampleMap.Create("1,2,0,0"), surveys, Cutout);

            BlockGeometry block = import.Blocks.Single(item => item.Surface == DecorSurface.ShadowCaster);
            Assert.That(block.Vertices.Select(v => v.Tile.Frames[0]), Is.EqualTo(new[] { 1, 1, 1, 1 }));
            Assert.That(block.Vertices[0].Position.X, Is.EqualTo(3f));
        }

        [TestCase("banc")]
        [TestCase("A:x")]
        public void RejectsAPlateWithoutItsObject(string id)
        {
            MapSurveys surveys = SampleMap.Surveys(
                new[] { "prop" }, volumes: $"ombres 1 20\nb 0 0\np {id} 0 0 0 1 1 0\n");

            Assert.That(() => Build(SampleMap.Create("1,0,0,0"), surveys, Solid),
                Throws.ArgumentException.With.Message.Contains(id));
        }

        [Test]
        public void RejectsAPlateWhoseTileIsNotOnTheMap()
        {
            MapSurveys surveys = SampleMap.Surveys(
                new[] { "prop", "prop" }, volumes: "ombres 1 20\nb 0 0\np A:1 0 0 0 1 1 0\n");

            Assert.That(() => Build(SampleMap.Create("1,0,0,0"), surveys, Solid),
                Throws.TypeOf<InvalidDataException>().With.Message.Contains("A:1"));
        }

        [TestCase(new byte[] { 0, 255 })]
        [TestCase(new byte[] { 0, 128, 255 })]
        public void RoofObjectsCastTheirOwnShadow(byte[] alphas)
        {
            Import import = Build(
                SampleMap.Create("1,2,0,0"), SampleMap.Surveys(new[] { "prop", "prop" }, objects: Lamp("toit")),
                alphas);

            BlockGeometry decor = import.Blocks.Single(item => item.Surface == DecorSurface.Decor);
            BlockGeometry shadow = import.Blocks.Single(item => item.Surface == DecorSurface.ShadowCaster);
            Assert.That(shadow.Vertices.Count, Is.EqualTo(8));
            for (int i = 0; i < shadow.Vertices.Count; i++)
            {
                Point3 seen = decor.Vertices[i].Position;
                Point3 cast = shadow.Vertices[i].Position;
                Assert.That(cast.X - seen.X, Is.EqualTo(0.5f * SunGeometry.DefaultSetback).Within(1e-5f));
                Assert.That(cast.Y - seen.Y, Is.EqualTo(-SunGeometry.DefaultSetback).Within(1e-5f));
                Assert.That(cast.Z - seen.Z, Is.EqualTo(SunGeometry.DefaultSetback).Within(1e-5f));
            }
        }

        /// <summary>La cheminée, à gauche, projette ; sa fumée, à droite, non.</summary>
        [Test]
        public void SmokeCastsNoShadow()
        {
            Import import = Import.Build(
                SampleMap.Create("1,2,0,0"), SampleMap.Surveys(new[] { "prop", "prop" }, objects: Lamp("toit")),
                (_, id) => SampleMap.Pixels(id, id == 0 ? new byte[] { 0, 255 } : new byte[] { 0, 128 }));

            BlockGeometry shadow = import.Blocks.Single(item => item.Surface == DecorSurface.ShadowCaster);
            float setback = 0.5f * SunGeometry.DefaultSetback;
            Assert.That(shadow.Vertices.Count, Is.EqualTo(4));
            Assert.That(shadow.Vertices.Min(vertex => vertex.Position.X), Is.EqualTo(setback).Within(1e-5f));
            Assert.That(shadow.Vertices.Max(vertex => vertex.Position.X), Is.EqualTo(1f + setback).Within(1e-5f));
        }

        private static Import Build(TiledMap map, MapSurveys surveys, byte[] alphas) =>
            Import.Build(map, surveys, (_, id) => SampleMap.Pixels(id, alphas));

        /// <summary>Motif de deux tuiles côte à côte, posé en haut de la carte.</summary>
        private static string Lamp(string pose) =>
            $"{{'id':'lampe','pose':'{pose}','largeur':2,'hauteur':1,'piedsPx':0,"
            + "'tuiles':[{'dx':0,'dy':0,'tuiles':['A:0']},"
            + "{'dx':1,'dy':0,'tuiles':['A:1']}],'occurrences':[{'x':0,'y':0,'ligne':1}]}";

        private static float[] Levels(BlockGeometry block) =>
            block.Vertices.Select(vertex => vertex.Position.Y + vertex.DepthOffset).ToArray();
    }
}
