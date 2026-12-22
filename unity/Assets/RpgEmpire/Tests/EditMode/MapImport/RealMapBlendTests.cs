using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Editor.Map.Planning;
using RpgEmpire.Tiled;

namespace RpgEmpire.Tests.EditMode.MapImport
{
    /// <summary>
    /// Toute la carte en lumière neutre, avec ses vraies images : recomposée comme le jeu d'origine puis comme le GPU,
    /// elle ne s'écarte pas plus que ce qu'accepte docs/rendu.md, « Mélange ajusté à l'import ».
    /// </summary>
    public sealed class RealMapBlendTests
    {
        /// <summary>Écart, en niveaux sur 255, au-delà duquel un pixel est compté.</summary>
        private const int Limit = 6;

        private const string Tree = "arbre lumineux";
        private const string Moving = "animés";
        private const string Still = "fixes";

        private const int Channels = 3;
        private const int BytesPerPixel = 4;

        private static readonly double[] Linear =
            Enumerable.Range(0, 256).Select(level => ToLinear(level / 255.0)).ToArray();

        private readonly List<(int X, int Line, string Kind, int Error)> _gaps =
            new List<(int X, int Line, string Kind, int Error)>();

        private TiledMap _map = null!;
        private ReliefPlan _relief = null!;
        private FittedAtlas _fitted = null!;
        private byte[][] _sources = null!;
        private byte[][] _blends = null!;

        [OneTimeSetUp]
        public void CompareEveryCell()
        {
            string root = RealMapImportTests.FindRoot();
            var files = new SourceFiles(root);
            _map = new TiledReader(files.Open).ReadMap("assets/rpg-map.tmx");
            MapSurveys surveys = MapSurveys.Read(
                files, "unity/Assets/RpgEmpire/Data", _map, _ => RealMapImportTests.PlainEmissiveMask());

            // Une seule image décodée à la fois : TileAtlas lit les tuiles tileset par tileset.
            (string Path, TileImage Image) current = ("", null!);
            TileAtlas atlas = TileAtlas.Build(_map, surveys, (tileset, id) =>
            {
                if (current.Path != tileset.ImagePath)
                {
                    current = (tileset.ImagePath, RealMapImportTests.ReadImage(Path.Combine(root, tileset.ImagePath)));
                }

                return current.Image.ReadTile(tileset, id);
            });
            _relief = ReliefPlan.Create(_map, atlas, surveys);
            _fitted = FittedAtlas.Build(atlas, _relief);
            _sources = Cut(atlas);
            _blends = Cut(_fitted);

            var known = new Dictionary<string, (string Kind, int Error)[]>();
            for (int line = 0; line < _map.Height; line++)
            {
                for (int x = 0; x < _map.Width; x++)
                {
                    List<Drawn> stack = StackAt(x, line);
                    string key = string.Join(" ", stack);
                    if (!known.TryGetValue(key, out (string Kind, int Error)[]? gaps))
                    {
                        gaps = stack.Any(tile => tile.Blend != null) ? Compare(stack).ToArray()
                            : Array.Empty<(string, int)>();
                        known.Add(key, gaps);
                    }

                    foreach ((string kind, int error) in gaps)
                    {
                        _gaps.Add((x, line, kind, error));
                    }
                }
            }
        }

        /// <summary>Un pixel animé compte une fois, pour la pire de ses images.</summary>
        [TestCase(Tree, 1402, 11)]
        [TestCase(Still, 504, 15)]
        [TestCase(Moving, 1114, 24)]
        public void GapsStayWithinTheAcceptedOnes(string kind, int acceptedCount, int acceptedError)
        {
            (int X, int Line, string Kind, int Error)[] gaps = _gaps.Where(gap => gap.Kind == kind).ToArray();
            int worst = gaps.Select(gap => gap.Error).DefaultIfEmpty().Max();
            string found = $"{kind} : {gaps.Length} pixels, {worst} niveaux au plus : " + string.Join(", ", gaps
                .GroupBy(gap => (gap.X, gap.Line)).OrderByDescending(cell => cell.Count()).Take(5)
                .Select(cell => $"{cell.Key} {cell.Count()}"));
            TestContext.WriteLine(found);

            Assert.That(gaps.Length, Is.LessThanOrEqualTo(acceptedCount), found);
            Assert.That(worst, Is.LessThanOrEqualTo(acceptedError), found);
        }

        /// <summary>Tuiles visibles d'une case, de la dernière entièrement opaque à celle du dessus.</summary>
        private List<Drawn> StackAt(int x, int line)
        {
            var layers = new List<int>();
            for (int layer = 0; layer < _relief.Map.Layers.Count; layer++)
            {
                MapTile placed = _relief.Map.Layers[layer][x, line];
                if (placed.IsEmpty || placed.Definition.Kind == TileKind.Shadow)
                {
                    continue;
                }

                if (_relief.TileOf(placed.Definition).Opacity == TileOpacity.Opaque)
                {
                    layers.Clear();
                }

                layers.Add(layer);
            }

            // L'écart du halo n'est accepté que sur ces cases.
            bool nearTree = x >= 181 && x <= 191 && line >= 188 && line <= 197;
            return layers.Select(layer =>
            {
                MapTile placed = _relief.Map.Layers[layer][x, line];
                AtlasTile tile = _relief.TileOf(placed.Definition);
                return new Drawn(
                    tile, tile.HasPartialAlpha ? _fitted.TileAt(layer, x, line) : null, placed.Flips,
                    nearTree && _map.Tilesets[placed.Definition.Tileset].Tileset.Name == "Glowing_Tree");
            }).ToList();
        }

