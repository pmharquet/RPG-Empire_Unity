using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Relief
{
    public readonly struct Point2
    {
        public Point2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float X { get; }

        public float Y { get; }
    }

    public readonly struct Point3
    {
        public Point3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float X { get; }

        public float Y { get; }

        public float Z { get; }
    }

    /// <summary>
    /// Quads d'un même tileset, soit pour la découpe, soit pour le mélange. Quatre sommets par tuile, dans l'ordre
    /// bas gauche, haut gauche, haut droit, bas droit à l'écran ; la tuile du sommet i est Tiles[i / 4].
    /// </summary>
    public sealed class ReliefMeshPart
    {
        internal ReliefMeshPart(int tileset, bool blended, bool aboveCharacters, int layer)
        {
            Tileset = tileset;
            Blended = blended;
            AboveCharacters = aboveCharacters;
            Layer = layer;
        }

        public int Tileset { get; }

        /// <summary>
        /// Mélange : pixels sous TileAlpha.OpaqueThreshold, après toutes les découpes, par Layer croissant et sans
        /// écrire la profondeur. Découpe sinon : les autres pixels, profondeur écrite.
        /// </summary>
        public bool Blended { get; }

        /// <summary>
        /// Côté d'un mélange : ses tuiles viennent toutes des calques au-dessus des personnages, ou toutes de ceux
        /// du dessous. Faux pour une découpe, qui réunit les deux.
        /// </summary>
        public bool AboveCharacters { get; }

        /// <summary>
        /// Rang de dessin d'un mélange dans son bloc, à partir de 0, le dessous des personnages d'abord. Ce n'est pas
        /// un calque de la carte. -1 pour une découpe.
        /// </summary>
        public int Layer { get; }

        public List<Point3> Positions { get; } = new List<Point3>();

        public List<Point3> Normals { get; } = new List<Point3>();

        /// <summary>Position dans l'image de la tuile, de 0 à 1, origine en bas à gauche, retournements appliqués.</summary>
        public List<Point2> TilePositions { get; } = new List<Point2>();

        /// <summary>Avance vers la caméra, pour la profondeur seulement (voir DepthOrder).</summary>
        public List<float> DepthOffsets { get; } = new List<float>();

        /// <summary>Frames et durée d'animation de chaque quad.</summary>
        public List<TileDefinition> Tiles { get; } = new List<TileDefinition>();

        /// <summary>Triangles en sens horaire vus de la caméra (convention Unity).</summary>
        public List<int> Indices { get; } = new List<int>();
    }

    /// <summary>Bloc de carte : lignes et colonnes à l'écran, pas en z.</summary>
    public sealed class ReliefMeshBlock
    {
        internal ReliefMeshBlock(int x, int line, IReadOnlyList<ReliefMeshPart> parts)
        {
            X = x;
            Line = line;
            Parts = parts;
        }

        public int X { get; }

        public int Line { get; }

        /// <summary>Dans l'ordre de dessin.</summary>
        public IReadOnlyList<ReliefMeshPart> Parts { get; }
    }

    public static class ReliefMeshBuilder
    {
        public const int BlockSize = 20;

        private readonly struct Quad
        {
            public Quad(MapTile tile, int x, int line, int layer)
            {
                Tile = tile;
                X = x;
                Line = line;
                Layer = layer;
            }

            public MapTile Tile { get; }

            public int X { get; }

            public int Line { get; }

            public int Layer { get; }

            public int Tileset => Tile.Definition.Tileset;
        }

        public static List<ReliefMeshBlock> Build(ReliefMap map, ReliefSurfaces surfaces)
        {
            var blocks = new List<ReliefMeshBlock>();
            for (int line = 0; line < map.Height; line += BlockSize)
            {
                for (int x = 0; x < map.Width; x += BlockSize)
                {
                    blocks.Add(BuildBlock(map, surfaces, x, line));
                }
            }

            return blocks;
        }

        public static ReliefMeshBlock BuildBlock(ReliefMap map, ReliefSurfaces surfaces, int x, int line)
        {
            var cutouts = new SortedDictionary<int, ReliefMeshPart>();
            var stacksBelow = new List<List<Quad>>();
            var stacksAbove = new List<List<Quad>>();
            int right = Math.Min(x + BlockSize, map.Width);
            int top = Math.Min(line + BlockSize, map.Height);
            for (int row = line; row < top; row++)
            {
                for (int column = x; column < right; column++)
                {
                    var below = new List<Quad>();
                    var above = new List<Quad>();
                    for (int layer = FirstVisibleLayer(map, column, row); layer < map.Layers.Count; layer++)
                    {
                        MapTile tile = map.Layers[layer][column, row];
                        if (tile.IsEmpty || tile.Definition.Kind == TileKind.Shadow)
                        {
                            continue;
                        }

                        var quad = new Quad(tile, column, row, layer);
                        TileOpacity opacity = tile.Definition.Opacity;
                        if (opacity != TileOpacity.Translucent)
                        {
                            if (!cutouts.TryGetValue(quad.Tileset, out ReliefMeshPart part))
                            {
                                part = new ReliefMeshPart(quad.Tileset, false, false, -1);
                                cutouts.Add(quad.Tileset, part);
                            }

                            AddQuad(part, quad, map, surfaces);
                        }

                        if (opacity == TileOpacity.Blended || opacity == TileOpacity.Translucent)
                        {
                            (map.Layers[layer].AboveCharacters ? above : below).Add(quad);
                        }
                    }

                    stacksBelow.Add(below);
                    stacksAbove.Add(above);
                }
            }

            var parts = new List<ReliefMeshPart>(cutouts.Values);
            AddBlendedParts(parts, false, stacksBelow, map, surfaces);
            AddBlendedParts(parts, true, stacksAbove, map, surfaces);
            return new ReliefMeshBlock(x, line, parts);
        }

        /// <summary>
        /// Deux quads ne se recouvrent à l'écran que dans une même case : l'ordre des calques ne compte qu'à
        /// l'intérieur de chaque pile. Chaque partie prend donc le tileset qui attend au bas du plus grand nombre
        /// de piles, ce qui limite les appels de dessin.
        /// </summary>
        private static void AddBlendedParts(
            List<ReliefMeshPart> parts, bool aboveCharacters, List<List<Quad>> stacks, ReliefMap map,
            ReliefSurfaces surfaces)
        {
            var next = new int[stacks.Count];
            for (int order = parts.Count == 0 ? 0 : parts[parts.Count - 1].Layer + 1; ; order++)
            {
                var waiting = new SortedDictionary<int, int>();
                int best = 0;
                int most = 0;
                for (int i = 0; i < next.Length; i++)
                {
                    if (next[i] < stacks[i].Count)
                    {
                        int tileset = stacks[i][next[i]].Tileset;
                        waiting.TryGetValue(tileset, out int count);
                        waiting[tileset] = count + 1;
                    }
                }

                foreach (KeyValuePair<int, int> pair in waiting)
                {
                    if (pair.Value > most)
                    {
                        best = pair.Key;
                        most = pair.Value;
                    }
                }

                if (most == 0)
                {
                    return;
                }

                var part = new ReliefMeshPart(best, true, aboveCharacters, order);
                parts.Add(part);
                for (int i = 0; i < next.Length; i++)
                {
                    for (; next[i] < stacks[i].Count && stacks[i][next[i]].Tileset == best; next[i]++)
                    {
                        AddQuad(part, stacks[i][next[i]], map, surfaces);
                    }
                }
            }
        }

        /// <summary>Une tuile opaque cache toute la pile de sa case : rien n'est généré dessous.</summary>
        private static int FirstVisibleLayer(ReliefMap map, int x, int line)
        {
            for (int layer = map.Layers.Count - 1; layer > 0; layer--)
            {
                TileDefinition tile = map.Layers[layer][x, line].Definition;
                if (tile != null && tile.Opacity == TileOpacity.Opaque && tile.Kind != TileKind.Shadow)
                {
                    return layer;
                }
            }

            return 0;
        }

        private static void AddQuad(ReliefMeshPart part, Quad quad, ReliefMap map, ReliefSurfaces surfaces)
        {
            (MapTile tile, int x, int line, int layer) = (quad.Tile, quad.X, quad.Line, quad.Layer);
            TileSurface surface = surfaces[layer, x, line];
            int first = part.Positions.Count;
            float level = DepthOrder.TileLevel(layer, map.Layers[layer].AboveCharacters);
            Point3 bottomLeft = AddVertex(part, tile, x, line, 0, 0, surface.BottomLeft, layer, level);
            Point3 topLeft = AddVertex(part, tile, x, line, 0, 1, surface.TopLeft, layer, level);
            Point3 topRight = AddVertex(part, tile, x, line, 1, 1, surface.TopRight, layer, level);
            Point3 bottomRight = AddVertex(part, tile, x, line, 1, 0, surface.BottomRight, layer, level);

            Point3 normal = Normal(bottomLeft, topLeft, topRight, bottomRight);
            for (int i = 0; i < 4; i++)
            {
                part.Normals.Add(normal);
            }

            part.Tiles.Add(tile.Definition);
            foreach (int corner in new[] { 0, 1, 2, 0, 2, 3 })
            {
                part.Indices.Add(first + corner);
            }
        }

        private static Point3 AddVertex(
            ReliefMeshPart part, MapTile tile, int x, int line, int u, int v, float height, int layer, float level)
        {
            // Arrondi au pas de calque : y + z vaut alors exactement la ligne à l'écran, sans fissure possible.
            float y = (float)Math.Round(height / DepthOrder.LayerStep) * DepthOrder.LayerStep + DepthOrder.Lift(layer);
            var position = new Point3(x + u, y, line + v - y);
            part.Positions.Add(position);
            part.TilePositions.Add(SourcePoint(tile.Flips, u, v));
            part.DepthOffsets.Add(level - y);
            return position;
        }

        private static Point2 SourcePoint(TileFlips flips, float u, float v)
        {
            float x = (flips & TileFlips.Horizontal) != 0 ? 1 - u : u;
            float y = (flips & TileFlips.Vertical) != 0 ? 1 - v : v;

            // Tiled échange x et y avec un axe vers le bas, d'où les compléments à 1.
            return (flips & TileFlips.Diagonal) != 0 ? new Point2(1 - y, 1 - x) : new Point2(x, y);
        }

        /// <summary>Normale moyenne du quad, toujours tournée vers la caméra.</summary>
        internal static Point3 Normal(Point3 a, Point3 b, Point3 c, Point3 d)
        {
            float ux = c.X - a.X, uy = c.Y - a.Y, uz = c.Z - a.Z;
            float vx = d.X - b.X, vy = d.Y - b.Y, vz = d.Z - b.Z;
            float x = uy * vz - uz * vy;
            float y = uz * vx - ux * vz;
            float z = ux * vy - uy * vx;
            float length = (float)Math.Sqrt(x * x + y * y + z * z);
            return new Point3(x / length, y / length, z / length);
        }
    }
}
