using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>
    /// Texels semi-transparents de la carte, ajustés à leurs fonds (docs/rendu.md, « Mélange ajusté à l'import ») :
    /// mélangés en linéaire par le GPU, ils donnent l'image que le jeu d'origine obtient en sRGB.
    /// </summary>
    public sealed class FittedAtlas : TileSheet
    {
        /// <summary>Écart accepté avec le jeu d'origine, en niveaux sur 255.</summary>
        public const int Tolerance = 3;

        /// <summary>Pixels de la carte hors tolérance à partir desquels une pose reçoit ses propres images.</summary>
        private const int CopyThreshold = 200;

        /// <summary>Part des fonds de personnage, inconnus à l'import, dans l'ajustement des calques du haut.</summary>
        private const double CharacterWeight = 0.25;

        private const int Channels = 3;

        private static readonly byte[] CharacterLevels = { 32, 96, 192 };

        private readonly TileAtlas _source;
        private readonly List<Pose> _poses = new List<Pose>();
        private readonly Dictionary<(int Layer, int X, int Line), Pose> _cells =
            new Dictionary<(int, int, int), Pose>();

        // Pour chaque combinaison de retournements, le texel montré par chaque pixel affiché.
        private readonly int[][] _texels;

        private SortedDictionary<(int Number, int Copy), Image> _images =
            new SortedDictionary<(int Number, int Copy), Image>();

        private FittedAtlas(TileAtlas source)
            : base(source.TileWidth, source.TileHeight)
        {
            _source = source;
            _texels = Enumerable.Range(0, 8).Select(flips => ReadTexels((TileFlips)flips)).ToArray();
        }

        /// <summary>Nombre de poses qui ont leurs propres images.</summary>
        public int CopyCount { get; private set; }

        /// <summary>Pixels de la carte hors tolérance, moyenne des frames d'animation.</summary>
        public double WrongPixelCount { get; private set; }

        public static FittedAtlas Build(TileAtlas source, ReliefPlan relief)
        {
            var atlas = new FittedAtlas(source);
            atlas.ReadPoses(relief);
            atlas.Fit();
            atlas.Measure();
            if (atlas.ChooseCopies())
            {
                atlas.Fit();
                atlas.Measure();
            }

            atlas.Store();
            return atlas;
        }

        /// <summary>Images d'une tuile mélangée visible, pour la case où elle est posée.</summary>
        /// <exception cref="InvalidOperationException">Tuile cachée, ou absente du relief.</exception>
        public AtlasTile TileAt(int layer, int x, int line) =>
            _cells.TryGetValue((layer, x, line), out Pose? pose) && pose.Fitted != null
                ? pose.Fitted
                : throw new InvalidOperationException($"Case ({x}, {line}), calque {layer} : aucune tuile visible.");

        private void ReadPoses(ReliefPlan relief)
        {
            var known = new Dictionary<(Pose?, AtlasTile, TileFlips), Pose>();
            for (int line = 0; line < relief.Map.Height; line++)
            {
                for (int x = 0; x < relief.Map.Width; x++)
                {
                    Pose? top = null;
                    for (int layer = 0; layer < relief.Map.Layers.Count; layer++)
                    {
                        MapTile placed = relief.Map.Layers[layer][x, line];
                        if (placed.IsEmpty || placed.Definition.Kind == TileKind.Shadow)
                        {
                            continue;
                        }

                        AtlasTile tile = relief.TileOf(placed.Definition);
                        Pose? below = tile.Opacity == TileOpacity.Opaque ? null : top;
                        if (!known.TryGetValue((below, tile, placed.Flips), out top))
                        {
                            top = new Pose(below, tile, placed.Flips, _poses.Count);
                            known.Add((below, tile, placed.Flips), top);
                            _poses.Add(top);
                        }

                        top.IsAboveCharacters |= relief.Map.Layers[layer].AboveCharacters;
                        if (tile.HasPartialAlpha)
                        {
                            _cells[(layer, x, line)] = top;
                        }
                    }

                    if (top != null)
                    {
                        top.TopCount++;
                    }

                    for (Pose? pose = top; pose != null; pose = pose.Below)
                    {
                        pose.Count++;
                    }
                }
            }
        }

        private void Fit()
        {
            _images = new SortedDictionary<(int Number, int Copy), Image>();
            foreach (Pose pose in _poses.Where(pose => pose.Count > 0 && pose.Tile.HasPartialAlpha))
            {
                for (int frame = 0; frame < pose.FrameCount; frame++)
                {
                    (int, int) key = (pose.NumberAt(frame), pose.Copy);
                    if (!_images.TryGetValue(key, out Image image))
                    {
                        image = new Image();
                        _images.Add(key, image);
                    }

                    image.Uses.Add((pose, frame));
                }
            }

            KeyValuePair<(int Number, int Copy), Image>[] images = _images.ToArray();
            int pixelCount = TileWidth * TileHeight;
            Parallel.For(
                0, images.Length,
                () => (Fit: new BlendFit(pixelCount), Backdrop: new byte[pixelCount * Channels]),
                (i, _, work) =>
                {
                    Fit(images[i].Key.Number, images[i].Value, work.Fit, work.Backdrop);
                    return work;
                },
                _ => { });
        }

        private void Fit(int number, Image image, BlendFit fit, byte[] backdrop)
        {
            fit.Start(_source.PixelsOf(number));
            double total = 0;
            foreach ((Pose pose, int frame) in image.Uses)
            {
                double weight = pose.Count / (double)pose.FrameCount;
                total += weight;
                Array.Clear(backdrop, 0, backdrop.Length);
                Draw(pose.Below, frame, backdrop);
                fit.Add(backdrop, _texels[(int)pose.Flips], weight);
            }

            if (image.Uses.Any(use => use.Pose.IsAboveCharacters))
            {
                double weight = CharacterWeight * total / Math.Pow(CharacterLevels.Length, Channels);
                foreach (byte r in CharacterLevels)
                {
                    foreach (byte g in CharacterLevels)
                    {
                        foreach (byte b in CharacterLevels)
                        {
                            fit.Add((r, g, b), weight);
                        }
                    }
                }
            }

            image.Pixels = fit.Solve();
        }

        /// <summary>Peint une pile comme le jeu d'origine.</summary>
        private void Draw(Pose? pose, int frame, byte[] target)
        {
            if (pose == null)
            {
                return;
            }

            Draw(pose.Below, frame, target);
            byte[] source = _source.PixelsOf(pose.NumberAt(frame));
            int[] texels = _texels[(int)pose.Flips];
            for (int pixel = 0; pixel < texels.Length; pixel++)
            {
                int texel = texels[pixel] * BytesPerPixel;
                byte alpha = source[texel + 3];
                for (int channel = 0; alpha > 0 && channel < Channels; channel++)
                {
                    ref byte value = ref target[(pixel * Channels) + channel];
                    value = SrgbMath.Mix(source[texel + channel], alpha, value);
                }
            }
        }

        /// <summary>Compare chaque pile au jeu d'origine et impute ses pixels faux à la tuile visible.</summary>
        private void Measure()
        {
            Pose[] tops = _poses.Where(pose => pose.TopCount > 0 && pose.IsMixed).ToArray();
            var wrong = new int[tops.Length][];
            Parallel.For(0, tops.Length, i => wrong[i] = Measure(tops[i]));

            WrongPixelCount = 0;
            _poses.ForEach(pose => pose.WrongPixelCount = 0);
            for (int i = 0; i < tops.Length; i++)
            {
                double weight = tops[i].TopCount / (double)tops[i].FrameCount;
                int rank = 0;
                for (Pose? pose = tops[i]; pose != null; pose = pose.Below)
                {
                    pose.WrongPixelCount += weight * wrong[i][rank];
                    WrongPixelCount += weight * wrong[i][rank++];
                }
            }
        }

        /// <returns>Pixels faux de chaque tuile de la pile, celle du dessus en premier.</returns>
        private int[] Measure(Pose top)
        {
            var stack = new List<Pose>();
            for (Pose? pose = top; pose != null; pose = pose.Below)
            {
                stack.Add(pose);
            }

            int pixelCount = TileWidth * TileHeight;
            var wrong = new int[stack.Count];
            var wanted = new byte[pixelCount * Channels];
            var drawn = new byte[pixelCount * Channels];
            var owners = new int[pixelCount];
            for (int frame = 0; frame < top.FrameCount; frame++)
            {
                Array.Clear(wanted, 0, wanted.Length);
                Array.Clear(drawn, 0, drawn.Length);
                Draw(top, frame, wanted);
                for (int rank = stack.Count - 1; rank >= 0; rank--)
                {
                    DrawFitted(stack[rank], rank, frame, drawn, owners);
                }

                for (int pixel = 0; pixel < pixelCount; pixel++)
                {
                    int error = 0;
                    for (int i = pixel * Channels; i < (pixel + 1) * Channels; i++)
                    {
                        error = Math.Max(error, Math.Abs(wanted[i] - drawn[i]));
                    }

                    if (error > Tolerance)
                    {
                        wrong[owners[pixel]]++;
                    }
                }
            }

            return wrong;
        }

        /// <summary>Peint une tuile comme le GPU : texels opaques tels quels, les autres ajustés.</summary>
        private void DrawFitted(Pose pose, int rank, int frame, byte[] target, int[] owners)
        {
            int number = pose.NumberAt(frame);
            byte[] source = _source.PixelsOf(number);
            byte[] fitted = pose.Tile.HasPartialAlpha ? _images[(number, pose.Copy)].Pixels : source;
            int[] texels = _texels[(int)pose.Flips];
            for (int pixel = 0; pixel < texels.Length; pixel++)
            {
                int texel = texels[pixel] * BytesPerPixel;
                byte alpha = source[texel + 3];
                if (alpha == 0)
                {
                    continue;
                }

                owners[pixel] = rank;
                for (int channel = 0; channel < Channels; channel++)
                {
                    ref byte value = ref target[(pixel * Channels) + channel];
                    value = BlendFit.IsPartial(alpha)
                        ? SrgbMath.ToByte(
                            SrgbMath.Linear[fitted[texel + channel]]
                            + (SrgbMath.Linear[value] * (1 - (fitted[texel + 3] / 255.0))))
                        : source[texel + channel];
                }
            }
        }

        /// <summary>Les poses les plus fausses d'abord, tant que la texture a de la place.</summary>
        private bool ChooseCopies()
        {
            int room = MaxTiles - _images.Count;
            foreach (Pose pose in _poses.Where(pose => pose.WrongPixelCount >= CopyThreshold)
                .OrderByDescending(pose => pose.WrongPixelCount).ThenBy(pose => pose.Index))
            {
                int cost = pose.Tile.Frames.Distinct().Count();
                if (pose.Tile.HasPartialAlpha && cost <= room)
                {
                    room -= cost;
                    pose.Copy = ++CopyCount;
                }
            }

            return CopyCount > 0;
        }

        private void Store()
        {
            var numbers = new Dictionary<(int, int), int>();
            foreach (KeyValuePair<(int Number, int Copy), Image> item in _images)
            {
                numbers.Add(item.Key, Add(item.Value.Pixels, _source.EmissionOf(item.Key.Number)));
            }

            foreach (Pose pose in _poses.Where(pose => pose.Count > 0 && pose.Tile.HasPartialAlpha))
            {
                pose.Fitted = new AtlasTile(
                    pose.Tile.Frames.Select(number => numbers[(number, pose.Copy)]).ToArray(),
                    pose.Tile.FrameDurationMs, pose.Tile.Opacity);
            }

            _images.Clear();
        }

        /// <summary>Même convention que ReliefMeshBuilder ; une diagonale suppose des tuiles carrées.</summary>
        private int[] ReadTexels(TileFlips flips)
        {
            var texels = new int[TileWidth * TileHeight];
            for (int pixel = 0; pixel < texels.Length; pixel++)
            {
                int x = pixel % TileWidth;
                int y = pixel / TileWidth;
                x = (flips & TileFlips.Horizontal) != 0 ? TileWidth - 1 - x : x;
                y = (flips & TileFlips.Vertical) != 0 ? TileHeight - 1 - y : y;
                (x, y) = (flips & TileFlips.Diagonal) != 0 ? (TileWidth - 1 - y, TileHeight - 1 - x) : (x, y);
                texels[pixel] = (y * TileWidth) + x;
            }

            return texels;
        }

        /// <summary>Tuile, retournements et tuiles dessous jusqu'à la première opaque : ses fonds.</summary>
        private sealed class Pose
        {
            public Pose(Pose? below, AtlasTile tile, TileFlips flips, int index)
            {
                Below = below;
                Tile = tile;
                Flips = flips;
                Index = index;
                FrameCount = Math.Max(tile.Frames.Count, below?.FrameCount ?? 1);
                IsMixed = tile.HasPartialAlpha || (below?.IsMixed ?? false);
            }

            public Pose? Below { get; }

            public AtlasTile Tile { get; }

            public TileFlips Flips { get; }

            public int Index { get; }

            /// <summary>Images de la pile : la même frame de toutes ses tuiles à la fois.</summary>
            public int FrameCount { get; }

            /// <summary>Vrai si la pile contient des texels mélangés.</summary>
            public bool IsMixed { get; }

            public bool IsAboveCharacters { get; set; }

            /// <summary>Cases où la tuile est visible.</summary>
            public int Count { get; set; }

            /// <summary>Cases où elle est au sommet de la pile.</summary>
            public int TopCount { get; set; }

            public double WrongPixelCount { get; set; }

            /// <summary>0 : images communes à toutes les poses de la tuile.</summary>
            public int Copy { get; set; }

            public AtlasTile? Fitted { get; set; }

            public int NumberAt(int frame) => Tile.Frames[frame % Tile.Frames.Count];
        }

        private sealed class Image
        {
            public List<(Pose Pose, int Frame)> Uses { get; } = new List<(Pose, int)>();

            public byte[] Pixels { get; set; } = Array.Empty<byte>();
        }
    }
}
