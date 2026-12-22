using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Editor.Map.Planning;
using RpgEmpire.Tiled;
using Import = RpgEmpire.Editor.Map.Planning.MapImport;

namespace RpgEmpire.Tests.EditMode.MapImport
{
    /// <summary>Import de la vraie carte, avec des images fictives : une couleur par tuile, trois alphas.</summary>
    public sealed class RealMapImportTests
    {
        private const string Missing = "absente";

        /// <summary>Tuile vide de PM_Shadows, posée 231 fois : opaque, son image fictive cacherait le sol.</summary>
        private const int EmptyShadow = 33;

        /// <summary>
        /// Avec PM_Shadows, seules tuiles de Tiled qui peuvent manquer. Relues à l'image : l'ombre noire d'un arbre ou
        /// d'une corde à linge, et rien d'autre.
        /// </summary>
        private static readonly Dictionary<string, int[]> RemovedShadows = new Dictionary<string, int[]>
        {
            ["Big_Trees"] = new[] { 41, 42, 49, 50, 51, 53, 54, 55, 61, 62, 63, 65, 66, 67 },
            ["Fantasy_Outside_C"] = new[] { 249, 250 },
            ["Fantasy_Outside_D"] = new[] { 48, 50, 64, 66, 84, 86, 100, 102, 116, 117, 118, 132 },
            ["Fantasy_Outside_D_Red"] = new[] { 48, 50, 64, 66, 84, 86, 100, 102, 116, 117, 118, 132 },
            ["Fantasy_Roofs"] = new[] { 32, 33 },
            ["Giant_Tree_No_Glowing"] = new[] { 1291, 1292, 1294, 1295, 1330, 1334, 1369, 1370, 1371, 1372, 1373 },
            ["Glowing_Tree"] = new[] { 407, 411, 446, 447, 448, 449, 450 },
        };

        private TiledMap _map = null!;
        private MapSurveys _surveys = null!;
        private Import _import = null!;
        private ILookup<(string Layer, int X, int Line), PlacedTile> _placed = null!;

        [OneTimeSetUp]
        public void ImportMap()
        {
            var files = new SourceFiles(FindRoot());
            _map = new TiledReader(files.Open).ReadMap("assets/rpg-map.tmx");
            _surveys = MapSurveys.Read(
                files, "unity/Assets/RpgEmpire/Data", _map, _ => PlainEmissiveMask());
            _placed = _map.TileLayers
                .SelectMany(layer => layer.EnumerateTiles().Select(tile => (layer.Name, tile)))
                .ToLookup(item => (item.Name, item.tile.Column, item.tile.Line), item => item.tile);
            Dictionary<string, int> ranks = Enumerable.Range(0, _map.Tilesets.Count)
                .ToDictionary(i => _map.Tilesets[i].Tileset.Name);
            _import = Import.Build(_map, _surveys, (tileset, id) =>
            {
                byte[] alphas = tileset.Name == "PM_Shadows" && id == EmptyShadow ? new byte[] { 0 } : AlphasOf(id);
                var pixels = new byte[_map.TileWidth * _map.TileHeight * 4];
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    pixels[i] = (byte)ranks[tileset.Name];
                    pixels[i + 1] = (byte)(id >> 8);
                    pixels[i + 2] = (byte)id;
                    pixels[i + 3] = alphas[i / 4 % alphas.Length];
                }

                return pixels;
            });
        }

