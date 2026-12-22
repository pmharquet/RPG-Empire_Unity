using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Relief
{
    /// <summary>
    /// Hauteur du terrain. Le relevé manuel est suivi partout où il existe. Le reste se déduit des calques
    /// peints sous les personnages : les cases plates voisines veulent la même hauteur, une colonne de n tuiles
    /// verticales veut un dénivelé de n, et le réseau choisit les hauteurs entières qui contredisent le moins
    /// ces souhaits. Les contradictions restantes sont listées.
    /// </summary>
    public static class GroundSolver
    {
        private const int CliffWeight = 24;
        private const int BareWallWeight = 8;
        private const int StairsWeight = 4;
        private const int NeighborWeight = 8;

        // Un sol qui monte vers le nord sans falaise peinte cacherait les pieds : plus cher que les autres sauts.
        private const int RiseWeight = 12;
        private const int LedgeWeight = 1;
        private const int SurveyWeight = 1000;
        private const int MinFlankLength = 3;

        private enum Shape : byte
        {
            Flat,
            Upright,
            Stairs,
            Flank,
        }

        private readonly struct Run
        {
            public Run(int x, int start, int end, int uprights, int stairs, int weight, bool hidesFoot)
            {
                X = x;
                Start = start;
                End = end;
                Uprights = uprights;
                Stairs = stairs;
                Weight = weight;
                HidesFoot = hidesFoot;
            }

            public int X { get; }

            public int Start { get; }

            /// <summary>Ligne qui suit la dernière case de la colonne.</summary>
            public int End { get; }

            public int Uprights { get; }

            public int Stairs { get; }

            /// <summary>
            /// 0 si la colonne ne dit rien de la case du dessus : sol caché derrière un mur, sous un toit ou relevé.
            /// </summary>
            public int Weight { get; }

            /// <summary>Un plateau cache le pied de la falaise : elle est posée depuis le haut.</summary>
            public bool HidesFoot { get; }

            /// <summary>Un escalier à 45° monte d'une demi-tuile par ligne peinte.</summary>
            public int Step => Uprights + (Stairs + 1) / 2;
        }

        public static GroundRelief Solve(ReliefMap map, ReliefSurvey survey = null)
        {
            if (survey != null && (survey.Width != map.Width || survey.Height != map.Height))
            {
                throw new ArgumentException("Le relevé n'a pas la taille de la carte.", nameof(survey));
            }

            int width = map.Width;
            int height = map.Height;
            var kinds = new TileKind[width * height];
            var lowSides = new Sides[width * height];
            var shapes = new Shape[width * height];
            for (int line = 0; line < height; line++)
            {
                for (int x = 0; x < width; x++)
                {
                    int cell = line * width + x;
                    kinds[cell] = Terrain(map, x, line, out lowSides[cell]);
                    shapes[cell] = ShapeOf(kinds[cell], survey == null ? '?' : survey[x, line]);
                }
            }

            MarkFlanks(kinds, shapes, survey, width, height);
            List<Run> runs = FindRuns(map, survey, kinds, shapes);
            int[] heights = SolveHeights(map, survey, kinds, lowSides, shapes, runs);
            List<ReliefConflict> conflicts = FindConflicts(width, height, kinds, lowSides, shapes, runs, heights);
            TileSurface[] surfaces = BuildSurfaces(width, height, shapes, runs, heights);
            float recess = survey?.WaterRecess ?? 0;
            for (int cell = 0; cell < surfaces.Length; cell++)
            {
                if (kinds[cell] == TileKind.Water && shapes[cell] == Shape.Flat && heights[cell] >= 0)
                {
                    surfaces[cell] = TileSurface.Flat(heights[cell] - recess);
                }
            }

            return new GroundRelief(width, height, surfaces, conflicts);
        }

        private static Shape ShapeOf(TileKind kind, char surveyed)
        {
            switch (surveyed)
            {
                case '|':
                case '#':
                    return Shape.Upright;
                case '/':
                    return Shape.Stairs;
                case '-':
                    return Shape.Flat;
                default:
                    return (surveyed >= '0' && surveyed <= '9') || kind.IsFlat() ? Shape.Flat
                        : kind == TileKind.Stairs ? Shape.Stairs : Shape.Upright;
            }
        }

        private static TileKind Terrain(ReliefMap map, int x, int line, out Sides lowSides)
        {
            var kind = TileKind.Floor;
            lowSides = Sides.None;
            foreach (ReliefLayer layer in map.Layers)
            {
                TileDefinition tile = layer[x, line].Definition;
                if (tile == null)
                {
                    continue;
                }

                TileKind current = tile.Kind;
                if (current == TileKind.Top)
                {
                    // Un liseré peint dans un calque du dessus borde quand même le sol.
                    lowSides |= tile.LowSides;
                }

                if (!layer.AboveCharacters && current.IsTerrain())
                {
                    kind = current;
                    lowSides = current == TileKind.Top ? tile.LowSides : Sides.None;
                }
            }

            return kind;
        }

        /// <summary>
        /// Sur un flanc est ou ouest, large d'une tuile, la colonne suit la longueur de la falaise et non sa
        /// hauteur : ces cases relient le sol de gauche à celui de droite.
        /// </summary>
        private static void MarkFlanks(
            TileKind[] kinds, Shape[] shapes, ReliefSurvey survey, int width, int height)
        {
            var isolated = new bool[shapes.Length];
            for (int cell = 0; cell < shapes.Length; cell++)
            {
                int x = cell % width;
                bool cliff = survey?[x, cell / width] == '|' || kinds[cell] == TileKind.Cliff;
                isolated[cell] = cliff && shapes[cell] == Shape.Upright
                    && (x == 0 || shapes[cell - 1] == Shape.Flat)
                    && (x == width - 1 || shapes[cell + 1] == Shape.Flat);
            }

            for (int x = 0; x < width; x++)
            {
                for (int line = 0; line < height;)
                {
                    int start = line;
                    while (line < height && isolated[line * width + x])
                    {
                        line++;
                    }

                    if (line > start && IsFlank(shapes, survey, width, x, start, line))
                    {
                        for (int i = start; i < line; i++)
                        {
                            shapes[i * width + x] = Shape.Flank;
                        }
                    }

                    line++;
                }
            }
        }

        /// <summary>
        /// Une face monte au plus d'un niveau par tuile : une colonne plus longue que son dénivelé relevé contient
        /// un flanc. Sans relevé, seule la longueur le dit.
        /// </summary>
        private static bool IsFlank(Shape[] shapes, ReliefSurvey survey, int width, int x, int start, int end)
        {
            bool IsFace(int line)
            {
                int cell = line * width + x;
                return cell >= 0 && cell < shapes.Length
                    && (shapes[cell] == Shape.Upright || shapes[cell] == Shape.Flank);
            }

            int foot = start - 1;
            while (IsFace(foot))
            {
                foot--;
            }

            int head = end;
            while (IsFace(head))
            {
                head++;
            }

            bool isLong = end - start >= MinFlankLength;
            if (survey == null || foot < 0 || head * width >= shapes.Length
                || !(survey.LevelAt(x, foot) is int low) || !(survey.LevelAt(x, head) is int high))
            {
                return isLong;
            }

            return (high == low && !HidesFoot(survey, x, foot, head))
                || (isLong && head - foot - 1 > high - low);
        }

        /// <summary>
        /// Vrai si la case sous la falaise est un plateau du niveau de son dessus, alors que le sol d'à côté est plus
        /// bas d'exactement la hauteur peinte.
        /// </summary>
        private static bool HidesFoot(ReliefSurvey survey, int x, int foot, int head)
        {
            if (survey == null || foot < 0 || head >= survey.Height
                || !(survey.LevelAt(x, head) is int high) || survey.LevelAt(x, foot) != high)
            {
                return false;
            }

            bool found = false;
            for (int line = foot + 1; line < head; line++)
            {
                if (survey[x, line] != '|')
                {
                    return false;
                }

                int ground = high - (head - foot - 1);
                found |= (x > 0 && survey.LevelAt(x - 1, line) == ground)
                    || (x < survey.Width - 1 && survey.LevelAt(x + 1, line) == ground);
            }

            return found;
        }

        private static List<Run> FindRuns(
            ReliefMap map, ReliefSurvey survey, TileKind[] kinds, Shape[] shapes)
        {
            var runs = new List<Run>();
            int width = map.Width;
            for (int x = 0; x < width; x++)
            {
                for (int line = 0; line < map.Height;)
                {
                    int start = line;
                    int uprights = 0;
                    int stairs = 0;
                    bool wall = false;
                    for (; line < map.Height; line++)
                    {
                        int cell = line * width + x;
                        if (shapes[cell] == Shape.Upright)
                        {
                            uprights++;
                            wall |= kinds[cell] == TileKind.Wall;
                        }
                        else if (shapes[cell] == Shape.Stairs)
                        {
                            stairs++;
                        }
                        else
                        {
                            break;
                        }
                    }

                    if (line > start)
                    {
                        int weight = 0;
                        bool hidesFoot = HidesFoot(survey, x, start - 1, line);
                        if (!hidesFoot && line < map.Height && shapes[line * width + x] == Shape.Flat)
                        {
                            weight = stairs > 0 ? StairsWeight
                                : !wall || kinds[line * width + x] == TileKind.Top ? CliffWeight
                                : IsUnderRoof(map, x, line) || survey?.LevelAt(x, line) != null ? 0 : BareWallWeight;
                        }

                        runs.Add(new Run(x, start, line, uprights, stairs, weight, hidesFoot));
                    }

                    line++;
                }
            }

            return runs;
        }

        private static bool IsUnderRoof(ReliefMap map, int x, int line)
        {
            foreach (ReliefLayer layer in map.Layers)
            {
                if (layer.AboveCharacters && layer[x, line].Definition?.Kind == TileKind.Roof)
                {
                    return true;
                }
            }

            return false;
        }

        private static int[] SolveHeights(
            ReliefMap map, ReliefSurvey survey, TileKind[] kinds, Sides[] lowSides, Shape[] shapes, List<Run> runs)
        {
            int width = map.Width;
            int reference = shapes.Length;
            var network = new HeightNetwork(shapes.Length + 1);
            for (int cell = 0; cell < shapes.Length; cell++)
            {
                if (shapes[cell] != Shape.Flat)
                {
                    continue;
                }

                int x = cell % width;
                int line = cell / width;
                if (x + 1 < width && shapes[cell + 1] == Shape.Flat)
                {
                    AddNeighbor(network, kinds, lowSides, cell, cell + 1, Sides.East, Sides.West, NeighborWeight);
                }

                if (line + 1 < map.Height && shapes[cell + width] == Shape.Flat)
                {
                    AddNeighbor(network, kinds, lowSides, cell, cell + width, Sides.North, Sides.South, RiseWeight);
                }

                if (survey?.LevelAt(x, line) is int level)
                {
                    network.Add(reference, cell, level, SurveyWeight, SurveyWeight);
                }
            }

            foreach (Run run in runs)
            {
                if (run.Weight > 0 && run.Start > 0 && shapes[(run.Start - 1) * width + run.X] == Shape.Flat)
                {
                    network.Add(
                        (run.Start - 1) * width + run.X, run.End * width + run.X, run.Step, run.Weight, run.Weight);
                }
            }

            int[] heights = network.Solve();
            int origin = survey != null ? heights[reference] : MostCommon(heights, shapes);
            for (int i = 0; i < heights.Length; i++)
            {
                heights[i] -= origin;
            }

            return heights;
        }

        private static bool IsLedge(TileKind[] kinds, Sides[] lowSides, int cell, int other, Sides toOther)
        {
            const Sides all = Sides.North | Sides.East | Sides.South | Sides.West;
            bool samePlatform = lowSides[cell] == all && lowSides[other] == all && kinds[other] == TileKind.Top;
            return (lowSides[cell] & toOther) != 0 && !samePlatform;
        }

        private static void AddNeighbor(
            HeightNetwork network, TileKind[] kinds, Sides[] lowSides, int from, int to, Sides toTo, Sides toFrom,
            int riseWeight)
        {
            bool dropsAfter = IsLedge(kinds, lowSides, from, to, toTo);
            bool dropsBefore = IsLedge(kinds, lowSides, to, from, toFrom);
            network.Add(
                from, to, 0, dropsBefore ? LedgeWeight : riseWeight, dropsAfter ? LedgeWeight : NeighborWeight);
        }

        /// <summary>Niveau zéro : la hauteur la plus répandue, la plus basse en cas d'égalité.</summary>
        private static int MostCommon(int[] heights, Shape[] shapes)
        {
            var counts = new SortedDictionary<int, int>();
            for (int cell = 0; cell < shapes.Length; cell++)
            {
                if (shapes[cell] == Shape.Flat)
                {
                    counts.TryGetValue(heights[cell], out int count);
                    counts[heights[cell]] = count + 1;
                }
            }

            int best = 0;
            int bestCount = 0;
            foreach (KeyValuePair<int, int> pair in counts)
            {
                if (pair.Value > bestCount)
                {
                    best = pair.Key;
                    bestCount = pair.Value;
                }
            }

            return best;
        }

        private static List<ReliefConflict> FindConflicts(
            int width, int height, TileKind[] kinds, Sides[] lowSides, Shape[] shapes, List<Run> runs, int[] heights)
        {
            var conflicts = new List<ReliefConflict>();
            foreach (Run run in runs)
            {
                int foot = (run.Start - 1) * width + run.X;
                if (run.Weight == 0 || run.Start == 0 || shapes[foot] != Shape.Flat)
                {
                    continue;
                }

                // La pente d'un escalier s'adapte : seul un vrai mur a une hauteur peinte.
                int actual = heights[run.End * width + run.X] - heights[foot];
                if (run.Stairs == 0 && actual != run.Step)
                {
                    conflicts.Add(new ReliefConflict(
                        ConflictKind.StepMismatch, run.X, run.Start, run.Step, actual));
                }
            }

            for (int cell = 0; cell < shapes.Length; cell++)
            {
                if (shapes[cell] != Shape.Flat)
                {
                    continue;
                }

                int x = cell % width;
                int line = cell / width;
                if (x + 1 < width)
                {
                    AddSeam(conflicts, kinds, lowSides, shapes, heights, cell, cell + 1, x, line, Sides.East, Sides.West);
                }

                if (line + 1 < height)
                {
                    AddSeam(
                        conflicts, kinds, lowSides, shapes, heights, cell, cell + width, x, line, Sides.North,
                        Sides.South);
                }
            }

            return conflicts;
        }

        private static void AddSeam(
            List<ReliefConflict> conflicts, TileKind[] kinds, Sides[] lowSides, Shape[] shapes, int[] heights,
            int cell, int other, int x, int line, Sides toOther, Sides toCell)
        {
            int step = shapes[other] == Shape.Flat ? heights[other] - heights[cell] : 0;
            if ((step < 0 && !IsLedge(kinds, lowSides, cell, other, toOther))
                || (step > 0 && !IsLedge(kinds, lowSides, other, cell, toCell)))
            {
                conflicts.Add(new ReliefConflict(ConflictKind.Seam, x, line, 0, step));
            }
        }

        private static TileSurface[] BuildSurfaces(int width, int height, Shape[] shapes, List<Run> runs, int[] heights)
        {
            var surfaces = new TileSurface[shapes.Length];
            for (int cell = 0; cell < shapes.Length; cell++)
            {
                if (shapes[cell] == Shape.Flat)
                {
                    surfaces[cell] = TileSurface.Flat(heights[cell]);
                }
            }

            for (int cell = 0; cell < shapes.Length; cell++)
            {
                if (shapes[cell] == Shape.Flank)
                {
                    int x = cell % width;
                    float right = x < width - 1 ? heights[cell + 1] : heights[cell - 1];
                    float left = x > 0 ? heights[cell - 1] : right;
                    surfaces[cell] = new TileSurface(left, left, right, right);
                }
            }

            foreach (Run run in runs)
            {
                int head = run.End * width + run.X;
                bool hasHead = run.End < height;
                float bottom = run.Start > 0 && !run.HidesFoot ? surfaces[head - (run.End - run.Start + 1) * width].Lowest
                    : hasHead ? surfaces[head].Highest - run.Step : 0;
                float slope = 0;
                if (run.Stairs > 0)
                {
                    float rise = run.Weight > 0 ? surfaces[head].Lowest - bottom - run.Uprights : run.Stairs / 2f;
                    slope = Math.Max(-1, Math.Min(1, rise / run.Stairs));
                }

                for (int line = run.Start; line < run.End; line++)
                {
                    int cell = line * width + run.X;
                    float top = bottom + (shapes[cell] == Shape.Stairs ? slope : 1);
                    surfaces[cell] = TileSurface.Slope(bottom, top);
                    bottom = top;
                }
            }

            return surfaces;
        }
    }
}