        /// <summary>Pixels d'une case au-delà de la limite.</summary>
        private IEnumerable<(string Kind, int Error)> Compare(List<Drawn> stack)
        {
            int steps = stack.Any(tile => tile.Source.Frames.Count > 1) ? TileAtlas.MaxFrames : 1;
            for (int pixel = 0; pixel < _map.TileWidth * _map.TileHeight; pixel++)
            {
                int worst = 0;
                bool moves = false;
                bool halo = false;
                for (int step = 0; step < steps; step++)
                {
                    worst = Math.Max(worst, Compare(stack, pixel, step, ref moves, ref halo));
                }

                if (worst > Limit)
                {
                    yield return (halo ? Tree : moves ? Moving : Still, worst);
                }
            }
        }

        /// <returns>Écart d'un pixel à une image de l'animation, sur le plus faux des trois canaux.</returns>
        private int Compare(List<Drawn> stack, int pixel, int step, ref bool moves, ref bool halo)
        {
            Span<int> wanted = stackalloc int[Channels];
            Span<int> drawn = stackalloc int[Channels];
            wanted.Clear();
            drawn.Clear();
            foreach (Drawn tile in stack)
            {
                int texel = TexelOf(pixel, tile.Flips) * BytesPerPixel;
                byte[] source = _sources[FrameOf(tile.Source, step)];
                int alpha = source[texel + 3];
                bool partial = alpha > 0 && alpha < 255;
                moves = (moves && alpha < 255) || Moves(tile.Source, texel);
                halo = (halo && alpha < 255) || (partial && tile.IsHalo);
                for (int channel = 0; alpha > 0 && channel < Channels; channel++)
                {
                    int color = source[texel + channel];
                    wanted[channel] = ((color * alpha) + (wanted[channel] * (255 - alpha)) + 127) / 255;
                    if (partial)
                    {
                        byte[] blend = _blends[FrameOf(tile.Blend!, step)];
                        color = ToLevel(Linear[blend[texel + channel]]
                            + (Linear[drawn[channel]] * (1 - (blend[texel + 3] / 255.0))));
                    }

                    drawn[channel] = color;
                }
            }

            int error = 0;
            for (int channel = 0; channel < Channels; channel++)
            {
                error = Math.Max(error, Math.Abs(wanted[channel] - drawn[channel]));
            }

            return error;
        }

        private static int FrameOf(AtlasTile tile, int step) => tile.Frames[step % tile.Frames.Count];

        private bool Moves(AtlasTile tile, int texel)
        {
            byte[] first = _sources[tile.Frames[0]];
            for (int frame = 1; frame < tile.Frames.Count; frame++)
            {
                byte[] other = _sources[tile.Frames[frame]];
                for (int i = texel; i < texel + BytesPerPixel; i++)
                {
                    if (other[i] != first[i])
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Même convention que ReliefMeshBuilder.</summary>
        private int TexelOf(int pixel, TileFlips flips)
        {
            int right = _map.TileWidth - 1;
            int top = _map.TileHeight - 1;
            int x = pixel % _map.TileWidth;
            int y = pixel / _map.TileWidth;
            x = (flips & TileFlips.Horizontal) != 0 ? right - x : x;
            y = (flips & TileFlips.Vertical) != 0 ? top - y : y;
            (x, y) = (flips & TileFlips.Diagonal) != 0 ? (right - y, top - x) : (x, y);
            return (y * _map.TileWidth) + x;
        }

        /// <summary>Pixels de chaque image d'une planche.</summary>
        private static byte[][] Cut(TileSheet sheet)
        {
            byte[] image = sheet.ToImage();
            int rowBytes = sheet.TileWidth * BytesPerPixel;
            return Enumerable.Range(0, sheet.Count).Select(number =>
            {
                int bottom = sheet.Height - (((number / TileSheet.Columns) + 1) * sheet.TileHeight);
                int left = number % TileSheet.Columns * rowBytes;
                var tile = new byte[rowBytes * sheet.TileHeight];
                for (int row = 0; row < sheet.TileHeight; row++)
                {
                    Buffer.BlockCopy(
                        image, ((bottom + row) * sheet.Width * BytesPerPixel) + left, tile, row * rowBytes, rowBytes);
                }

                return tile;
            }).ToArray();
        }

        private static double ToLinear(double srgb) =>
            srgb <= 0.04045 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);

        private static int ToLevel(double linear)
        {
            double value = Math.Min(Math.Max(linear, 0), 1);
            return (int)Math.Round(
                255 * (value <= 0.0031308 ? value * 12.92 : (1.055 * Math.Pow(value, 1 / 2.4)) - 0.055));
        }

        private sealed class Drawn
        {
            public Drawn(AtlasTile source, AtlasTile? blend, TileFlips flips, bool isHalo)
            {
                Source = source;
                Blend = blend;
                Flips = flips;
                IsHalo = isHalo;
            }

            public AtlasTile Source { get; }

            /// <summary>Images ajustées, pour les seuls pixels semi-transparents.</summary>
            public AtlasTile? Blend { get; }

            public TileFlips Flips { get; }

            public bool IsHalo { get; }

            public override string ToString() => $"{Source.Frames[0]}/{Blend?.Frames[0]}/{(int)Flips}/{IsHalo}";
        }
    }
}
