using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using RpgEmpire.Tiled;

namespace RpgEmpire.Tests.EditMode.Tiled
{
    public sealed class TiledReaderTests
    {
        private const string MapPath = "cartes/test.tmx";
        private const string TilesetPath = "images/a.tsx";

        private const string TilesetHeader =
            "<tileset version='1.10' name='A' tilewidth='48' tileheight='48' tilecount='6' columns='3'>";

        private const string Image = "<image source='a.png' width='144' height='96'/>";

        private const string Reference = "<tileset firstgid='1' source='../images/a.tsx'/>";

        [Test]
        public void DecodesTilesFromTheBottomUp()
        {
            TiledMap map = ReadMap(Reference + Layer("1,2,0,\n4,0,6"));

            TileLayer layer = map.GetTileLayer("sol");
            Assert.That(layer[0, 1].LocalId, Is.EqualTo(0));
            Assert.That(layer[1, 1].LocalId, Is.EqualTo(1));
            Assert.That(layer[2, 1].IsEmpty, Is.True);
            Assert.That(layer[2, 1].TilesetIndex, Is.EqualTo(-1));
            Assert.That(layer[0, 0].LocalId, Is.EqualTo(3));
            Assert.That(
                layer.EnumerateTiles().Select(tile => (tile.Column, tile.Line, tile.Tile.LocalId)),
                Is.EqualTo(new[] { (0, 1, 0), (1, 1, 1), (0, 0, 3), (2, 0, 5) }));
        }

        [Test]
        public void PicksTheRightTileset()
        {
            TiledMap map = ReadMap(
                Reference + "<tileset firstgid='11' source='../images/a.tsx'/>" + Layer("6,11,16,0,0,0"));

            TileLayer layer = map.TileLayers[0];
            Assert.That(
                layer.EnumerateTiles().Select(tile => (tile.Tile.TilesetIndex, tile.Tile.LocalId)),
                Is.EqualTo(new[] { (0, 5), (1, 0), (1, 5) }));
        }

        [TestCase(0x00000002u, TileFlip.None)]
        [TestCase(0x80000002u, TileFlip.Horizontal)]
        [TestCase(0x40000002u, TileFlip.Vertical)]
        [TestCase(0x20000002u, TileFlip.Diagonal)]
        [TestCase(0xE0000002u, TileFlip.Horizontal | TileFlip.Vertical | TileFlip.Diagonal)]
        public void DecodesFlipBits(uint gid, TileFlip expected)
        {
            TileRef tile = ReadMap(Reference + Layer(gid + ",0,0,0,0,0")).TileLayers[0][0, 1];

            Assert.That(tile.LocalId, Is.EqualTo(1));
            Assert.That(tile.Flip, Is.EqualTo(expected));
        }

        // Image source : A en haut à gauche, B en haut à droite, C en bas à droite, D en bas à gauche.
        // Attendu : coins affichés, dans le même ordre.
        [TestCase(TileFlip.None, "ABCD")]
        [TestCase(TileFlip.Horizontal, "BADC")]
        [TestCase(TileFlip.Vertical, "DCBA")]
        [TestCase(TileFlip.Horizontal | TileFlip.Vertical, "CDAB")]
        [TestCase(TileFlip.Diagonal, "ADCB")]
        [TestCase(TileFlip.Diagonal | TileFlip.Horizontal, "DABC")]
        [TestCase(TileFlip.Diagonal | TileFlip.Vertical, "BCDA")]
        [TestCase(TileFlip.Diagonal | TileFlip.Horizontal | TileFlip.Vertical, "CBAD")]
        public void MapsCornersForEveryOrientation(TileFlip flip, string expected)
        {
            TileCorners corners = flip.SourceCorners();

            string actual = string.Concat(
                new[] { corners.TopLeft, corners.TopRight, corners.BottomRight, corners.BottomLeft }.Select(CornerName));
            Assert.That(actual, Is.EqualTo(expected));
        }

