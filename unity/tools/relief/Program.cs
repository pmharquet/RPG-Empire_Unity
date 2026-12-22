using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Tests.EditMode.Relief;
using RpgEmpire.Tiled;

namespace RpgEmpire.Tools.Relief
{
    /// <summary>
    /// rapport : conflits, écarts du solveur seul avec le relevé, taille du maillage.
    /// visible : appels de dessin et triangles du décor au pire endroit de la carte.
    /// rebords : cases de Ledges, « x ligne niveau de marche, niveau dessiné, 1 pour une arche ».
    /// surfaces fichier.txt : hauteurs de chaque tuile, pour sous_volumes.py.
    /// temps : durée et mémoire de la construction, étape par étape.
    /// pixels [frame] : maillage contre calques peints, zone du Port d'abord, puis toute la carte.
    /// personnage [n] : n sprites par bloc de 20 × 20, contre l'ordre d'origine.
    /// image x ligne largeur hauteur fichier.png : calques, maillage et hauteurs côte à côte.
    /// </summary>
    internal static class Program
    {
        private const int Workers = 4;

        private static int Main(string[] arguments)
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            int[] numbers = arguments.Skip(1).Where(text => int.TryParse(text, out _)).Select(int.Parse).ToArray();
            switch (arguments.FirstOrDefault())
            {
                case "rapport":
                    return Report();
                case "visible":
                    return PrintWorstView();
                case "temps":
                    return MeasureConstruction();
                case "rebords":
                    foreach (PlateauLedge ledge in GameMap.Instance.Surfaces.Ledges)
                    {
                        Console.WriteLine(FormattableString.Invariant(
                            $"{ledge.X} {ledge.Line} {ledge.WalkedLevel} {ledge.DrawnLevel} {(ledge.IsArch ? 1 : 0)}"));
                    }

                    return 0;
                case "surfaces" when arguments.Length == 2:
                    return DumpSurfaces(arguments[1]);
                case "pixels":
                    return ComparePixels(numbers.FirstOrDefault());
                case "personnage":
                    return CheckCharacters(numbers.Length > 0 ? numbers[0] : 8);
                case "image" when numbers.Length == 4 && arguments.Length == 6:
                    WriteImage(new View(numbers[0], numbers[1], numbers[2], numbers[3]), arguments[5]);
                    return 0;
                default:
                    Console.Error.WriteLine("usage : rapport | visible | temps | rebords | surfaces f.txt | pixels [frame] | personnage [n] | image x l w h f.png");
                    return 2;
            }
        }

        private static IEnumerable<View> Tiles()
        {
            const int size = ReliefMeshBuilder.BlockSize;
            ReliefMap map = GameMap.Instance.Map;
            for (int cell = 0; cell < map.Width * map.Height / (size * size); cell++)
            {
                yield return new View(cell % (map.Width / size) * size, cell / (map.Width / size) * size, size, size);
            }
        }