        /// <summary>
        /// Chaque case montre les tuiles de Tiled, dans l'ordre des calques, retournements compris. L'attendu ne lit
        /// pas leur classement : une barrière classée ombre par erreur manquerait des deux côtés.
        /// </summary>
        [Test]
        public void RepaintsEveryCell()
        {
            var solid = new Dictionary<(int, int), List<(float Level, string Tile)>>();
            var blended = new Dictionary<(int, int), List<string>>();
            foreach (BlockGeometry block in _import.Blocks
                .Where(block => block.Surface != DecorSurface.ShadowCaster).OrderBy(block => block.Surface))
            {
                for (int i = 0; i < block.Vertices.Count; i += 4)
                {
                    DecorVertex corner = block.Vertices[i];
                    var cell = ((int)corner.Position.X, (int)Math.Round(corner.Position.Y + corner.Position.Z));
                    string tile = Describe(
                        corner.Tile.Frames[0], block.Vertices[i + 1].TilePosition, corner.TilePosition);
                    if (block.Surface != DecorSurface.Decor)
                    {
                        Add(blended, cell, tile);
                    }
                    else
                    {
                        Add(solid, cell, (corner.Position.Y + corner.DepthOffset, tile));
                    }
                }
            }

            var cells = Enumerable.Range(0, _map.Width * _map.Height)
                .Select(i => (X: i % _map.Width, Line: i / _map.Width))
                .Select(cell => (cell.X, cell.Line, Stack: ExpectedStack(cell.X, cell.Line))).ToArray();
            string[] missing = cells.SelectMany(cell => cell.Stack.Where(tile => tile.Blended == Missing
                    || (tile.HasOpaque && !(solid.TryGetValue((cell.X, cell.Line), out var shown)
                        && shown.Any(other => other.Tile == tile.Tile)))))
                .Select(tile => tile.Name).ToArray();
            Assert.That(missing, Is.Empty, $"{missing.Length} tuiles de Tiled ne sont pas dessinées");

            foreach (var (x, line, expected) in cells)
            {
                Assert.That(
                    solid.TryGetValue((x, line), out List<(float Level, string Tile)>? tiles)
                        ? tiles.OrderBy(tile => tile.Level).Select(tile => tile.Tile) : new string[0],
                    Is.EqualTo(expected.Where(tile => tile.HasOpaque).Select(tile => tile.Tile)),
                    $"Tuiles pleines en ({x}, {line})");
                Assert.That(
                    blended.TryGetValue((x, line), out List<string>? glass) ? glass : new List<string>(),
                    Is.EqualTo(expected.Where(tile => tile.Blended != null).Select(tile => tile.Blended)),
                    $"Tuiles transparentes en ({x}, {line})");
            }
        }

        /// <summary>Sur les vraies images, une tuile retirée ne montrait rien d'autre que son ombre.</summary>
        [Test]
        public void RemovedShadowsLeaveNoPixel()
        {
            foreach ((string name, int[] ids) in RemovedShadows.Append(
                new KeyValuePair<string, int[]>("PM_Shadows", new[] { EmptyShadow })))
            {
                Tileset tileset = _map.Tilesets.Single(item => item.Tileset.Name == name).Tileset;
                TileImage image = ReadImage(Path.Combine(FindRoot(), tileset.ImagePath));
                foreach (int id in ids)
                {
                    byte[] left = _surveys.PaintedShadows.Erase(
                        name, id, image.ReadTile(tileset, id), _map.TileWidth);
                    Assert.That(left.Where((_, i) => i % 4 == 3), Is.All.Zero, $"{name} {id}");
                }
            }
        }

        [Test]
        public void KeepsEveryShadowVolumeAndPlate()
        {
            // Comptées sur le relevé des objets, sans PlateMeshBuilder : seules les variantes posées projettent.
            var placed = new HashSet<(int X, int Line, string Tileset, int LocalId)>(
                _placed.SelectMany(cell => cell).Select(item => (
                    item.Column, item.Line, _map.Tilesets[item.Tile.TilesetIndex].Tileset.Name, item.Tile.LocalId)));
            var plates = new HashSet<string>(
                _surveys.ShadowVolumes.SelectMany(block => block.Plates).Select(plate => plate.ObjectId));
            int standing = _surveys.Objects.Where(item => plates.Contains(item.Id)).SelectMany(PlacedTiles).Count();
            int single = _surveys.ShadowVolumes.Sum(block => block.Plates.Count(plate => plate.ObjectId.Contains(':')));
            int expected = _surveys.ShadowVolumes.Sum(block => block.Mesh.TriangleCount) + (2 * (standing + single));
            int onRoofs = _surveys.Objects.Where(item => item.Pose == "toit").SelectMany(PlacedTiles).Distinct()
                .Count(tile => ExpectedStack(tile.X, tile.Line).Any(shown => shown.Name.StartsWith(
                    $"{tile.Tileset} {tile.LocalId} en (", StringComparison.Ordinal)));
            BlockGeometry[] casters = _import.Blocks
                .Where(block => block.Surface == DecorSurface.ShadowCaster).ToArray();

            // Les objets posés sur les toits s'y ajoutent, sauf sous une tuile pleine : le relief ne les construit pas.
            Assert.That(casters.Sum(block => block.Triangles.Count / 3), Is.EqualTo(expected + (2 * onRoofs)));
            Assert.That(casters.SelectMany(block => block.Vertices).Select(v => v.Normal.Y), Is.All.Zero);

            IEnumerable<(int X, int Line, string Tileset, int LocalId)> PlacedTiles(ObjectPattern pattern) =>
                pattern.Places.SelectMany(place => pattern.Tiles.Select(tile => (
                    X: place.X + pattern.ColumnOf(tile, place.Mirrored),
                    Line: _map.Height - 1 - place.TopRow - tile.Row,
                    tile.Tileset,
                    tile.LocalId))).Where(placed.Contains);
        }