        [Test]
        public void ComputesUvsFromTheBottomOfTheImage()
        {
            Tileset tileset = ReadMap(Reference).Tilesets[0].Tileset;

            TiledRect rect = tileset.GetPixelRect(1);
            Assert.That((rect.X, rect.Y, rect.Width, rect.Height), Is.EqualTo((48d, 48d, 48d, 48d)));

            TileCorners plain = tileset.GetUvs(1, TileFlip.None);
            AssertPoint(plain.BottomLeft, 1 / 3d, 0.5);
            AssertPoint(plain.TopRight, 2 / 3d, 1);

            // Rotation horaire : le coin haut gauche affiche le coin bas gauche de l'image.
            TileCorners rotated = tileset.GetUvs(1, TileFlip.Diagonal | TileFlip.Horizontal);
            AssertPoint(rotated.TopLeft, 1 / 3d, 0.5);
            AssertPoint(rotated.BottomRight, 2 / 3d, 1);
            Assert.That(() => tileset.GetPixelRect(6), Throws.InstanceOf<System.ArgumentOutOfRangeException>());
        }

        [Test]
        public void ReadsTilesetPathsAnimationsAndProperties()
        {
            const string Tiles =
                "<tile id='2'><properties><property name='solide' type='bool' value='true'/></properties>"
                + "<animation><frame tileid='2' duration='400'/><frame tileid='5' duration='100'/></animation></tile>"
                + "<wangsets><wangset name='w' type='corner' tile='-1'/></wangsets>";
            Tileset tileset = ReadMap(Reference, TilesetHeader + Image + Tiles + "</tileset>").Tilesets[0].Tileset;

            Assert.That(tileset.Path, Is.EqualTo("images/a.tsx"));
            Assert.That(tileset.ImagePath, Is.EqualTo("images/a.png"));
            TileAnimation animation = tileset.Animations[2];
            Assert.That(
                animation.Frames.Select(frame => (frame.LocalId, frame.DurationMs)),
                Is.EqualTo(new[] { (2, 400), (5, 100) }));
            Assert.That(animation.TotalDurationMs, Is.EqualTo(500));
            Assert.That(tileset.TileProperties[2].Get<bool>("solide"), Is.True);
        }

        [Test]
        public void ConvertsObjectsToLogicalCoordinates()
        {
            TiledMap map = ReadMap(Objects(
                "<object id='1' x='48' y='24' width='96' height='48'/>"
                + "<object id='2' x='0' y='48' width='24' height='48'><ellipse/></object>"
                + "<object id='3' name='zone' x='48' y='48'><polygon points='0,0 48,0 0,-24'/></object>"
                + "<object id='4' name='orc' visible='0' x='72' y='72'><point/></object>"));

            IReadOnlyList<TiledObject> objects = map.GetObjectLayer("objets").Objects;
            Assert.That(objects.Select(o => o.Shape), Is.EqualTo(new[]
            {
                TiledShape.Rectangle, TiledShape.Ellipse, TiledShape.Polygon, TiledShape.Point,
            }));
            AssertRect(objects[0].Bounds, 1, 0.5, 2, 1);
            AssertRect(objects[1].Bounds, 0, 0, 0.5, 1);
            AssertRect(objects[2].Bounds, 1, 1, 1, 0.5);
            Assert.That(objects[2].Vertices, Is.EqualTo(new[]
            {
                new TiledVector(1, 1), new TiledVector(2, 1), new TiledVector(1, 1.5),
            }));
            AssertRect(objects[3].Bounds, 1.5, 0.5, 0, 0);
            Assert.That(objects[3].Name, Is.EqualTo("orc"));
            Assert.That(objects[3].Visible, Is.False);
            Assert.That(objects[0].Name, Is.Empty);
        }