        private static int Report()
        {
            GameMap game = GameMap.Instance;
            Console.WriteLine($"tuiles non classées : {game.Unclassified.Count} {string.Join(", ", game.Unclassified.Keys.Take(20))}");
            PrintConflicts("relevé + solveur", game.Ground);

            GroundRelief alone = GroundSolver.Solve(game.Map);
            PrintConflicts("solveur seul", alone);
            var gaps = new SortedDictionary<int, int>();
            for (int cell = 0; cell < game.Map.Width * game.Map.Height; cell++)
            {
                int x = cell % game.Map.Width;
                int line = cell / game.Map.Width;
                if (game.Survey.LevelAt(x, line) is int level && alone[x, line].IsFlat)
                {
                    int gap = (int)alone[x, line].Lowest - level;
                    gaps[gap] = gaps.TryGetValue(gap, out int count) ? count + 1 : 1;
                }
            }

            Console.WriteLine($"écart solveur seul − relevé, en cases : {string.Join(", ", gaps.Select(g => $"{g.Key:+0;-0;0} : {g.Value}"))}");
            int good = 0;
            int total = 0;
            foreach (JToken cliff in game.Data["falaises"].Where(c => (bool)c["fiable"] && (string)c["type"] == "falaise"))
            {
                for (int x = (int)cliff["x0"]; x <= (int)cliff["x1"]; x++)
                {
                    int foot = (int)cliff["pied"];
                    int head = foot + (int)cliff["hauteurDessinee"];
                    if (foot > 0 && head < game.Map.Height)
                    {
                        total++;
                        float step = alone[x, head].Lowest - alone[x, foot - 1].Highest;
                        good += step == (int)cliff["niveauHaut"] - (int)cliff["niveauBas"] ? 1 : 0;
                    }
                }
            }

            Console.WriteLine($"falaises fiables retrouvées par le solveur seul : {good}/{total} colonnes");
            ReliefMeshPart[] parts = game.Blocks.SelectMany(block => block.Parts).ToArray();
            int placed = game.Map.Layers.Sum(layer => Enumerable.Range(0, layer.Width * layer.Height)
                .Count(cell => layer[cell % layer.Width, cell / layer.Width].Definition is TileDefinition tile
                    && tile.Kind != TileKind.Shadow));
            Console.WriteLine($"{placed} tuiles hors ombres, {game.Blocks.Count} blocs");
            PrintCost("un matériau par tileset", parts);
            ReliefMap atlas = WithSingleAtlas(game.Map);
            PrintCost(
                "un seul atlas",
                ReliefMeshBuilder.Build(atlas, game.Surfaces).SelectMany(block => block.Parts).ToArray());
            return 0;
        }

        private static void PrintCost(string title, ReliefMeshPart[] parts)
        {
            string Cost(IEnumerable<ReliefMeshPart> some) =>
                $"{some.Sum(part => part.Indices.Count / 3)} triangles, {some.Count()} appels";
            Console.WriteLine(
                $"{title} : découpe {Cost(parts.Where(part => !part.Blended))} ; "
                + $"mélange {Cost(parts.Where(part => part.Blended))} ; "
                + "quads dans les deux : "
                + parts.Where(part => part.Blended).Sum(part => part.Tiles.Count(t => t.Opacity == TileOpacity.Blended)));
        }

        /// <summary>
        /// Caméra de 20 × 11,25 tuiles déplacée d'une tuile à la fois. Comme dans Unity, une partie est dessinée dès
        /// que sa boîte englobante, reliefs compris, touche l'image.
        /// </summary>
        private static int PrintWorstView()
        {
            const int width = 20;
            const double height = 11.25;
            var parts = GameMap.Instance.Blocks.SelectMany(block => block.Parts).Select(part => (
                part.Blended,
                Triangles: part.Indices.Count / 3,
                Left: part.Positions.Min(p => p.X),
                Right: part.Positions.Max(p => p.X),
                Bottom: part.Positions.Min(p => p.Y) + part.Positions.Min(p => p.Z),
                Top: part.Positions.Max(p => p.Y) + part.Positions.Max(p => p.Z))).ToArray();
            var views = new List<(int X, int Line, int Calls, int Blended, int Triangles)>();
            for (int cell = 0; cell < 189 * 181; cell++)
            {
                (int x, int line) = (cell % 181, cell / 181);
                var seen = parts.Where(part => part.Left < x + width && part.Right > x
                    && part.Bottom < line + height && part.Top > line).ToArray();
                views.Add((x, line, seen.Length, seen.Count(part => part.Blended), seen.Sum(part => part.Triangles)));
            }

            foreach ((string title, var view) in new[]
            {
                ("plus d'appels", views.OrderByDescending(view => view.Calls).First()),
                ("plus de triangles", views.OrderByDescending(view => view.Triangles).First()),
                ("médiane des appels", views.OrderBy(view => view.Calls).ElementAt(views.Count / 2)),
            })
            {
                Console.WriteLine(
                    $"{title} : x {view.X}, ligne {view.Line} : {view.Calls} appels dont {view.Blended} en mélange, "
                    + $"{view.Triangles} triangles");
            }

            return 0;
        }