        /// <summary>
        /// Sur les vraies images, les huit tuiles de fumée sont les seules des toits sans pixel opaque, donc les seules
        /// sans ombre : cheminées et lucarnes gardent la leur.
        /// </summary>
        [Test]
        public void OnlySmokeIsTranslucentOnRoofs()
        {
            var images = new Dictionary<string, TileImage>();
            string[] translucent = _surveys.Objects.Where(item => item.Pose == "toit").SelectMany(item => item.Tiles)
                .Select(tile => (tile.Tileset, tile.LocalId)).Distinct()
                .Where(tile => OpacityOf(tile.Tileset, tile.LocalId) == TileOpacity.Translucent)
                .Select(tile => $"{tile.Tileset} {tile.LocalId}").ToArray();
            Assert.That(translucent, Is.EquivalentTo(
                new[] { 0, 2, 4, 6, 12, 14, 16, 18 }.Select(id => $"Fantasy_Chimney {id}")));

            TileOpacity OpacityOf(string name, int id)
            {
                Tileset tileset = _map.Tilesets.Single(item => item.Tileset.Name == name).Tileset;
                if (!images.TryGetValue(name, out TileImage? image))
                {
                    image = ReadImage(Path.Combine(FindRoot(), tileset.ImagePath));
                    images.Add(name, image);
                }

                IEnumerable<int> frames = tileset.Animations.TryGetValue(id, out TileAnimation? animation)
                    ? animation.Frames.Select(frame => frame.LocalId) : new[] { id };
                return TileAlpha.Classify(
                    frames.SelectMany(frame => image.ReadTile(tileset, frame).Where((_, i) => i % 4 == 3)));
            }
        }

        [Test]
        public void EveryLightHasItsMask()
        {
            // Le relevé couvre les 211 tuiles lumineuses de la carte, frames comprises.
            Assert.That(_import.Atlas.EmissiveCount, Is.EqualTo(211));
        }

        [Test]
        public void ClassifiesEveryPlacedTile()
        {
            Assert.That(_import.Report.ToMarkdown(), Does.Not.Contain("sans nature connue"));
        }

        [Test]
        public void GroundCoversTheMap()
        {
            GroundRelief ground = GroundReliefFile.Read(new MemoryStream(_import.Ground));
            Assert.That((ground.Width, ground.Height), Is.EqualTo((_map.Width, _map.Height)));
        }

        [Test]
        public void FitsBlendedTilesWithinTheFormat()
        {
            // Avec ces images fictives, presque chaque pose voudrait les siennes.
            Assert.That(_import.Fitted.CopyCount, Is.GreaterThan(0));
            Assert.That(_import.Fitted.Count, Is.LessThanOrEqualTo(TileSheet.MaxTiles));
        }