        [Test]
        public void ReadsTypedProperties()
        {
            TiledProperties properties = ReadMap(
                "<properties><property name='a' value='texte'/><property name='b' type='int' value='-3'/>"
                + "<property name='c' type='float' value='1.5'/><property name='d' type='bool' value='false'/>"
                + "<property name='e'>deux\nlignes</property></properties>").Properties;

            Assert.That(properties.Count, Is.EqualTo(5));
            Assert.That(properties.Get<string>("a"), Is.EqualTo("texte"));
            Assert.That(properties.Get<int>("b"), Is.EqualTo(-3));
            Assert.That(properties.Get<double>("c"), Is.EqualTo(1.5));
            Assert.That(properties.Get<bool>("d"), Is.False);
            Assert.That(properties.Get<string>("e"), Is.EqualTo("deux\nlignes"));
            Assert.That(properties.TryGet("z", out string? _), Is.False);
            Assert.That(() => properties.Get<int>("a"), Throws.InstanceOf<System.InvalidCastException>());
        }

        [TestCase("<group id='1' name='g'/>", "<group id=\"1\" name=\"g\">", "non géré")]
        [TestCase("<imagelayer id='1'/>", "<imagelayer id=\"1\">", "non géré")]
        [TestCase("<tileset firstgid='1' name='x'/>", "<tileset name=\"x\">", "intégré")]
        [TestCase("<tileset firstgid='1' source='absent.tsx'/>", "source=\"absent.tsx\"", "cartes/absent.tsx")]
        [TestCase(Reference + Reference, "<tileset", "chevauche")]
        [TestCase("<layer id='1' name='l' width='3' height='2' opacity='0.5'/>", "name=\"l\"", "opacity")]
        [TestCase("<layer id='1' name='l' width='2' height='2'/>", "name=\"l\"", "2x2")]
        [TestCase("<layer id='1' name='l' width='3' height='2'/>", "name=\"l\"", "<data>")]
        [TestCase("<layer id='1' name='l' width='3' height='2'><data encoding='base64'/></layer>", "<data>", "base64")]
        [TestCase(
            "<layer id='1' name='l' width='3' height='2'><data encoding='base64' compression='zlib'/></layer>",
            "<data>", "zlib")]
        [TestCase("<objectgroup id='1'><object id='7' x='0' y='0' rotation='90'/></objectgroup>", "<object id=\"7\">", "rotation")]
        [TestCase("<objectgroup id='1'><object id='7' x='0' y='0' gid='1'/></objectgroup>", "<object id=\"7\">", "gid")]
        [TestCase("<objectgroup id='1'><object id='7' x='0' y='0'><text/></object></objectgroup>", "<object id=\"7\"> / <text>", "non géré")]
        [TestCase("<objectgroup id='1'><object id='7' x='a' y='0'/></objectgroup>", "<object id=\"7\">", "nombre attendu")]
        [TestCase("<objectgroup id='1'><object id='7' y='0'/></objectgroup>", "<object id=\"7\">", "x manquant")]
        [TestCase(
            "<objectgroup id='1'><object id='7' x='0' y='0'><polygon points='0,0 1,1'/></object></objectgroup>",
            "<polygon>", "2 sommets")]
        [TestCase("<properties><property name='p' type='color' value='#fff'/></properties>", "name=\"p\"", "color")]
        public void RejectsInvalidOrUnsupportedMaps(string body, string element, string reason) =>
            AssertFails(() => ReadMap(body), MapPath, element, reason);

        [TestCase("1,2,3,4,5", "5 cases")]
        [TestCase("1,2,3,4,5,6,1", "plus de 6")]
        [TestCase("1,2,,4,5,6", "colonne 2, ligne 0")]
        [TestCase("1,2,3,4,x,6", "colonne 1, ligne 1")]
        [TestCase("1,2,3,4,5,7", "gid 7")]
        [TestCase("268435457,0,0,0,0,0", "hexagonale")]
        [TestCase("4294967296,0,0,0,0,0", "32 bits")]
        [TestCase("1 2,3,4,5,6", "virgule")]
        public void RejectsInvalidCells(string csv, string reason) =>
            AssertFails(() => ReadMap(Reference + Layer(csv)), MapPath, "<layer id=\"1\" name=\"sol\"> / <data>", reason);

