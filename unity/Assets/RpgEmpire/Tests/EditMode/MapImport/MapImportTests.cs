using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RpgEmpire.Editor.Map.Planning;
using RpgEmpire.Tiled;
using Import = RpgEmpire.Editor.Map.Planning.MapImport;

namespace RpgEmpire.Tests.EditMode.MapImport
{
    public sealed class MapImportTests
    {
        private const string Animated =
            "<tile id='1'><animation><frame tileid='1' duration='100'/><frame tileid='2' duration='100'/>"
            + "<frame tileid='1' duration='100'/></animation></tile>";

        [Test]
        public void KeepsOnlyPlacedTilesAndTheirFrames()
        {
            TiledMap map = SampleMap.Create("1,2,0,1", Animated);
            TileAtlas atlas = SampleMap.BuildAtlas(map, UniquePixels);

            // Tuile 0, puis animation 1, 2, 1 ; la tuile 3 n'est pas posée.
            Assert.That((atlas.Count, atlas.DistinctTileCount), Is.EqualTo((3, 2)));
            AtlasTile still = Tile(atlas, map, 0, 1);
            Assert.That(still.Frames, Is.EqualTo(new[] { 0 }));
            Assert.That(still.FrameDurationMs, Is.Zero);
            AtlasTile animated = Tile(atlas, map, 1, 1);
            Assert.That(animated.Frames, Is.EqualTo(new[] { 1, 2, 1 }));
            Assert.That(animated.FrameDurationMs, Is.EqualTo(100));
        }

        [Test]
        public void MergesTilesWithTheSamePixels()
        {
            TiledMap map = SampleMap.Create("1,2,3,4");
            TileAtlas atlas = SampleMap.BuildAtlas(map, (_, id) => SampleMap.Pixels(id % 2, 255));

            Assert.That(atlas.Count, Is.EqualTo(2));
            Assert.That(Tile(atlas, map, 0, 0).Frames, Is.EqualTo(Tile(atlas, map, 0, 1).Frames));
            Assert.That(Tile(atlas, map, 1, 0).Frames, Is.EqualTo(Tile(atlas, map, 1, 1).Frames));
        }

        [Test]
        public void NumbersAtlasTilesFromTheTopLeft()
        {
            TileAtlas atlas = SampleMap.BuildAtlas(SampleMap.Create("1,2,0,0", ""), UniquePixels);
            byte[] image = atlas.ToImage();

            Assert.That((atlas.Width, atlas.Height), Is.EqualTo((128, 2)));
            Assert.That(
                new[] { 0, 1, 2, 3, 4 }.Select(x => image[x * 4]), Is.EqualTo(new byte[] { 10, 10, 11, 11, 0 }));
        }

        [Test]
        public void SkipsInvisibleTilesAndFlagsPartialAlpha()
        {
            TiledMap map = SampleMap.Create("1,2,3,0", "");
            var alphas = new byte[] { 0, 128, 255 };
            TileAtlas atlas = SampleMap.BuildAtlas(map, (_, id) => SampleMap.Pixels(1, alphas[id]));

            Assert.That(atlas.TryGetTile(0, 0, out _), Is.False);
            Assert.That(Tile(atlas, map, 1, 1).HasPartialAlpha, Is.True);
            Assert.That(Tile(atlas, map, 0, 0).HasPartialAlpha, Is.False);
        }

        [Test]
        public void RejectsAnimationsTheShaderCannotPlay()
        {
            string uneven = Animated.Replace("tileid='2' duration='100'", "tileid='2' duration='50'");
            string tooLong = "<tile id='1'><animation>"
                + string.Concat(Enumerable.Repeat("<frame tileid='1' duration='100'/>", 13)) + "</animation></tile>";
            foreach (string tiles in new[] { uneven, tooLong })
            {
                Assert.That(
                    () => SampleMap.BuildAtlas(SampleMap.Create("2,0,0,0", tiles), UniquePixels),
                    Throws.InstanceOf<InvalidDataException>().With.Message.Contains("tuile 1"));
            }
        }