        /// <summary>Première exécution (compilation à la volée comprise), puis médiane de cinq autres.</summary>
        private static int MeasureConstruction()
        {
            (double First, double Usual, double Allocated, double Pause) Measure(Action action)
            {
                var times = new List<double>();
                var pauses = new List<double>();
                double allocated = 0;
                for (int i = 0; i < 6; i++)
                {
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    TimeSpan pause = GC.GetTotalPauseDuration();
                    var watch = Stopwatch.StartNew();
                    action();
                    times.Add(watch.Elapsed.TotalMilliseconds);
                    pauses.Add((GC.GetTotalPauseDuration() - pause).TotalMilliseconds);
                    allocated = (GC.GetAllocatedBytesForCurrentThread() - before) / 1048576.0;
                }

                return (times[0], times.Skip(1).OrderBy(time => time).ElementAt(2), allocated, pauses.Average());
            }

            void Print(string step, Action action)
            {
                (double first, double usual, double allocated, double pause) = Measure(action);
                Console.WriteLine(
                    $"{step} : {first:0} ms la première fois, puis {usual:0.0} ms, dont ramasse-miettes {pause:0.0} ms ; "
                    + $"{allocated:0.0} Mo alloués");
            }

            var reading = Stopwatch.StartNew();
            GameMap game = GameMap.Instance;
            Console.WriteLine($"lecture de la carte, des relevés et des images, plus un calcul complet : {reading.ElapsedMilliseconds} ms");
            Print("hauteurs", () => GroundSolver.Solve(game.Map, game.Survey));
            Print("surfaces", () => ReliefSurfaces.Build(game.Map, game.Ground, game.Objects, game.Constructions));
            Print("maillage des 100 blocs, gardés", () => ReliefMeshBuilder.Build(game.Map, game.Surfaces));
            Print("maillage des 100 blocs, un par un", () =>
            {
                foreach (ReliefMeshBlock block in game.Blocks)
                {
                    ReliefMeshBuilder.BuildBlock(game.Map, game.Surfaces, block.X, block.Line);
                }
            });

            const int size = ReliefMeshBuilder.BlockSize;
            var blocks = new List<(double Time, int X, int Line, int Quads)>();
            foreach (ReliefMeshBlock block in game.Blocks)
            {
                double time = Measure(() => ReliefMeshBuilder.BuildBlock(game.Map, game.Surfaces, block.X, block.Line)).Usual;
                blocks.Add((time, block.X, block.Line, block.Parts.Sum(part => part.Tiles.Count)));
            }

            var worst = blocks.OrderByDescending(block => block.Time).First();
            Console.WriteLine(
                $"un bloc de {size} × {size} : {blocks.Average(block => block.Time):0.00} ms en moyenne, {worst.Time:0.00} ms "
                + $"au pire ({worst.X}, {worst.Line}, {worst.Quads} quads)");

            // Sommet de docs/rendu.md : position 12, normale 12, TEXCOORD0 et 1 16 chacun, TEXCOORD2 12 octets.
            int quads = blocks.Sum(block => block.Quads);
            Console.WriteLine($"{quads * 4} sommets et {quads * 6} indices : {(quads * 4 * 68L + quads * 6 * 4L) / 1048576.0:0.0} Mo dans Unity");
            return 0;
        }

        /// <summary>Même carte, toutes les tuiles dans la même image.</summary>
        private static ReliefMap WithSingleAtlas(ReliefMap map)
        {
            var layers = new List<ReliefLayer>();
            foreach (ReliefLayer source in map.Layers)
            {
                var layer = new ReliefLayer(source.Name, source.AboveCharacters, source.Width, source.Height);
                for (int cell = 0; cell < source.Width * source.Height; cell++)
                {
                    MapTile tile = source[cell % source.Width, cell / source.Width];
                    if (!tile.IsEmpty)
                    {
                        layer[cell % source.Width, cell / source.Width] = new MapTile(
                            new TileDefinition(0, tile.Definition.LocalId, tile.Definition.Kind, tile.Definition.Opacity),
                            tile.Flips);
                    }
                }

                layers.Add(layer);
            }

            return new ReliefMap(layers);
        }

