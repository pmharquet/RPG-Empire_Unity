using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Relief
{
    /// <summary>
    /// Surface de chaque tuile posée. Dans une case, chaque calque est au moins aussi haut que le précédent en
    /// tout point : avec DepthOrder.Lift, l'ordre des calques est donc exactement l'ordre de profondeur.
    /// </summary>
    public sealed class ReliefSurfaces
    {
        private const int MaxPropLines = 4;
        private const int MaxUpperWallLines = 12;

        /// <summary>Hauteur des troncs de lisière : deux tuiles peintes.</summary>
        private const float ForestHeight = 2;

        private const float DefaultEave = 2;
        private const float RoofPitch = 0.5f;

        private readonly TileSurface[][] _surfaces;
        private readonly ReliefMap _map;
        private readonly IReadOnlyList<SurveyedConstruction> _constructions;
        private readonly TileSurface[] _current;

        /// <summary>Bord nord du dernier mur ou de la dernière plateforme posés sur la case, NaN sans.</summary>
        private readonly float[] _tops;

        /// <summary>Dernier calque où la case porte une tuile de toit, −1 sans.</summary>
        private readonly int[] _roofLayers;

        /// <summary>De même pour un dessus de mur : une tour en a un par-dessus le chemin de ronde.</summary>
        private readonly int[] _topLayers;

        /// <summary>Tuiles de toit, par calque et par case, qui prolongent un versant hors de son bâtiment.</summary>
        private readonly Dictionary<(int Layer, int Cell), TileSurface> _extendedSlopes =
            new Dictionary<(int Layer, int Cell), TileSurface>();

        /// <summary>Cases de mur où l'eau peinte dessous se voit encore, et niveau de cette eau.</summary>
        private readonly Dictionary<int, float> _waterBehindWalls = new Dictionary<int, float>();

        private readonly SortedDictionary<int, PlateauLedge> _ledges = new SortedDictionary<int, PlateauLedge>();

        private readonly Dictionary<PaintedObjectTile, (PaintedObject Item, float Foot)> _objects =
            new Dictionary<PaintedObjectTile, (PaintedObject, float)>();

        private ReliefSurfaces(
            ReliefMap map, GroundRelief ground, IReadOnlyList<SurveyedConstruction> constructions)
        {
            _map = map;
            Ground = ground;
            _constructions = constructions ?? Array.Empty<SurveyedConstruction>();
            _surfaces = new TileSurface[map.Layers.Count][];
            _current = new TileSurface[map.Width * map.Height];
            _tops = new float[_current.Length];
            _roofLayers = new int[_current.Length];
            _topLayers = new int[_current.Length];
            for (int i = 0; i < _current.Length; i++)
            {
                // Deux façades l'une derrière l'autre ne font qu'une colonne pour le solveur.
                TileSurface surface = ground[i % map.Width, i / map.Width];
                _current[i] = surface.IsUpright && WallAt(i) is TileSurface wall ? wall : surface;
                _tops[i] = float.NaN;
                _roofLayers[i] = -1;
                _topLayers[i] = -1;
                for (int layer = 0; layer < map.Layers.Count; layer++)
                {
                    TileKind? kind = map.Layers[layer][i % map.Width, i / map.Width].Definition?.Kind;
                    if (kind == TileKind.Roof)
                    {
                        _roofLayers[i] = layer;
                    }
                    else if (kind == TileKind.Top)
                    {
                        _topLayers[i] = layer;
                    }
                }
            }
        }

        public GroundRelief Ground { get; }

        /// <summary>Cases où le plateau est dessiné plus haut que le sol où l'on marche, de bas en haut.</summary>
        public IReadOnlyCollection<PlateauLedge> Ledges => _ledges.Values;

        /// <summary>Surface de la tuile, sans le décalage de calque. Sans signification pour une case vide.</summary>
        public TileSurface this[int layer, int x, int line] => _surfaces[layer][line * _map.Width + x];

        public static ReliefSurfaces Build(
            ReliefMap map, GroundRelief ground, IReadOnlyList<PaintedObject> objects = null,
            IReadOnlyList<SurveyedConstruction> constructions = null)
        {
            var result = new ReliefSurfaces(map, ground, constructions);
            foreach (PaintedObject item in objects ?? Array.Empty<PaintedObject>())
            {
                foreach (PaintedObjectTile tile in item.Tiles)
                {
                    result._objects[tile] = (item, float.NaN);
                }
            }

            result.ExtendSlopes();
            result.FindWaterBehindWalls();
            for (int i = 0; i < map.Layers.Count; i++)
            {
                result.BuildLayer(i);
            }

            return result;
        }

        private void BuildLayer(int index)
        {
            ReliefLayer layer = _map.Layers[index];
            int width = _map.Width;
            var kinds = new TileKind?[_current.Length];
            var objectTiles = new List<(int Cell, PaintedObjectTile Tile, PaintedObject Item)>();
            for (int cell = 0; cell < kinds.Length; cell++)
            {
                TileDefinition tile = layer[cell % width, cell / width].Definition;
                if (tile != null && tile.Kind != TileKind.Shadow)
                {
                    var painted = new PaintedObjectTile(cell % width, cell / width, tile.Tileset, tile.LocalId);
                    if (_objects.TryGetValue(painted, out (PaintedObject Item, float Foot) found))
                    {
                        objectTiles.Add((cell, painted, found.Item));
                        continue;
                    }

                    kinds[cell] = tile.Kind;
                }
            }

            var wanted = (TileSurface[])_current.Clone();
            LaySurveyedTops(index, kinds, wanted);
            if (layer.AboveCharacters)
            {
                LayHorns(kinds, wanted);
            }

            StandUp(kinds, wanted, kind => kind == TileKind.Prop, MaxPropLines);
            if (layer.AboveCharacters)
            {
                LayWalkways(kinds, wanted);
                StandUp(kinds, wanted, kind => kind.IsUpright() || kind == TileKind.Stairs, MaxUpperWallLines);
                foreach (List<int> area in Areas(kinds, kind => kind.IsFlat()))
                {
                    LayFlat(area, wanted, SupportsOf(area), 0);
                }
            }

            RaiseLedges(layer, kinds, wanted);
            for (int cell = 0; cell < kinds.Length; cell++)
            {
                if (kinds[cell] == TileKind.Wall && WallAt(cell) is TileSurface wall)
                {
                    wanted[cell] = TileSurface.Max(wanted[cell], wall);
                }
            }

            // Les arbres isolés sont dans le relevé des objets : reste le dessus de la masse forestière.
            foreach (List<int> area in Areas(kinds, kind => kind == TileKind.Canopy))
            {
                LayFlat(area, wanted, area.ConvertAll(GroundLevel), ForestHeight);
            }

            foreach (List<int> area in Areas(kinds, kind => kind == TileKind.Roof))
            {
                BuildRoof(area, wanted);
            }

            // En dernier : le relevé des objets prime sur ce que leur nature laisse deviner.
            foreach ((int cell, PaintedObjectTile tile, PaintedObject item) in objectTiles)
            {
                wanted[cell] = _current[cell];
                if (!item.Lying)
                {
                    float bottom = FootOf(tile, item) + cell / width - item.FootLine;
                    wanted[cell] = TileSurface.Slope(bottom, bottom + 1);
                }
            }

            _surfaces[index] = wanted;
            for (int cell = 0; cell < kinds.Length; cell++)
            {
                // Une case vide ou d'ombre garde la surface du dessous.
                wanted[cell] = TileSurface.Max(wanted[cell], _current[cell]);
                _current[cell] = wanted[cell];
                if (Accepts(kinds[cell], kind => kind.IsUpright() || (layer.AboveCharacters && kind.IsFlat())))
                {
                    _tops[cell] = wanted[cell].TopLeft;
                }

                // Le mur reste à sa place pour les calques suivants : seule l'eau descend.
                if (!layer[cell % width, cell / width].IsEmpty && _waterBehindWalls.TryGetValue(cell, out float level))
                {
                    if (kinds[cell] == TileKind.Water)
                    {
                        wanted[cell] = TileSurface.Flat(level);
                    }
                    else
                    {
                        _waterBehindWalls.Remove(cell);
                    }
                }
            }
        }

        /// <summary>
        /// Eau vue entre des créneaux : la case est un mur, mais l'eau passe derrière. Elle prend le niveau de l'eau
        /// voisine, la plus basse si elle continue sous plusieurs cases de mur. Au pied d'un quai, le mur part du niveau
        /// de l'eau : elle reste dessus, sinon elle passerait derrière lui.
        /// </summary>
        private void FindWaterBehindWalls()
        {
            bool IsWater(int cell) =>
                _map.Layers[0][cell % _map.Width, cell / _map.Width].Definition?.Kind == TileKind.Water;

            var behind = new TileKind?[_current.Length];
            for (int cell = 0; cell < behind.Length; cell++)
            {
                behind[cell] = _current[cell].IsUpright && IsWater(cell) ? TileKind.Water : (TileKind?)null;
            }

            foreach (List<int> area in Areas(behind, kind => kind == TileKind.Water))
            {
                float level = float.PositiveInfinity;
                foreach (int cell in area)
                {
                    foreach (int other in Neighbors(cell, _map.Width, behind.Length))
                    {
                        if (_current[other].IsFlat && IsWater(other))
                        {
                            level = Math.Min(level, _current[other].Lowest);
                        }
                    }
                }

                foreach (int cell in area)
                {
                    if (level < _current[cell].Lowest)
                    {
                        _waterBehindWalls.Add(cell, level);
                    }
                }
            }
        }

        /// <summary>
        /// Rebords de plateau. Le relevé donne à la case le niveau où l'on marche, celui du bas quand on passe
        /// derrière le rebord, mais la tuile montre le plateau : elle prend le niveau de ses voisins, sauf du côté des
        /// pierres. Dans un calque du dessus, tout un rebord d'un seul tenant prend le même.
        /// </summary>
        private void RaiseLedges(ReliefLayer layer, TileKind?[] kinds, TileSurface[] wanted)
        {
            Sides LowSides(int cell) => layer[cell % _map.Width, cell / _map.Width].Definition.LowSides;
            bool IsOpen(int from, int to) => (LowSides(from) & SideOf(from, to)) == 0;
            bool Continues(int from, int to) => layer.AboveCharacters && IsOpen(from, to) && IsOpen(to, from);
            foreach (List<int> area in Areas(kinds, kind => kind == TileKind.Top, Continues))
            {
                if (area.TrueForAll(cell => LowSides(cell) == Sides.None))
                {
                    continue;
                }

                var cells = new HashSet<int>(area);
                float plateau = float.NegativeInfinity;
                float walked = float.PositiveInfinity;
                foreach (int cell in area)
                {
                    walked = Math.Min(walked, GroundLevel(cell));
                    foreach (int other in Neighbors(cell, _map.Width, kinds.Length))
                    {
                        if (!cells.Contains(other) && IsOpen(cell, other) && PlateauAt(other, cell) is float level)
                        {
                            plateau = Math.Max(plateau, level);
                        }
                    }
                }

                foreach (int cell in area)
                {
                    if (wanted[cell].IsFlat && wanted[cell].Lowest < plateau)
                    {
                        wanted[cell] = TileSurface.Flat(plateau);
                    }

                    int x = cell % _map.Width;
                    int line = cell / _map.Width;
                    if (Ground[x, line].IsFlat && Ground[x, line].Lowest < plateau)
                    {
                        _ledges[cell] = new PlateauLedge(
                            x, line, Ground[x, line].Lowest, plateau, IsPassage(cell - _map.Width, walked));
                    }
                }
            }
        }

        /// <summary>
        /// Sous une arche, le sol du bas continue au sud. Sous un rebord plein, on trouve le plateau, sa falaise ou un
        /// autre rebord plein.
        /// </summary>
        private bool IsPassage(int south, float walked)
        {
            if (south < 0)
            {
                return false;
            }

            TileSurface ground = Ground[south % _map.Width, south / _map.Width];
            return ground.IsFlat && ground.Lowest <= walked
                && (!_ledges.TryGetValue(south, out PlateauLedge ledge) || ledge.IsArch);
        }

        /// <summary>Niveau du sol de la case, sans objet si elle n'est pas plate ou si un liseré la sépare de l'autre.</summary>
        private float? PlateauAt(int cell, int other)
        {
            TileSurface ground = Ground[cell % _map.Width, cell / _map.Width];
            TileDefinition tile = _map.Layers[0][cell % _map.Width, cell / _map.Width].Definition;
            bool closed = tile != null && (tile.LowSides & SideOf(cell, other)) != 0;
            return ground.IsFlat && !closed ? ground.Lowest : (float?)null;
        }

        /// <summary>
        /// Chemins de ronde relevés. Le relevé ne donne qu'une boîte par tronçon : le reste d'un seul tenant prend le
        /// niveau de la case relevée la plus proche. Leurs cases sont retirées de kinds.
        /// </summary>
        private void LayWalkways(TileKind?[] kinds, TileSurface[] wanted)
        {
            int width = _map.Width;
            foreach (List<int> area in Areas(kinds, kind => kind.IsFlat() || kind == TileKind.Stairs))
            {
                var levels = new Dictionary<int, float>();
                var next = new List<int>();
                foreach (int cell in area)
                {
                    if (WalkwayAt(cell) is float level)
                    {
                        levels.Add(cell, level);
                        next.Add(cell);
                    }
                }

                var cells = new HashSet<int>(area);
                for (int i = 0; i < next.Count; i++)
                {
                    foreach (int other in Neighbors(next[i], width, kinds.Length))
                    {
                        if (cells.Contains(other) && !levels.ContainsKey(other))
                        {
                            levels.Add(other, levels[next[i]]);
                            next.Add(other);
                        }
                    }
                }

                foreach (int cell in next)
                {
                    wanted[cell] = TileSurface.Flat(levels[cell]);
                    _tops[cell] = levels[cell];
                    kinds[cell] = null;
                }
            }
        }

        /// <summary>Toits et couronnes relevés, retirés de kinds donc du calcul par région.</summary>
        private void LaySurveyedTops(int layer, TileKind?[] kinds, TileSurface[] wanted)
        {
            for (int cell = 0; cell < kinds.Length; cell++)
            {
                if (kinds[cell] == TileKind.Roof && RoofAt(cell, layer) is TileSurface roof)
                {
                    wanted[cell] = roof;
                    kinds[cell] = null;
                }
                else if ((kinds[cell] == TileKind.Top || kinds[cell] == TileKind.Wall)
                    && TowerTopAt(cell, layer) is TileSurface crown)
                {
                    wanted[cell] = crown;
                    _tops[cell] = crown.TopLeft;
                    kinds[cell] = null;
                }
            }
        }

        private void LayHorns(TileKind?[] kinds, TileSurface[] wanted)
        {
            for (int cell = 0; cell < kinds.Length; cell++)
            {
                if (kinds[cell] == TileKind.Wall && WallAt(cell) == null
                    && Highest(cell, (construction, x, line) => construction.HornAt(x, line)) is TileSurface horn)
                {
                    wanted[cell] = horn;
                    kinds[cell] = null;
                }
            }
        }

        private TileSurface? TowerTopAt(int cell, int layer) =>
            Highest(cell, (construction, x, line) => construction.CrownAt(x, line))
            ?? (layer == _topLayers[cell]
                ? Highest(cell, (construction, x, line) => construction.RingAt(x, line)) : null);

        private float? WalkwayAt(int cell)
        {
            float? highest = null;
            foreach (SurveyedConstruction construction in _constructions)
            {
                if (construction.WalkwayAt(cell % _map.Width, cell / _map.Width) is float level
                    && !(highest >= level))
                {
                    highest = level;
                }
            }

            return highest;
        }

        /// <summary>Un poteau d'auvent ne compte que là où aucune façade n'est relevée.</summary>
        private TileSurface? WallAt(int cell) =>
            Highest(cell, (construction, x, line) => construction.WallAt(x, line))
            ?? Highest(cell, (construction, x, line) => construction.PostAt(x, line));

        /// <summary>Un débord ne compte que là où aucun toit n'est au-dessus de ses propres murs.</summary>
        /// <remarks>
        /// Sous une autre tuile de toit, la tuile est au bâtiment de derrière. Un cône est peint dans un seul calque,
        /// où il est devant les autres toits.
        /// </remarks>
        private TileSurface? RoofAt(int cell, int layer)
        {
            if (_extendedSlopes.TryGetValue((layer, cell), out TileSurface slope))
            {
                return slope;
            }

            bool covered = layer < _roofLayers[cell];
            if (Highest(cell, (construction, x, line) =>
                    construction.IsCone && ConeLayer(construction) == layer
                        ? construction.RoofAt(x, line, out _) : null) is TileSurface cone)
            {
                return cone;
            }

            TileSurface? roof = BuildingRoofAt(cell, false, covered) is TileSurface own
                ? covered ? UnderFrontRoof(cell, own) : OverhangInFront(cell, layer, own) ?? own
                : BuildingRoofAt(cell, true, covered);

            // Un auvent est plus bas que le débord d'un toit voisin, mais devant le bâtiment où il s'appuie.
            TileSurface? canopy = Highest(cell, (construction, x, line) => construction.CanopyAt(x, line));
            if (canopy is TileSurface front && !(roof is TileSurface other && other.BottomLeft > front.BottomLeft))
            {
                return canopy;
            }

            // Un petit toit peint sur un pignon en suit le plan.
            return roof ?? Highest(cell, (construction, x, line) => construction.GableAt(x, line));
        }

        /// <summary>Toit relevé d'un bâtiment, cônes exclus : ses débords, ou le reste.</summary>
        private TileSurface? BuildingRoofAt(int cell, bool overhangs, bool lowest) => Highest(
            cell,
            (construction, x, line) => construction.RoofAt(x, line, out bool overhang) is TileSurface roof
                && overhang == overhangs && !construction.IsCone ? roof : (TileSurface?)null,
            lowest);

        /// <summary>
        /// Un versant est-ouest continue derrière le pignon voisin, jusqu'à sa tuile de bout : tant que le dessin se
        /// suit sur son calque, il garde la hauteur de sa ligne. La tuile du dessus reste au bâtiment relevé là.
        /// </summary>
        private void ExtendSlopes()
        {
            for (int layer = 0; layer < _map.Layers.Count; layer++)
            {
                for (int cell = 0; cell < _current.Length; cell++)
                {
                    if (KindAt(layer, cell) == TileKind.Roof && SlopeAt(cell) is TileSurface slope
                        && RoofAt(cell, layer) is TileSurface roof && roof.Equals(slope))
                    {
                        ExtendSlope(layer, cell, -1, slope);
                        ExtendSlope(layer, cell, 1, slope);
                    }
                }
            }
        }

        private void ExtendSlope(int layer, int cell, int step, TileSurface slope)
        {
            int line = cell / _map.Width;
            for (int next = cell + step; next >= 0 && next / _map.Width == line; next += step)
            {
                bool isOnTop = layer == _roofLayers[next];
                if (!FollowsDrawing(layer, next - step, next) || SlopeAt(next) != null
                    || (isOnTop && BuildingRoofAt(next, false, false) != null))
                {
                    return;
                }

                _extendedSlopes[(layer, next)] = slope;
            }
        }

        private TileSurface? SlopeAt(int cell) =>
            Highest(cell, (construction, x, line) => construction.SlopeAt(x, line));

        private TileKind? KindAt(int layer, int cell) =>
            _map.Layers[layer][cell % _map.Width, cell / _map.Width].Definition?.Kind;

        /// <summary>Vrai si deux tuiles de toit sont voisines sur leur planche, ou la même : bout, milieu, bout.</summary>
        private bool FollowsDrawing(int layer, int cell, int other)
        {
            TileDefinition a = _map.Layers[layer][cell % _map.Width, cell / _map.Width].Definition;
            TileDefinition b = _map.Layers[layer][other % _map.Width, other / _map.Width].Definition;
            return b?.Kind == TileKind.Roof && a.Tileset == b.Tileset && Math.Abs(a.LocalId - b.LocalId) <= 1;
        }

        /// <summary>
        /// Un toit plat de devant qui continue après la fin du toit de derrière passe par-dessus : celui-ci ne se voit
        /// que par ses trous et en prend la hauteur. S'ils finissent ensemble, chacun garde la sienne.
        /// </summary>
        private TileSurface UnderFrontRoof(int cell, TileSurface back)
        {
            TileSurface result = back;
            int x = cell % _map.Width;
            int line = cell / _map.Width;
            int end = line;
            foreach (SurveyedConstruction construction in _constructions)
            {
                if (construction.RoofAt(x, line, out bool overhang) is TileSurface roof && !overhang
                    && roof.Equals(back))
                {
                    end = Math.Max(end, construction.LastLine);
                }
            }

            foreach (SurveyedConstruction construction in _constructions)
            {
                if (construction.RoofAt(x, line, out bool overhang) is TileSurface front && !overhang
                    && front.BottomLeft == front.TopLeft && front.BottomLeft > back.BottomLeft
                    && construction.RoofAt(x, end + 1, out _) is TileSurface beyond && beyond.Equals(front))
                {
                    result = TileSurface.Max(result, front);
                }
            }

            return result;
        }

        /// <summary>
        /// Peinte sur un autre toit, une tuile peut être le débord d'un bâtiment plus en avant, s'il est plus haut.
        /// </summary>
        private TileSurface? OverhangInFront(int cell, int layer, TileSurface own)
        {
            int x = cell % _map.Width;
            int line = cell / _map.Width;
            bool onRoof = false;
            for (int below = 0; below < layer; below++)
            {
                onRoof |= _map.Layers[below][x, line].Definition?.Kind == TileKind.Roof;
            }

            if (!onRoof)
            {
                return null;
            }

            int plane = int.MaxValue;
            foreach (SurveyedConstruction construction in _constructions)
            {
                if (construction.RoofAt(x, line, out bool overhang) is TileSurface roof && !overhang
                    && roof.Equals(own))
                {
                    plane = Math.Min(plane, construction.Plane);
                }
            }

            return Highest(cell, (construction, column, row) =>
                construction.Plane < plane && !construction.IsCone
                && construction.RoofAt(column, row, out bool overhang) is TileSurface edge && overhang
                && edge.BottomLeft > own.BottomLeft ? edge : (TileSurface?)null);
        }

        /// <summary>Calque du toit au bas du cône, −1 sans.</summary>
        private int ConeLayer(SurveyedConstruction cone)
        {
            int cell = cone.Eave.Line * _map.Width + cone.Eave.X;
            return cell < _roofLayers.Length ? _roofLayers[cell] : -1;
        }

        /// <summary>
        /// À un point donné de l'écran, la construction la plus haute est devant les autres. À bas égal, c'est celle
        /// qui monte : un toit plat s'arrête là où le pan de derrière commence.
        /// </summary>
        private TileSurface? Highest(
            int cell, Func<SurveyedConstruction, int, int, TileSurface?> surfaceAt, bool lowest = false)
        {
            TileSurface? best = null;
            foreach (SurveyedConstruction construction in _constructions)
            {
                if (surfaceAt(construction, cell % _map.Width, cell / _map.Width) is TileSurface surface
                    && (!(best is TileSurface known)
                        || (lowest ? surface.BottomLeft < known.BottomLeft : surface.BottomLeft > known.BottomLeft)
                        || (!lowest && surface.BottomLeft == known.BottomLeft && surface.TopLeft > known.TopLeft)))
                {
                    best = surface;
                }
            }

            return best;
        }

        /// <summary>Hauteur des pieds d'un objet, lue sur ce qui le porte au premier calque où il apparaît.</summary>
        private float FootOf(PaintedObjectTile tile, PaintedObject item)
        {
            float foot = _objects[tile].Foot;
            if (!float.IsNaN(foot))
            {
                return foot;
            }

            var columns = new HashSet<int>();
            foreach (PaintedObjectTile other in item.Tiles)
            {
                if (other.Line == item.FootLine)
                {
                    columns.Add(other.X);
                }
            }

            if (columns.Count == 0)
            {
                columns.Add(tile.X);
            }

            int row = Math.Max(0, Math.Min(_map.Height - 1, item.FootLine));
            var heights = new List<float>();
            foreach (int x in columns)
            {
                heights.Add(_current[row * _map.Width + x].BottomLeft);
            }

            foot = MostCommon(heights).Value;
            foreach (PaintedObjectTile other in item.Tiles)
            {
                _objects[other] = (item, foot);
            }

            return foot;
        }

        /// <summary>
        /// Dresse chaque colonne de tuiles depuis sa case la plus basse. Un mur peint juste au-dessus d'un mur ou
        /// d'une plateforme les prolonge, même si leurs calques diffèrent.
        /// </summary>
        private void StandUp(TileKind?[] kinds, TileSurface[] wanted, Func<TileKind, bool> accepts, int maxLines)
        {
            int width = _map.Width;
            for (int x = 0; x < width; x++)
            {
                for (int line = 0; line < _map.Height; line++)
                {
                    int start = line;
                    while (line < _map.Height && Accepts(kinds[line * width + x], accepts))
                    {
                        line++;
                    }

                    // Une longue colonne est une clôture nord-sud vue de dessus, pas un mât.
                    if (line == start || line - start > maxLines)
                    {
                        continue;
                    }

                    int first = start * width + x;
                    float bottom = Math.Max(_current[first].BottomLeft, _current[first].BottomRight);
                    if (start > 0 && kinds[first] != TileKind.Prop && _tops[first - width] > bottom)
                    {
                        bottom = _tops[first - width];
                    }

                    if (kinds[first] == TileKind.Wall && WallAt(first) is TileSurface wall)
                    {
                        bottom = Math.Max(bottom, wall.BottomLeft);
                    }

                    for (int i = start; i < line; i++)
                    {
                        wanted[i * width + x] = TileSurface.Slope(bottom + i - start, bottom + i - start + 1);
                    }
                }
            }
        }

        private static bool Accepts(TileKind? kind, Func<TileKind, bool> accepts) =>
            kind.HasValue && accepts(kind.Value);

        /// <summary>Régions d'un seul tenant, cases triées de bas en haut puis de gauche à droite.</summary>
        /// <param name="linked">Deux cases voisines acceptées sont-elles du même tenant ? Toujours, sans précision.</param>
        private IEnumerable<List<int>> Areas(
            TileKind?[] kinds, Func<TileKind, bool> accepts, Func<int, int, bool> linked = null)
        {
            int width = _map.Width;
            var seen = new bool[kinds.Length];
            for (int first = 0; first < kinds.Length; first++)
            {
                if (seen[first] || !Accepts(kinds[first], accepts))
                {
                    continue;
                }

                var area = new List<int> { first };
                seen[first] = true;
                for (int i = 0; i < area.Count; i++)
                {
                    foreach (int other in Neighbors(area[i], width, kinds.Length))
                    {
                        if (!seen[other] && Accepts(kinds[other], accepts) && linked?.Invoke(area[i], other) != false)
                        {
                            seen[other] = true;
                            area.Add(other);
                        }
                    }
                }

                area.Sort();
                yield return area;
            }
        }

        /// <summary>Côté de la case où se trouve sa voisine.</summary>
        private static Sides SideOf(int cell, int neighbor) =>
            neighbor == cell - 1 ? Sides.West : neighbor == cell + 1 ? Sides.East
            : neighbor < cell ? Sides.South : Sides.North;

        private static IEnumerable<int> Neighbors(int cell, int width, int count)
        {
            if (cell % width > 0)
            {
                yield return cell - 1;
            }

            if (cell % width < width - 1)
            {
                yield return cell + 1;
            }

            if (cell >= width)
            {
                yield return cell - width;
            }

            if (cell + width < count)
            {
                yield return cell + width;
            }
        }

        /// <summary>Hauteur du mur sur lequel repose le bas de la case, s'il y en a un.</summary>
        private float? SupportAt(int cell)
        {
            if (_current[cell].IsUpright)
            {
                return _current[cell].BottomLeft;
            }

            int south = cell - _map.Width;
            return south >= 0 && _current[south].IsUpright ? _current[south].TopLeft : (float?)null;
        }

        private static float? MostCommon(IEnumerable<float> values)
        {
            var counts = new SortedDictionary<float, int>();
            foreach (float value in values)
            {
                counts.TryGetValue(value, out int count);
                counts[value] = count + 1;
            }

            float? best = null;
            int bestCount = 0;
            foreach (KeyValuePair<float, int> pair in counts)
            {
                if (pair.Value > bestCount)
                {
                    best = pair.Key;
                    bestCount = pair.Value;
                }
            }

            return best;
        }

        /// <summary>Hauteurs des murs sur lesquels une plateforme repose par son bord sud.</summary>
        private List<float> SupportsOf(List<int> area)
        {
            var supports = new List<float>();
            var cells = new HashSet<int>(area);
            foreach (int cell in area)
            {
                if (!cells.Contains(cell - _map.Width) && SupportAt(cell) is float support)
                {
                    supports.Add(support);
                }
            }

            return supports;
        }

        private float GroundLevel(int cell) => Ground[cell % _map.Width, cell / _map.Width].Lowest;

        /// <summary>
        /// Plateforme au plus courant des niveaux donnés. Sans aucun, elle épouse ce qu'elle recouvre.
        /// </summary>
        private static void LayFlat(List<int> area, TileSurface[] wanted, List<float> levels, float above)
        {
            if (MostCommon(levels) is float level)
            {
                foreach (int cell in area)
                {
                    wanted[cell] = TileSurface.Flat(level + above);
                }
            }
        }

        private void BuildRoof(List<int> area, TileSurface[] wanted)
        {
            int width = _map.Width;
            var eaves = new SortedDictionary<int, int>();
            foreach (int cell in area)
            {
                if (!eaves.ContainsKey(cell % width))
                {
                    eaves[cell % width] = cell / width;
                }
            }

            // Plan de la façade par colonne, à défaut celui de la colonne la plus proche.
            var planes = new SortedDictionary<int, float>();
            foreach (KeyValuePair<int, int> eave in eaves)
            {
                if (SupportAt(eave.Value * width + eave.Key) is float support)
                {
                    planes[eave.Key] = eave.Value - support;
                }
            }

            int level = 0;
            int previous = -1;
            foreach (KeyValuePair<int, int> eave in eaves)
            {
                level += previous == eave.Value ? 1 : 0;
                previous = eave.Value;
            }

            // Égout droit : pan incliné vers le spectateur. Égout en V : pignon de face, faîte horizontal.
            float pitch = level * 2 >= eaves.Count - 1 ? RoofPitch : 0;
            foreach (int cell in area)
            {
                int x = cell % width;
                int eave = eaves[x];
                float ground = _current[eave * width + x].Lowest;
                float bottom = Nearest(planes, x) is float plane
                    ? Math.Max(eave - plane, ground) : ground + DefaultEave;
                bottom += (cell / width - eave) * pitch;
                wanted[cell] = TileSurface.Slope(bottom, bottom + pitch);
            }
        }

        private static float? Nearest(SortedDictionary<int, float> planes, int x)
        {
            float? best = null;
            int distance = int.MaxValue;
            foreach (KeyValuePair<int, float> pair in planes)
            {
                if (Math.Abs(pair.Key - x) < distance)
                {
                    distance = Math.Abs(pair.Key - x);
                    best = pair.Value;
                }
            }

            return best;
        }
    }
}
