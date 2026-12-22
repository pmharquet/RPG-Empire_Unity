using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>
    /// Sol du monde, par case (x, z). Le relevé donne les cases dessinées, à z = L − h. Une descente vers le nord
    /// laisse derrière le plateau des cases que la caméra ne voit pas : elles prennent le niveau du bas. Là où deux
    /// cases dessinées se superposent (falaise peinte trop basse), la plus basse l'emporte, pour qu'aucun volume ne
    /// recouvre un sol visible.
    /// </summary>
    public sealed class GroundHeightField
    {
        private const int Unknown = int.MinValue;
        private const int HighestLevel = 16;

        private readonly int[] _levels;
        private readonly float[] _tops;
        private readonly bool[] _hidden;
        private readonly bool[] _water;
        private readonly IReadOnlyList<string> _drawn;

        /// <summary>Coins obliques d'un bâtiment, et si leur côté vide est à l'est.</summary>
        private readonly Dictionary<(int X, int Z), bool> _cutCorners = new Dictionary<(int X, int Z), bool>();

        public GroundHeightField(ShadowSources sources)
        {
            _drawn = sources.Levels;
            Rows = _drawn.Count;
            Width = Rows == 0 ? 0 : _drawn[0].Length;
            CheckSize(sources.Levels, nameof(ShadowSources.Levels));
            CheckSize(sources.Cover, nameof(ShadowSources.Cover));

            MinZ = -HighestLevel;
            MaxZ = Rows + 1;
            _levels = new int[Width * (MaxZ - MinZ + 1)];
            _tops = new float[_levels.Length];
            _hidden = new bool[_levels.Length];
            _water = new bool[_levels.Length];
            Array.Fill(_levels, Unknown);

            foreach (BuildingSurvey building in sources.Buildings)
            {
                foreach ((int x, int z, bool openOnEast) in WallOutlines.CutCornersOf(building))
                {
                    _cutCorners[(x, z)] = openOnEast;
                }
            }

            var bridgeCells = new HashSet<(int X, int Row)>();
            foreach (BridgeSurvey bridge in sources.Bridges)
            {
                for (int row = bridge.Row0; row <= bridge.Row1; row++)
                {
                    for (int x = bridge.X0; x <= bridge.X1; x++)
                    {
                        bridgeCells.Add((x, row));
                    }
                }
            }

            PlaceDrawnCells(sources, bridgeCells);
            PlaceUnderBridges(sources);
            for (int x = 0; x < Width; x++)
            {
                FillHiddenCells(x);
            }

            LowerBanks(sources.WaterDepth);
        }

        public int Width { get; }

        public int Rows { get; }

        public int MinZ { get; }

        public int MaxZ { get; }

        public static bool TryParseLevel(char symbol, out int level)
        {
            level = symbol == '-' ? -1 : symbol - '0';
            return symbol == '-' || (symbol >= '0' && symbol <= '9');
        }

        /// <summary>Faux hors de la carte et au-delà des dernières cases dessinées.</summary>
        public bool TryGet(int x, int z, out int level, out float top)
        {
            level = 0;
            top = 0f;
            if (x < 0 || x >= Width || z < MinZ || z > MaxZ || _levels[Index(x, z)] == Unknown)
            {
                return false;
            }

            level = _levels[Index(x, z)];
            top = _tops[Index(x, z)];
            return true;
        }

        /// <summary>
        /// Case en coin d'une falaise oblique : vide au sud, là où rien n'est dessiné, et d'un seul côté. La paroi y
        /// passe d'un coin à l'autre ; garder la case entière ferait un escalier dont chaque marche ombre la suivante.
        /// Les murs obliques du château, dont le sud est dessiné, viennent du relevé.
        /// </summary>
        public bool IsObliqueCorner(int x, int z, out bool openOnEast)
        {
            if (_cutCorners.TryGetValue((x, z), out openOnEast))
            {
                return true;
            }

            if (!TryGet(x, z, out int level, out _) || !TryGet(x, z - 1, out int south, out _) || south >= level
                || !_hidden[Index(x, z - 1)])
            {
                return false;
            }

            openOnEast = TryGet(x + 1, z, out int east, out _) && east < level;
            bool openOnWest = TryGet(x - 1, z, out int west, out _) && west < level;
            return openOnEast != openOnWest;
        }

        /// <summary>
        /// Retrait de l'avant de la case. Une eau enfoncée se dessine d'autant plus loin (z = L − h) : sa dernière
        /// bande passe sous la case du fond, dont le volume l'ombrerait. Sa berge, elle, reste dessinée au sol.
        /// </summary>
        public float FrontOffset(int x, int z)
        {
            return TryGet(x, z, out _, out float top) && TryGet(x, z - 1, out int south, out float waterTop)
                && _water[Index(x, z - 1)] && top > waterTop ? south - waterTop : 0f;
        }

        /// <summary>
        /// Plan vertical où se dresse ce qui est posé à la ligne <paramref name="row"/> de cette colonne : sol de la
        /// case, ou paroi si la case est une face.
        /// </summary>
        public (float Height, float Z) StandAt(int x, float row)
        {
            int column = Math.Clamp(x, 0, Width - 1);
            int cell = Math.Clamp((int)MathF.Floor(row), 0, Rows - 1);
            for (int below = cell; below >= 0; below--)
            {
                if (TryParseLevel(_drawn[below][column], out int level))
                {
                    float z = below == cell ? row - level : below + 1 - level;
                    return (row - z, z);
                }
            }

            return (0f, row);
        }

        private void PlaceDrawnCells(ShadowSources sources, HashSet<(int X, int Row)> bridgeCells)
        {
            for (int row = 0; row < Rows; row++)
            {
                for (int x = 0; x < Width; x++)
                {
                    if (bridgeCells.Contains((x, row)) || !TryParseLevel(_drawn[row][x], out int level))
                    {
                        continue;
                    }

                    bool water = sources.Cover[row][x] == GroundCover.SunkenWater;
                    Place(x, row - level, level, level - (water ? sources.WaterDepth : 0f), water);
                }
            }
        }

        private void PlaceUnderBridges(ShadowSources sources)
        {
            foreach (BridgeSurvey bridge in sources.Bridges)
            {
                float top = bridge.UnderLevel - (bridge.OverWater ? sources.WaterDepth : 0f);
                for (int z = bridge.Row0 - bridge.DeckLevel; z <= bridge.Row1 - bridge.DeckLevel; z++)
                {
                    for (int x = bridge.X0; x <= bridge.X1; x++)
                    {
                        Place(x, z, bridge.UnderLevel, top, bridge.OverWater);
                    }
                }
            }
        }

        /// <summary>Là où deux sols se superposent, le plus bas l'emporte.</summary>
        private void Place(int x, int z, int level, float top, bool water)
        {
            int index = Index(x, z);
            if (_levels[index] == Unknown || top < _tops[index])
            {
                _levels[index] = level;
                _tops[index] = top;
                _water[index] = water;
            }
        }

        private void FillHiddenCells(int x)
        {
            int previous = Unknown;
            for (int z = MinZ; z <= MaxZ; z++)
            {
                if (_levels[Index(x, z)] == Unknown)
                {
                    continue;
                }

                if (previous != Unknown)
                {
                    int source = _tops[Index(x, previous)] <= _tops[Index(x, z)] ? previous : z;
                    int drop = CliffWithoutDrop(x, previous, z);
                    for (int hidden = previous + 1; hidden < z; hidden++)
                    {
                        _levels[Index(x, hidden)] = _levels[Index(x, source)] - drop;
                        _tops[Index(x, hidden)] = _tops[Index(x, source)] - drop;
                        _hidden[Index(x, hidden)] = true;
                    }
                }

                previous = z;
            }
        }

        /// <summary>
        /// Falaise dessinée entre deux sols de même niveau : sa hauteur, dont le relief enfonce son pied. Sinon 0.
        /// </summary>
        private int CliffWithoutDrop(int x, int south, int north)
        {
            int level = _levels[Index(x, south)];
            return level == _levels[Index(x, north)] && _drawn[south + level + 1][x] == '|' ? north - south - 1 : 0;
        }

        /// <summary>
        /// Met les cases au sud et à l'ouest d'une eau enfoncée à sa hauteur. La berge est peinte dans la tuile d'eau,
        /// avec son ombre : un volume plus haut en ajouterait une seconde.
        /// </summary>
        private void LowerBanks(float waterDepth)
        {
            var banks = new List<int>();
            for (int z = MinZ + 1; z < MaxZ; z++)
            {
                for (int x = 0; x < Width - 1; x++)
                {
                    int level = _levels[Index(x, z)];
                    if (level != Unknown
                        && (IsSunken(x + 1, z, level) || IsSunken(x, z + 1, level) || IsSunken(x + 1, z + 1, level)
                            || IsSunken(x + 1, z - 1, level)))
                    {
                        banks.Add(Index(x, z));
                    }
                }
            }

            foreach (int bank in banks)
            {
                _tops[bank] = _levels[bank] - waterDepth;
            }
        }

        private bool IsSunken(int x, int z, int level) =>
            _levels[Index(x, z)] == level && _tops[Index(x, z)] < level;

        private void CheckSize(IReadOnlyList<string> grid, string name)
        {
            if (Rows == 0 || grid.Count != Rows)
            {
                throw new ArgumentException($"{name} : {grid.Count} lignes, {Rows} attendues.");
            }

            foreach (string line in grid)
            {
                if (line.Length != Width)
                {
                    throw new ArgumentException($"{name} : ligne de {line.Length} cases, {Width} attendues.");
                }
            }
        }

        private int Index(int x, int z) => ((z - MinZ) * Width) + x;
    }
}