        /// <summary>Calque, x, ligne, tileset, id, nature, puis hauteurs bas gauche, bas droite, haut gauche, haut droite.</summary>
        private static int DumpSurfaces(string path)
        {
            GameMap game = GameMap.Instance;
            var lines = new List<string>();
            for (int layer = 0; layer < game.Map.Layers.Count; layer++)
            {
                for (int cell = 0; cell < game.Map.Width * game.Map.Height; cell++)
                {
                    (int x, int line) = (cell % game.Map.Width, cell / game.Map.Width);
                    TileDefinition tile = game.Map.Layers[layer][x, line].Definition;
                    if (tile != null && tile.Kind != TileKind.Shadow)
                    {
                        TileSurface s = game.Surfaces[layer, x, line];
                        lines.Add(
                            $"{layer} {x} {line} {tile.Tileset} {tile.LocalId} {tile.Kind} "
                            + $"{s.BottomLeft} {s.BottomRight} {s.TopLeft} {s.TopRight}");
                    }
                }
            }

            File.WriteAllLines(path, lines);
            return 0;
        }

        private static void PrintConflicts(string title, GroundRelief ground)
        {
            Console.WriteLine($"{title} : {ground.Conflicts.Count} conflits");
            foreach (var group in ground.Conflicts.GroupBy(conflict => conflict.Kind))
            {
                Console.WriteLine($"  {group.Key} : {group.Count()} ; {string.Join(" ; ", group.Take(12))}");
            }
        }

        private static int ComparePixels(int frame)
        {
            return ComparePixels("Port", frame, new[] { new View(164, 48, 24, 26) })
                + ComparePixels("carte", frame, Tiles().ToArray());
        }

        private static int ComparePixels(string title, int frame, View[] views)
        {
            GameMap game = GameMap.Instance;
            var results = new (int Positions, int Offsets, int Cutout)[views.Length];
            Parallel.ForEach(
                views.Select((view, index) => (view, index)), new ParallelOptions { MaxDegreeOfParallelism = Workers },
                item =>
                {
                    uint[] expected = LayerComposer.Compose(game.Map, item.view, game.Texel, frame);
                    int Count(DepthMode mode, int cutoff) => Pixels.CountDifferences(
                        expected,
                        SoftwareRasterizer.Render(game.Blocks, item.view, game.Texel, mode, frame, cutoff));
                    results[item.index] =
                        (Count(DepthMode.Positions, 0), Count(DepthMode.Offsets, 0), Count(DepthMode.Offsets, 128));
                });

            double pixels = views.Sum(view => (double)view.Width * view.Height) * Pixels.TileSize * Pixels.TileSize;
            int positions = results.Sum(result => result.Positions);
            int offsets = results.Sum(result => result.Offsets);
            Console.WriteLine($"{title}, frame {frame}, {pixels:0} pixels");
            Console.WriteLine($"profondeur des positions : {positions} écarts ({positions / pixels:P4})");
            Console.WriteLine($"profondeur avancée       : {offsets} écarts ({offsets / pixels:P4})");
            Console.WriteLine($"tout en découpe à 50 %   : {results.Sum(result => (long)result.Cutout) / pixels:P2} d'écarts");
            return positions + offsets == 0 ? 0 : 1;
        }

