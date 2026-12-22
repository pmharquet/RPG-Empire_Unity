using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Tests.EditMode.Relief
{
    /// <summary>
    /// Cartes en texte, une lettre par tuile, première ligne en haut. Textures générées : chaque nature a sa
    /// couleur et chaque texel est reconnaissable, ce qui révèle tout retournement ou décalage.
    /// </summary>
    internal static class SyntheticMap
    {
        private static readonly Dictionary<char, (TileKind Kind, TileOpacity Opacity, Sides LowSides)> Legend =
            new Dictionary<char, (TileKind, TileOpacity, Sides)>
            {
                ['.'] = (TileKind.Floor, TileOpacity.Opaque, Sides.None),
                ['#'] = (TileKind.Cliff, TileOpacity.Opaque, Sides.None),
                ['W'] = (TileKind.Wall, TileOpacity.Opaque, Sides.None),
                ['w'] = (TileKind.Wall, TileOpacity.Cutout, Sides.None),
                ['s'] = (TileKind.Stairs, TileOpacity.Opaque, Sides.None),
                ['~'] = (TileKind.Water, TileOpacity.Opaque, Sides.None),
                ['n'] = (TileKind.Top, TileOpacity.Opaque, Sides.North),
                ['e'] = (TileKind.Top, TileOpacity.Opaque, Sides.East),
                ['o'] = (TileKind.Top, TileOpacity.Opaque, Sides.West),
                ['['] = (TileKind.Top, TileOpacity.Opaque, Sides.North | Sides.West),
                [']'] = (TileKind.Top, TileOpacity.Opaque, Sides.North | Sides.East),
                ['R'] = (TileKind.Roof, TileOpacity.Cutout, Sides.None),
                ['p'] = (TileKind.Prop, TileOpacity.Cutout, Sides.None),
                ['c'] = (TileKind.Canopy, TileOpacity.Cutout, Sides.None),
                ['v'] = (TileKind.Overlay, TileOpacity.Translucent, Sides.None),
                ['h'] = (TileKind.Overlay, TileOpacity.Translucent, Sides.None),
                ['m'] = (TileKind.Floor, TileOpacity.Blended, Sides.None),
                ['x'] = (TileKind.Shadow, TileOpacity.Translucent, Sides.None),
            };

        private static readonly Dictionary<char, TileDefinition> Definitions = Legend.ToDictionary(
            pair => pair.Key,
            pair => new TileDefinition(TilesetOf(pair.Key), pair.Key, pair.Value.Kind, pair.Value.Opacity, pair.Value.LowSides));

        /// <summary>Trois tilesets : m et v partagent le même, h en a un autre.</summary>
        public static int TilesetOf(char symbol) => symbol % 3;

        /// <summary>« ^ » devant le nom : calque peint au-dessus des personnages.</summary>
        public static ReliefMap Parse(params (string Name, string Rows)[] layers) =>
            new ReliefMap(layers.Select(layer => ParseLayer(layer.Name, layer.Rows)).ToList());

        public static TileDefinition Tile(char symbol) => Definitions[symbol];

        public static uint Texel(TileDefinition tile, int frame, int x, int y)
        {
            byte alpha = 255;
            if (tile.Opacity == TileOpacity.Cutout)
            {
                alpha = (byte)((x / 6 + y / 6) % 3 == 0 ? 0 : 255);
            }
            else if (tile.Opacity == TileOpacity.Translucent)
            {
                alpha = (byte)(x * 5 + 8);
            }
            else if (tile.Opacity == TileOpacity.Blended)
            {
                alpha = (byte)Math.Max(0, Math.Min(255, x * 8 - 64));
            }

            return Pixels.Pack((byte)(x * 5), (byte)(y * 5), (byte)(tile.LocalId * 2), alpha);
        }

        /// <summary>Carte tirée au hasard : toutes les natures et tous les retournements, sans aucune logique.</summary>
        public static ReliefMap Random(int seed, int width, int height)
        {
            var random = new System.Random(seed);
            char[] symbols = Legend.Keys.ToArray();
            var layers = new List<ReliefLayer>();
            for (int i = 0; i < 12; i++)
            {
                var layer = new ReliefLayer($"calque-{i}", i >= 8, width, height);
                for (int cell = 0; cell < width * height; cell++)
                {
                    if (i == 0 || random.Next(3) == 0)
                    {
                        layer[cell % width, cell / width] = new MapTile(
                            Definitions[symbols[random.Next(symbols.Length)]], (TileFlips)random.Next(8));
                    }
                }

                layers.Add(layer);
            }

            return new ReliefMap(layers);
        }

        private static ReliefLayer ParseLayer(string name, string text)
        {
            string[] rows = text.Split(new[] { '\n', '\r', '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(row => row.Trim()).Where(row => row.Length > 0).ToArray();
            var layer = new ReliefLayer(name, name[0] == '^', rows[0].Length, rows.Length);
            for (int row = 0; row < rows.Length; row++)
            {
                for (int x = 0; x < rows[row].Length; x++)
                {
                    if (rows[row][x] != '_')
                    {
                        layer[x, rows.Length - 1 - row] = new MapTile(Definitions[rows[row][x]]);
                    }
                }
            }

            return layer;
        }
    }
}
