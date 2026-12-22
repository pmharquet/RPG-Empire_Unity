using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Domain.Shadows;
using RpgEmpire.Editor.Map.Planning;
using RpgEmpire.Tiled;
using Import = RpgEmpire.Editor.Map.Planning.MapImport;

namespace RpgEmpire.Tests.EditMode.MapImport
{
    /// <summary>
    /// Ombres des cheminées et des lucarnes de la vraie carte. Les images sont fictives et trouées, pour qu'aucune
    /// tuile n'en cache une autre.
    /// </summary>
    public sealed class RoofShadowTests
    {
        private const float PixelsPerTile = 48f;

        /// <summary>
        /// Lucarnes de face : colonne de gauche, ligne et z des pieds dessinés. Le z vient d'un calcul séparé de
        /// l'import, dans unity/tools/reference.
        /// </summary>
        private static readonly (int X, int Line, float Z)[] FrontDormers =
        {
            (124, 98, 96.1875f), (126, 98, 96.1875f), (100, 96, 94.1875f), (95, 90, 88.1875f), (97, 90, 88.1875f),
            (126, 89, 87.1875f), (5, 68, 64.1875f), (7, 68, 64.1875f), (12, 66, 60.1875f), (20, 66, 60.1875f),
            (3, 62, 58.1875f), (25, 56, 52.1875f), (27, 56, 52.1875f), (8, 55, 51.1875f), (4, 50, 46.25f),
            (6, 50, 46.25f), (48, 50, 46.1875f), (50, 50, 46.1875f), (52, 50, 46.1875f), (15, 48, 44.1875f),
            (26, 47, 43.1875f), (3, 44, 40.1875f), (14, 40, 36.1875f), (16, 40, 36.1875f), (18, 40, 36.1875f),
            (5, 37, 33.1875f), (7, 37, 33.1875f), (53, 34, 30.1875f), (55, 34, 30.1875f), (27, 33, 29.1875f),
            (3, 31, 27.1875f), (12, 30, 26.25f), (14, 30, 26.25f), (44, 27, 23.1875f), (46, 27, 23.1875f),
            (48, 27, 23.1875f), (34, 25, 21.1875f), (8, 23, 19.1875f), (18, 18, 13.1875f), (21, 18, 13.1875f),
            (3, 17, 13.1875f), (5, 17, 13.1875f), (32, 14, 10.1875f), (10, 9, 5.1875f), (4, 8, 4.25f), (7, 8, 4.25f),
            (18, 8, 4.1875f),
        };

        /// <summary>Lucarnes de face du bord sud, au toit non relevé : le z de leurs pieds est inconnu.</summary>
        private static readonly (int X, int Line)[] UnsurveyedDormers = { (6, 1), (8, 1), (10, 1), (21, 1) };

        private TiledMap _map = null!;
        private Import _import = null!;
        private ReliefSurfaces _surfaces = null!;
        private ILookup<(int X, int Line), (int Layer, PlacedTile Tile)> _placed = null!;
        private RoofTile[] _roofTiles = null!;

        [OneTimeSetUp]
        public void ImportMap()
        {
            var files = new SourceFiles(RealMapImportTests.FindRoot());
            _map = new TiledReader(files.Open).ReadMap("assets/rpg-map.tmx");
            MapSurveys surveys = MapSurveys.Read(
                files, "unity/Assets/RpgEmpire/Data", _map,
                _ => new TileImage(3072, 192, Enumerable.Repeat((byte)255, 3072 * 192 * 4).ToArray()));

            // Une seule tuile pleine, d'un sol : les volumes d'ombre en demandent une.
            _import = Import.Build(_map, surveys, (tileset, id) =>
            {
                byte[] pixels = Enumerable.Repeat((byte)255, _map.TileWidth * _map.TileHeight * 4).ToArray();
                pixels[3] = tileset.Name == "Fantasy_Outside_A5" && id == 97 ? (byte)255 : (byte)0;
                return pixels;
            });
            _surfaces = ReliefPlan.Create(_map, _import.Atlas, surveys).Surfaces;
            _placed = _map.TileLayers
                .SelectMany((layer, i) => layer.EnumerateTiles().Select(tile => (Layer: i, Tile: tile)))
                .ToLookup(item => (item.Tile.Column, item.Tile.Line));
            _roofTiles = FindRoofTiles(surveys).ToArray();
        }

        [Test]
        public void FrontDormersCastFromTheirDrawnFeet()
        {
            var wrong = new List<string>();
            foreach ((int x, int line, float expected) in FrontDormers)
            {
                foreach (RoofTile tile in TilesOf(x, line))
                {
                    float z = tile.Casting.Z - SunGeometry.DefaultSetback + DepthOrder.Lift(tile.Layer);
                    float pixels = SunGeometry.DirectionX * (expected - z) * PixelsPerTile;
                    if (Math.Abs(pixels) > 0.5f)
                    {
                        wrong.Add($"{tile.Name} : {pixels:0.0} px trop à droite");
                    }
                }
            }

            Assert.That(wrong, Is.Empty);
        }