        [Test]
        public void CutsTilesFromTheImage()
        {
            Tileset tileset = SampleMap.Create("1,0,0,0", "").Tilesets[0].Tileset;
            var pixels = new byte[4 * 4 * 4];
            for (int i = 0; i < 16; i++)
            {
                pixels[i * 4] = (byte)i;
                pixels[i * 4 + 3] = (byte)(i == 15 ? 0 : 255);
            }

            // La tuile 1 est en haut à droite : lignes 2 et 3 depuis le bas, colonnes 2 et 3.
            byte[] tile = new TileImage(4, 4, pixels).ReadTile(tileset, 1);
            Assert.That(tile.Where((_, i) => i % 4 == 0), Is.EqualTo(new byte[] { 10, 11, 14, 0 }));
            Assert.That(
                () => new TileImage(2, 2, new byte[16]).ReadTile(tileset, 1),
                Throws.InstanceOf<InvalidDataException>().With.Message.Contains("a.png"));
        }

        [Test]
        public void WritesObjectsInLogicalCoordinates()
        {
            JObject json = JObject.Parse(MapObjectsJson.Write(SampleMap.Create("0,0,0,0", "", "sol", ""
                + "<objectgroup id='2' name='collision'><object id='1' x='1' y='1' width='2' height='1'/>"
                + "<object id='2' x='0' y='0'><polygon points='0,0 2,0 0,2'/></object></objectgroup>"
                + "<objectgroup id='3' name='mob'><object id='3' name='orc' x='1' y='4'><point/></object></objectgroup>"
                + "<objectgroup id='4' name='zone'><object id='4' name='Forêt' x='0' y='4'>"
                + "<polygon points='0,0 2,0 0,-2'/></object></objectgroup>")));

            Assert.That((int)json["version"]!, Is.EqualTo(1));
            Assert.That(
                json["collisions"]![0]!.ToString(Newtonsoft.Json.Formatting.None),
                Is.EqualTo("{\"id\":1,\"shape\":\"rectangle\",\"minX\":0.5,\"minY\":1,\"maxX\":1.5,\"maxY\":1.5}"));
            Assert.That(
                json["collisions"]![1]!.ToString(Newtonsoft.Json.Formatting.None),
                Is.EqualTo("{\"id\":2,\"shape\":\"polygon\",\"points\":[[0,2],[1,2],[0,1]]}"));
            Assert.That(
                json["monsters"]![0]!.ToString(Newtonsoft.Json.Formatting.None),
                Is.EqualTo("{\"id\":3,\"type\":\"orc\",\"x\":0.5,\"y\":0}"));
            Assert.That((string?)json["zones"]![0]!["name"], Is.EqualTo("Forêt"));
        }

        [TestCase("collision", "<object id='9' x='0' y='0'><point/></object>")]
        [TestCase("mob", "<object id='9' name='dragon' x='0' y='0'><point/></object>")]
        [TestCase("zone", "<object id='9' name='Ville' x='0' y='0' width='2' height='2'/>")]
        public void RejectsUnexpectedObjects(string layer, string item)
        {
            string objects = SampleMap.NoObjects.Replace($"name='{layer}'/>", $"name='{layer}'>{item}</objectgroup>");
            Assert.That(
                () => MapObjectsJson.Write(SampleMap.Create("0,0,0,0", "", "sol", objects)),
                Throws.InstanceOf<InvalidDataException>().With.Message.Contains($"calque {layer}, objet 9"));
        }

        [Test]
        public void ReportsIgnoredLayersAndIsRepeatable()
        {
            TiledMap map = SampleMap.Create(
                "1,2,0,0", Animated, "sol", SampleMap.NoObjects + "<objectgroup id='5' name='notes'/>");
            Import Build() => Import.Build(
                map, SampleMap.Surveys(new[] { "floor", "floor" }),
                _ => new TileImage(4, 4, Enumerable.Repeat((byte)255, 64).ToArray()));

            Import first = Build();
            Import second = Build();
            string report = first.Report.ToMarkdown();
            Assert.That(report, Does.Contain("notes, inconnu"));
            Assert.That(second.Report.ToMarkdown(), Is.EqualTo(report));
            Assert.That(second.ObjectsJson, Is.EqualTo(first.ObjectsJson));
            Assert.That(second.Ground, Is.EqualTo(first.Ground));
        }

        private static AtlasTile Tile(TileAtlas atlas, TiledMap map, int column, int line)
        {
            Assert.That(atlas.TryGetTile(0, map.TileLayers[0][column, line].LocalId, out AtlasTile? tile), Is.True);
            return tile!;
        }

        private static byte[] UniquePixels(Tileset tileset, int id) => SampleMap.Pixels(10 + id, 255);
    }
}
