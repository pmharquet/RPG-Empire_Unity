using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Tests.EditMode.Relief
{
    /// <summary>Texel RGBA d'une tuile, repère de l'image source : x à droite, y vers le bas.</summary>
    internal delegate uint TexelReader(TileDefinition tile, int frame, int x, int y);

    /// <summary>Rectangle de carte en tuiles, ligne du bas comptée depuis le bas.</summary>
    internal readonly struct View
    {
        public View(int x, int line, int width, int height)
        {
            X = x;
            Line = line;
            Width = width;
            Height = height;
        }

        public int X { get; }

        public int Line { get; }

        public int Width { get; }

        public int Height { get; }
    }

    /// <summary>Personnage d'essai : rectangle uni dont le bas central est aux pieds, plus une marge dessous.</summary>
    internal readonly struct Sprite
    {
        public Sprite(double x, double line, double width, double height, double below = 0)
        {
            X = x;
            Line = line;
            Width = width;
            Height = height;
            Below = below;
        }

        public double X { get; }

        public double Line { get; }

        public double Width { get; }

        /// <summary>Hauteur au-dessus des pieds.</summary>
        public double Height { get; }

        public double Below { get; }
    }

    internal static class Pixels
    {
        public const int TileSize = 48;
        public const uint SpriteColor = 0xFF00FFFF;

        public static uint Pack(byte r, byte g, byte b, byte a) => (uint)(r << 24 | g << 16 | b << 8 | a);

        public static int Alpha(uint color) => (int)(color & 255);

        /// <summary>Mélange 8 bits, arrondi au plus proche, sur un fond opaque.</summary>
        public static uint Blend(uint source, uint target)
        {
            int alpha = Alpha(source);
            if (alpha == 255 || alpha == 0)
            {
                return alpha == 0 ? target : source;
            }

            uint result = 255;
            for (int shift = 8; shift < 32; shift += 8)
            {
                int s = (int)(source >> shift & 255);
                int t = (int)(target >> shift & 255);
                result |= (uint)((s * alpha + t * (255 - alpha) + 127) / 255) << shift;
            }

            return result;
        }

        public static int CountDifferences(uint[] a, uint[] b)
        {
            int count = 0;
            for (int i = 0; i < a.Length; i++)
            {
                count += a[i] != b[i] ? 1 : 0;
            }

            return count;
        }
    }

    /// <summary>Vérité terrain : les calques peints l'un sur l'autre comme dans le jeu d'origine, sans ombres.</summary>
    internal static class LayerComposer
    {
        /// <summary>cutoff nul : vrai mélange. Sinon, découpe des pixels sous ce seuil d'alpha.</summary>
        public static uint[] Compose(
            ReliefMap map, View view, TexelReader texels, int frame = 0, int cutoff = 0, Sprite? sprite = null)
        {
            const int size = Pixels.TileSize;
            int width = view.Width * size;
            int height = view.Height * size;
            var image = new uint[width * height];
            Array.Fill(image, 255u);
            bool drawn = !sprite.HasValue;
            foreach (ReliefLayer layer in map.Layers)
            {
                if (layer.AboveCharacters && !drawn)
                {
                    DrawSprite(image, view, sprite.Value);
                    drawn = true;
                }

                for (int row = 0; row < view.Height; row++)
                {
                    for (int column = 0; column < view.Width; column++)
                    {
                        MapTile tile = layer[view.X + column, view.Line + view.Height - 1 - row];
                        if (!tile.IsEmpty && tile.Definition.Kind != TileKind.Shadow)
                        {
                            DrawTile(image, width, column * size, row * size, tile, texels, frame, cutoff);
                        }
                    }
                }
            }

            if (!drawn)
            {
                DrawSprite(image, view, sprite.Value);
            }

            return image;
        }

        private static void DrawTile(
            uint[] image, int width, int left, int top, MapTile tile, TexelReader texels, int frame, int cutoff)
        {
            const int size = Pixels.TileSize;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Tiled retourne en diagonale, puis à l'horizontale, puis à la verticale : on remonte.
                    int sourceX = (tile.Flips & TileFlips.Horizontal) != 0 ? size - 1 - x : x;
                    int sourceY = (tile.Flips & TileFlips.Vertical) != 0 ? size - 1 - y : y;
                    bool diagonal = (tile.Flips & TileFlips.Diagonal) != 0;
                    uint color = diagonal
                        ? texels(tile.Definition, frame, sourceY, sourceX)
                        : texels(tile.Definition, frame, sourceX, sourceY);
                    if (cutoff > 0)
                    {
                        color = Pixels.Alpha(color) >= cutoff ? color | 255 : 0;
                    }

                    int at = (top + y) * width + left + x;
                    image[at] = Pixels.Blend(color, image[at]);
                }
            }
        }

        private static void DrawSprite(uint[] image, View view, Sprite sprite)
        {
            const int size = Pixels.TileSize;
            int width = view.Width * size;
            int height = view.Height * size;
            for (int y = 0; y < height; y++)
            {
                double line = view.Line + view.Height - (y + 0.5) / size;
                if (line < sprite.Line - sprite.Below || line >= sprite.Line + sprite.Height)
                {
                    continue;
                }

                for (int x = 0; x < width; x++)
                {
                    if (Math.Abs(view.X + (x + 0.5) / size - sprite.X) < sprite.Width / 2)
                    {
                        image[y * width + x] = Pixels.SpriteColor;
                    }
                }
            }
        }
    }

    internal enum DepthMode
    {
        /// <summary>Profondeur des positions seules.</summary>
        Positions,

        /// <summary>Profondeur des positions avancées de DepthOffsets.</summary>
        Offsets,
    }

    /// <summary>
    /// Rendu logiciel du maillage : caméra orthographique à 45° compensée en simple précision, sommets arrondis
    /// au 1/256 de pixel et règle « haut gauche » comme sur un GPU, tampon de profondeur, opaques puis
    /// transparents.
    /// </summary>
    internal sealed class SoftwareRasterizer
    {
        private const float Sine45 = 0.70710678f;
        private const float Compensation = 1.41421356f;
        private const int SubPixels = 256;

        private readonly View _view;
        private readonly DepthMode _mode;
        private readonly uint[] _color;
        private readonly float[] _depth;
        private readonly int _width;
        private readonly int _height;

        private SoftwareRasterizer(View view, DepthMode mode)
        {
            _view = view;
            _mode = mode;
            _width = view.Width * Pixels.TileSize;
            _height = view.Height * Pixels.TileSize;
            _color = new uint[_width * _height];
            _depth = new float[_color.Length];
            Array.Fill(_color, 255u);
            Array.Fill(_depth, float.MaxValue);
        }

        private readonly struct Vertex
        {
            public Vertex(long x, long y, float depth, Point2 tile)
            {
                X = x;
                Y = y;
                Depth = depth;
                Tile = tile;
            }

            public long X { get; }

            public long Y { get; }

            public float Depth { get; }

            public Point2 Tile { get; }
        }

        public static uint[] Render(
            IEnumerable<ReliefMeshBlock> blocks, View view, TexelReader texels, DepthMode mode, int frame = 0,
            int cutoff = 0, Sprite? sprite = null, float ground = 0)
        {
            var target = new SoftwareRasterizer(view, mode);
            var visible = new List<ReliefMeshBlock>();
            foreach (ReliefMeshBlock block in blocks)
            {
                if (block.X < view.X + view.Width && block.X + ReliefMeshBuilder.BlockSize > view.X
                    && block.Line < view.Line + view.Height && block.Line + ReliefMeshBuilder.BlockSize > view.Line)
                {
                    visible.Add(block);
                }
            }

            foreach (bool blended in new[] { false, true })
            {
                foreach (ReliefMeshBlock block in visible)
                {
                    foreach (ReliefMeshPart part in block.Parts)
                    {
                        if (part.Blended == blended)
                        {
                            target.DrawPart(part, texels, frame, cutoff);
                        }
                    }
                }

                if (!blended && sprite.HasValue)
                {
                    target.DrawSprite(sprite.Value, ground);
                }
            }

            return target._color;
        }

        private void DrawPart(ReliefMeshPart part, TexelReader texels, int frame, int cutoff)
        {
            // cutoff nul : le partage exact entre découpe et mélange. Sinon, tout en découpe à ce seuil.
            bool blend = part.Blended && cutoff == 0;
            for (int i = 0; i < part.Indices.Count; i += 3)
            {
                TileDefinition tile = part.Tiles[part.Indices[i] / 4];
                DrawTriangle(
                    Transform(part, part.Indices[i]), Transform(part, part.Indices[i + 1]),
                    Transform(part, part.Indices[i + 2]),
                    (u, v) =>
                    {
                        uint color = texels(tile, frame, Texel(u), Pixels.TileSize - 1 - Texel(v));
                        bool kept = cutoff > 0
                            ? Pixels.Alpha(color) >= cutoff
                            : Pixels.Alpha(color) / 255f >= TileAlpha.OpaqueThreshold != blend;
                        return !kept ? 0 : blend ? color : color | 255;
                    },
                    blend);
            }
        }

        private void DrawSprite(Sprite sprite, float ground)
        {
            float left = (float)(sprite.X - sprite.Width / 2);
            float right = (float)(sprite.X + sprite.Width / 2);
            float bottom = (float)(ground - sprite.Below);
            float top = (float)(ground + sprite.Height);
            float z = (float)(sprite.Line - ground);
            float offset = _mode == DepthMode.Offsets ? DepthOrder.CharacterOffset(ground) : 0;
            Vertex a = Transform(new Point3(left, bottom, z), offset, default);
            Vertex b = Transform(new Point3(left, top, z), offset, default);
            Vertex c = Transform(new Point3(right, top, z), offset, default);
            Vertex d = Transform(new Point3(right, bottom, z), offset, default);
            DrawTriangle(a, b, c, (u, v) => Pixels.SpriteColor, false);
            DrawTriangle(a, c, d, (u, v) => Pixels.SpriteColor, false);
        }

        private static int Texel(double coordinate) =>
            Math.Max(0, Math.Min(Pixels.TileSize - 1, (int)Math.Floor(coordinate * Pixels.TileSize)));

        private Vertex Transform(ReliefMeshPart part, int index) => Transform(
            part.Positions[index], _mode == DepthMode.Offsets ? part.DepthOffsets[index] : 0,
            part.TilePositions[index]);

        private Vertex Transform(Point3 position, float offset, Point2 tile)
        {
            float up = (Sine45 * position.Y + Sine45 * position.Z) * Compensation;
            float depth = Sine45 * (position.Z - offset) - Sine45 * (position.Y + offset);
            float x = (position.X - _view.X) * Pixels.TileSize;
            float y = (_view.Line + _view.Height - up) * Pixels.TileSize;
            return new Vertex((long)Math.Round(x * SubPixels), (long)Math.Round(y * SubPixels), depth, tile);
        }

        private void DrawTriangle(Vertex a, Vertex b, Vertex c, Func<double, double, uint> shade, bool blend)
        {
            long area = Edge(a, b, c.X, c.Y);
            if (area <= 0)
            {
                // Sens horaire à l'écran (y vers le bas) : aire positive. Le reste est vu de dos.
                return;
            }

            int minX = PixelBound(Math.Min(a.X, Math.Min(b.X, c.X)), _width);
            int maxX = PixelBound(Math.Max(a.X, Math.Max(b.X, c.X)) + SubPixels, _width);
            int minY = PixelBound(Math.Min(a.Y, Math.Min(b.Y, c.Y)), _height);
            int maxY = PixelBound(Math.Max(a.Y, Math.Max(b.Y, c.Y)) + SubPixels, _height);
            for (int y = minY; y < maxY; y++)
            {
                for (int x = minX; x < maxX; x++)
                {
                    long px = x * SubPixels + SubPixels / 2;
                    long py = y * SubPixels + SubPixels / 2;
                    long wa = Edge(b, c, px, py);
                    long wb = Edge(c, a, px, py);
                    long wc = Edge(a, b, px, py);
                    if (!Covers(wa, b, c) || !Covers(wb, c, a) || !Covers(wc, a, b))
                    {
                        continue;
                    }

                    double ka = (double)wa / area;
                    double kb = (double)wb / area;
                    double kc = (double)wc / area;
                    var depth = (float)(ka * a.Depth + kb * b.Depth + kc * c.Depth);
                    int at = y * _width + x;
                    if (depth > _depth[at])
                    {
                        continue;
                    }

                    uint color = shade(
                        ka * a.Tile.X + kb * b.Tile.X + kc * c.Tile.X, ka * a.Tile.Y + kb * b.Tile.Y + kc * c.Tile.Y);
                    if (Pixels.Alpha(color) == 0)
                    {
                        continue;
                    }

                    _color[at] = Pixels.Blend(color, _color[at]);
                    if (!blend)
                    {
                        _depth[at] = depth;
                    }
                }
            }
        }

        private static int PixelBound(long coordinate, int size) =>
            (int)Math.Max(0, Math.Min(size, (long)Math.Floor((double)coordinate / SubPixels)));

        private static long Edge(Vertex from, Vertex to, long x, long y) =>
            (to.X - from.X) * (y - from.Y) - (to.Y - from.Y) * (x - from.X);

        /// <summary>Un pixel posé sur une arête n'appartient qu'au triangle dont elle est le haut ou la gauche.</summary>
        private static bool Covers(long weight, Vertex from, Vertex to)
        {
            bool topLeft = to.Y < from.Y || (to.Y == from.Y && to.X > from.X);
            return weight > 0 || (weight == 0 && topLeft);
        }
    }
}