        [TestCase(TilesetHeader + "</tileset>", "<tileset name=\"A\">", "<image>")]
        [TestCase(TilesetHeader + "<image source='a.png' width='96' height='96'/></tileset>", "<image", "trop petite")]
        [TestCase(TilesetHeader + Image + "<tileoffset x='1' y='0'/></tileset>", "<tileoffset>", "non géré")]
        [TestCase(TilesetHeader + Image + "<tile id='1'><objectgroup/></tile></tileset>", "<tile id=\"1\"> / <objectgroup>", "non géré")]
        [TestCase(TilesetHeader + Image + "<tile id='6'/></tileset>", "<tile id=\"6\">", "hors du tileset")]
        [TestCase(
            "<tileset name='A' tilewidth='48' tileheight='48' tilecount='6' columns='3' margin='1'>" + Image + "</tileset>",
            "<tileset name=\"A\">", "margin")]
        [TestCase("<map/>", "<map>", "racine")]
        [TestCase("<tileset>", "<tileset>", "XML invalide")]
        public void RejectsInvalidOrUnsupportedTilesets(string tileset, string element, string reason) =>
            AssertFails(() => ReadMap(Reference, tileset), TilesetPath, element, reason);

        [TestCase("orientation='orthogonal'", "orientation='isometric'", "isometric")]
        [TestCase("infinite='0'", "infinite='1'", "infinite")]
        [TestCase("renderorder='right-down'", "renderorder='left-up'", "left-up")]
        public void RejectsUnsupportedMapModes(string supported, string unsupported, string reason) =>
            AssertFails(() => Read(MapXml("").Replace(supported, unsupported), ""), MapPath, "<map>", reason);

        [Test]
        public void ReportsTheLineOfTheError()
        {
            TiledFormatException error = Assert.Throws<TiledFormatException>(() => ReadMap("\n\n<group/>"))!;
            Assert.That(error.Line, Is.EqualTo(3));
        }

        private static void AssertFails(TestDelegate read, string file, string element, string reason)
        {
            TiledFormatException error = Assert.Throws<TiledFormatException>(read)!;
            Assert.That(error.File, Is.EqualTo(file));
            Assert.That(error.Element, Does.Contain(element));
            Assert.That(error.Message, Does.Contain(reason).And.Contain(file).And.Contain(error.Element));
        }

        private static string CornerName(TiledVector point) =>
            point.Y == 1 ? (point.X == 0 ? "A" : "B") : (point.X == 1 ? "C" : "D");

        private static void AssertPoint(TiledVector point, double x, double y)
        {
            Assert.That(point.X, Is.EqualTo(x).Within(1e-12));
            Assert.That(point.Y, Is.EqualTo(y).Within(1e-12));
        }

        private static void AssertRect(TiledRect rect, double x, double y, double width, double height) =>
            Assert.That((rect.X, rect.Y, rect.Width, rect.Height), Is.EqualTo((x, y, width, height)));

        private static string Layer(string csv) =>
            $"<layer id='1' name='sol' width='3' height='2'><data encoding='csv'>\n{csv}\n</data></layer>";

        private static string Objects(string objects) =>
            $"<objectgroup id='2' name='objets'>{objects}</objectgroup>";

        private static string MapXml(string body) =>
            "<map version='1.10' orientation='orthogonal' renderorder='right-down' width='3' height='2' "
            + $"tilewidth='48' tileheight='48' infinite='0'>{body}</map>";

        private static TiledMap ReadMap(string body, string tileset = TilesetHeader + Image + "</tileset>") =>
            Read(MapXml(body), tileset);

        private static TiledMap Read(string map, string tileset)
        {
            var files = new Dictionary<string, string> { [MapPath] = map, [TilesetPath] = tileset };
            return new TiledReader(path => files.TryGetValue(path, out string? content)
                ? new MemoryStream(Encoding.UTF8.GetBytes(content))
                : throw new FileNotFoundException("fichier absent", path)).ReadMap(MapPath);
        }
    }
}