        /// <summary>Plus haut que le toit, le bas du dessin laisserait passer la lumière sous la lucarne.</summary>
        [Test]
        public void FrontDormersStandOnTheirRoof()
        {
            foreach ((int x, int line, _) in FrontDormers)
            {
                RoofTile[] feet = TilesOf(x, line).Where(tile => tile.Line == line).ToArray();
                Assert.That(feet, Is.Not.Empty, $"({x}, {line})");
                foreach (RoofTile foot in feet)
                {
                    int layer = _placed[(foot.X, line)].Last(item =>
                        item.Layer < foot.Layer && !_surfaces[item.Layer, foot.X, line].IsUpright).Layer;
                    TileSurface roof = _surfaces[layer, foot.X, line];
                    Assert.That(roof.TopLeft - roof.BottomLeft, Is.EqualTo(0.5f).Within(1e-3f), foot.Name);

                    // Hauteur du toit au z du dessin : à 45°, il monte d'autant qu'il recule.
                    float roofHeight = (2f * (roof.BottomLeft + DepthOrder.Lift(layer))) + foot.Casting.Z - line;
                    float height = foot.Casting.Y + (foot.FootPixels / PixelsPerTile);
                    Assert.That(height - roofHeight, Is.InRange(-3f * SunGeometry.DefaultSetback, 0f), foot.Name);
                }
            }
        }

        /// <summary>Rien d'autre ne recule, et aucun dessin qui projette ne change de place à l'écran.</summary>
        [Test]
        public void OnlyFrontDormersMoveBack()
        {
            foreach (RoofTile tile in _roofTiles)
            {
                Assert.That(
                    tile.Casting.X - tile.Drawn.X,
                    Is.EqualTo(SunGeometry.DirectionX * SunGeometry.DefaultSetback).Within(1e-4f), tile.Name);
                Assert.That(
                    tile.Casting.Y + tile.Casting.Z, Is.EqualTo(tile.Drawn.Y + tile.Drawn.Z).Within(1e-4f), tile.Name);
            }

            Assert.That(
                _roofTiles.Where(tile =>
                        Math.Abs(tile.Casting.Z - tile.Drawn.Z - SunGeometry.DefaultSetback) > 1e-4f)
                    .Select(tile => tile.Object).Distinct(),
                Is.EquivalentTo(FrontDormers.Select(dormer => (dormer.X, dormer.Line)).Concat(UnsurveyedDormers)));
        }

        private RoofTile[] TilesOf(int x, int line)
        {
            RoofTile[] tiles = _roofTiles.Where(tile => tile.Object == (x, line)).ToArray();
            Assert.That(tiles, Is.Not.Empty, $"({x}, {line})");
            return tiles;
        }

        /// <summary>Tuiles posées des cheminées et des lucarnes, dans le dessin et dans ce qui projette.</summary>
        private IEnumerable<RoofTile> FindRoofTiles(MapSurveys surveys)
        {
            ILookup<(AtlasTile, int, int), Point3> drawn = CornersOf(DecorSurface.Decor);
            ILookup<(AtlasTile, int, int), Point3> casting = CornersOf(DecorSurface.ShadowCaster);
            foreach (ObjectPattern pattern in surveys.Objects.Where(item => item.Pose == "toit"))
            {
                foreach ((ObjectPlace place, PlateTile source) in pattern.Places
                    .SelectMany(place => pattern.Tiles.Select(tile => (place, tile))))
                {
                    int x = place.X + pattern.ColumnOf(source, place.Mirrored);
                    int line = _map.Height - 1 - place.TopRow - source.Row;
                    foreach ((int layer, PlacedTile placed) in _placed[(x, line)])
                    {
                        string tileset = _map.Tilesets[placed.Tile.TilesetIndex].Tileset.Name;
                        if (placed.Tile.LocalId == source.LocalId && tileset == source.Tileset)
                        {
                            string name = $"{pattern.Id} ({place.X}, {place.FootLine}), {tileset} {source.LocalId}";
                            Assert.That(
                                _import.Atlas.TryGetTile(_map.TileLayers[layer], placed, out AtlasTile? image), name);
                            Assert.That(casting[(image!, x, line)].Count(), Is.EqualTo(1), name);
                            yield return new RoofTile(
                                name, (place.X, place.FootLine), pattern.FootPixels, (layer, x, line),
                                drawn[(image!, x, line)].Single(), casting[(image!, x, line)].Single());
                        }
                    }
                }
            }
        }

        /// <summary>Coin bas gauche de chaque quad, par image et par case d'écran.</summary>
        private ILookup<(AtlasTile, int, int), Point3> CornersOf(DecorSurface surface) => _import.Blocks
            .Where(block => block.Surface == surface)
            .SelectMany(block => block.Vertices.GroupBy(vertex => vertex.Tile))
            .SelectMany(quads => quads.Where((_, i) => i % 4 == 0))
            .ToLookup(
                corner => (corner.Tile, (int)Math.Round(corner.Position.X),
                    (int)Math.Round(corner.Position.Y + corner.Position.Z)),
                corner => corner.Position);

        private sealed class RoofTile
        {
            public RoofTile(
                string name, (int X, int Line) placedObject, int footPixels, (int Layer, int X, int Line) cell,
                Point3 drawn, Point3 casting)
            {
                Name = name;
                Object = placedObject;
                FootPixels = footPixels;
                (Layer, X, Line) = cell;
                Drawn = drawn;
                Casting = casting;
            }

            public string Name { get; }

            /// <summary>Colonne de gauche et ligne des pieds de la cheminée ou de la lucarne.</summary>
            public (int X, int Line) Object { get; }

            public int FootPixels { get; }

            public int Layer { get; }

            public int X { get; }

            public int Line { get; }

            public Point3 Drawn { get; }

            public Point3 Casting { get; }
        }
    }
}