        private (string Name, string Tile, string? Blended, bool HasOpaque)[] ExpectedStack(int x, int line)
        {
            var stack = new List<(string Name, AtlasTile Tile, int Layer, Point2 TopLeft, Point2 BottomLeft)>();
            for (int i = 0; i < _map.TileLayers.Count; i++)
            {
                TileLayer layer = _map.TileLayers[i];
                if (!_placed[(layer.Name, x, line)].Any())
                {
                    continue;
                }

                PlacedTile item = _placed[(layer.Name, x, line)].Single();
                TileRef tile = item.Tile;
                string tileset = _map.Tilesets[tile.TilesetIndex].Tileset.Name;
                PaintedShadows shadows = _surveys.PaintedShadows;
                if ((tileset == "PM_Shadows"
                        || (RemovedShadows.TryGetValue(tileset, out int[]? ids) && ids.Contains(tile.LocalId)))
                    && !shadows.IsVeil(layer.Name, x, line)
                    && !shadows.IsKept(layer.Name, x, line, tileset, tile.LocalId))
                {
                    continue;
                }

                string name = $"{tileset} {tile.LocalId} en ({x}, {line}), {layer.Name}";
                Assert.That(_import.Atlas.TryGetTile(layer, item, out AtlasTile? placed), Is.True, name);
                if (placed!.Opacity == TileOpacity.Opaque)
                {
                    stack.Clear();
                }

                TileCorners corners = tile.Flip.SourceCorners();
                stack.Add((name, placed, i, ToPoint(corners.TopLeft), ToPoint(corners.BottomLeft)));
            }

            return stack.Select(item => (
                item.Name,
                Describe(item.Tile.Frames[0], item.TopLeft, item.BottomLeft),
                item.Tile.HasPartialAlpha ? DescribeBlended(item.Layer, x, line, item.TopLeft, item.BottomLeft) : null,
                item.Tile.Opacity != TileOpacity.Translucent)).ToArray();
        }

        private string DescribeBlended(int layer, int x, int line, Point2 topLeft, Point2 bottomLeft)
        {
            try
            {
                return Describe(_import.Fitted.TileAt(layer, x, line).Frames[0], topLeft, bottomLeft);
            }
            catch (InvalidOperationException)
            {
                return Missing;
            }
        }

        /// <summary>Masque d'émission uni : PngImage ne lit pas le vrai, en niveaux de gris.</summary>
        internal static TileImage PlainEmissiveMask() =>
            new TileImage(3072, 192, Enumerable.Repeat((byte)255, 3072 * 192 * 4).ToArray());

        internal static TileImage ReadImage(string path)
        {
            Relief.PngImage source = Relief.PngImage.Read(path);
            int stride = source.Width * 4;
            var pixels = new byte[source.Pixels.Length];
            for (int row = 0; row < source.Height; row++)
            {
                Array.Copy(source.Pixels, row * stride, pixels, (source.Height - 1 - row) * stride, stride);
            }

            return new TileImage(source.Width, source.Height, pixels);
        }

        private static byte[] AlphasOf(int id) =>
            id % 3 == 0 ? new byte[] { 255 } : id % 3 == 1 ? new byte[] { 0, 255 } : new byte[] { 0, 128, 255 };

        private static Point2 ToPoint(TiledVector vector) => new Point2((float)vector.X, (float)vector.Y);

        private static string Describe(int number, Point2 topLeft, Point2 bottomLeft) =>
            $"{number} ({topLeft.X}, {topLeft.Y}) ({bottomLeft.X}, {bottomLeft.Y})";

        private static void Add<T>(Dictionary<(int, int), List<T>> cells, (int, int) cell, T item)
        {
            if (!cells.TryGetValue(cell, out List<T>? items))
            {
                items = new List<T>();
                cells.Add(cell, items);
            }

            items.Add(item);
        }

        internal static string FindRoot([CallerFilePath] string source = "")
        {
            foreach (string? start in new[] { Path.GetDirectoryName(source), Directory.GetCurrentDirectory() })
            {
                for (DirectoryInfo? folder = string.IsNullOrEmpty(start) ? null : new DirectoryInfo(start);
                    folder != null;
                    folder = folder.Parent)
                {
                    if (File.Exists(Path.Combine(folder.FullName, "assets/rpg-map.tmx")))
                    {
                        return folder.FullName;
                    }
                }
            }

            throw new FileNotFoundException("assets/rpg-map.tmx introuvable au-dessus du projet Unity.");
        }
    }
}