        private static int CheckCharacters(int count)
        {
            GameMap game = GameMap.Instance;
            long visible = 0;
            long visibleAbove = 0;
            long wrongOffsets = 0;
            long wrongPositions = 0;
            int points = 0;
            var worst = new List<(int Wrong, string Where)>();
            Parallel.ForEach(Tiles(), new ParallelOptions { MaxDegreeOfParallelism = Workers }, view =>
            {
                foreach (TiledVector feet in game.WalkablePoints(view, count, view.X * 1000 + view.Line))
                {
                    var around = new View(
                        Math.Max(0, Math.Min(195, (int)feet.X - 2)), Math.Max(0, Math.Min(195, (int)feet.Y - 1)), 5, 5);
                    var sprite = new Sprite(feet.X, feet.Y, 2.67, 2.7, 0.8);
                    CharacterCheck offsets = CharacterCheck.Run(
                        game.Map, game.Ground, game.Blocks, around, game.Texel, DepthMode.Offsets, sprite);

                    // Sans avance, ce qui dépasse sous les pieds est de toute façon enterré : on ne le compte pas.
                    CharacterCheck positions = CharacterCheck.Run(
                        game.Map, game.Ground, game.Blocks, around, game.Texel, DepthMode.Positions,
                        new Sprite(feet.X, feet.Y, 2.67, 2.7));
                    Interlocked.Increment(ref points);
                    Interlocked.Add(ref visible, offsets.VisiblePixels);
                    Interlocked.Add(ref visibleAbove, positions.VisiblePixels);
                    Interlocked.Add(ref wrongOffsets, offsets.WrongPixels);
                    Interlocked.Add(ref wrongPositions, positions.WrongPixels);
                    lock (worst)
                    {
                        worst.Add((positions.WrongPixels, $"({feet.X:0.0}, {feet.Y:0.0}) {positions.WrongPixels}"));
                    }
                }
            });

            Console.WriteLine($"{points} positions libres, {visible} pixels de sprite visibles dans l'original");
            Console.WriteLine($"profondeur avancée       : {wrongOffsets} pixels faux");
            Console.WriteLine(
                $"profondeur des positions : {wrongPositions} pixels faux ({(double)wrongPositions / visibleAbove:P2}), "
                + $"{worst.Count(item => item.Wrong > 0)} positions touchées");
            Console.WriteLine($"  pires : {string.Join(" ; ", worst.OrderByDescending(item => item.Wrong).Take(12).Select(item => item.Where))}");
            return wrongOffsets == 0 ? 0 : 1;
        }

        private static void WriteImage(View view, string path)
        {
            GameMap game = GameMap.Instance;
            int width = view.Width * Pixels.TileSize;
            int height = view.Height * Pixels.TileSize;
            var heights = new uint[width * height];
            for (int i = 0; i < heights.Length; i++)
            {
                int x = view.X + i % width / Pixels.TileSize;
                int line = view.Line + view.Height - 1 - i / width / Pixels.TileSize;
                float u = (i % width % Pixels.TileSize + 0.5f) / Pixels.TileSize;
                float v = 1 - (i / width % Pixels.TileSize + 0.5f) / Pixels.TileSize;
                TileSurface surface = game.Ground[x, line];
                for (int layer = 0; layer < game.Map.Layers.Count; layer++)
                {
                    TileDefinition tile = game.Map.Layers[layer][x, line].Definition;
                    if (tile != null && tile.Kind != TileKind.Shadow)
                    {
                        surface = game.Surfaces[layer, x, line];
                    }
                }

                // Gris : hauteur. Bleu : vertical. Rouge : pente.
                byte level = (byte)Math.Max(0, Math.Min(255, 30 + surface.HeightAt(u, v) * 22));
                heights[i] = surface.IsUpright ? Pixels.Pack((byte)(level / 2), (byte)(level / 2), level, 255)
                    : surface.IsFlat ? Pixels.Pack(level, level, level, 255)
                    : Pixels.Pack(level, (byte)(level / 2), (byte)(level / 2), 255);
            }

            var image = new PngImage(width * 3, height);
            uint[][] panels =
            {
                LayerComposer.Compose(game.Map, view, game.Texel),
                SoftwareRasterizer.Render(game.Blocks, view, game.Texel, DepthMode.Positions), heights,
            };
            for (int i = 0; i < width * 3 * height; i++)
            {
                uint color = panels[i % (width * 3) / width][i / (width * 3) * width + i % width];
                for (int c = 0; c < 4; c++)
                {
                    image.Pixels[i * 4 + c] = (byte)(color >> (24 - 8 * c));
                }
            }

            image.Write(path);
        }
    }
}
