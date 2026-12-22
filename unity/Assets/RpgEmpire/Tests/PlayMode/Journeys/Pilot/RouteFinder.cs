using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.PlayMode.Journeys
{
    /// <summary>
    /// A* en quatre directions sur les positions où le joueur tient, qui contourne les monstres hostiles quand le détour
    /// reste raisonnable.
    /// </summary>
    internal sealed class RouteFinder
    {
        // Un monstre remarque le joueur à 6,25 tuiles.
        private const float DangerRadius = 7.5f;
        private const float DangerCost = 6f;

        // Un passage étroit se prend, mais pas pour gagner un pas.
        private const float TightCost = 2f;

        // Un monstre arrête le joueur, mais il peut bouger : le contourner, sauf s'il ne reste que ce passage.
        private const float BodyCost = 60f;
        private const int StartSearchRadius = 12;

        // Au-delà, la case trouvée serait de l'autre côté du monstre.
        private const int FreeStartRadius = 3;

        private static readonly (int Column, int Row)[] Steps = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        private readonly WalkMap _map;
        private readonly float[] _cost;
        private readonly int[] _previous;
        private readonly float[] _danger;
        private readonly List<(float Priority, int Cell)> _heap = new List<(float, int)>();

        public RouteFinder(WalkMap map)
        {
            _map = map;
            int size = map.Width * map.Depth;
            _cost = new float[size];
            _previous = new int[size];
            _danger = new float[size];
        }

        /// <summary>
        /// Positions à traverser jusqu'à la première qui convient, lignes droites réduites à leurs extrémités.
        /// Null si aucune n'est accessible.
        /// </summary>
        /// <param name="from">Position du joueur.</param>
        /// <param name="isGoal">Vrai pour une position d'arrivée.</param>
        /// <param name="towards">Point visé, qui accélère la recherche ; null si l'arrivée n'est pas connue.</param>
        /// <param name="threats">Monstres dont il ne faut pas attirer l'attention.</param>
        /// <param name="bodies">Place occupée par les monstres sur le chemin.</param>
        public List<MapPosition>? Find(
            MapPosition from,
            Func<MapPosition, bool> isGoal,
            MapPosition? towards,
            IEnumerable<MapPosition> threats,
            IEnumerable<TileRect> bodies)
        {
            SpreadDanger(threats);
            AvoidBodies(bodies);
            Array.Fill(_cost, float.PositiveInfinity);
            _heap.Clear();

            int start = NearestCell(from);
            _cost[start] = 0f;
            _previous[start] = -1;
            Push(0f, start);
            while (_heap.Count > 0)
            {
                (float priority, int cell) = Pop();
                int column = cell % _map.Width;
                int row = cell / _map.Width;
                MapPosition here = _map.PositionOf(column, row);
                if (cell != start && priority > _cost[cell] + Remaining(here, towards) + 0.001f)
                {
                    continue;
                }

                if (isGoal(here))
                {
                    return Trace(cell);
                }

                foreach ((int stepColumn, int stepRow) in Steps)
                {
                    int nextColumn = column + stepColumn;
                    int nextRow = row + stepRow;
                    WalkMap.Room room = _map.At(nextColumn, nextRow);
                    if (room == WalkMap.Room.Blocked)
                    {
                        continue;
                    }

                    int next = (nextRow * _map.Width) + nextColumn;
                    float cost = _cost[cell]
                        + (WalkMap.Step * (1f + _danger[next] + (room == WalkMap.Room.Tight ? TightCost : 0f)));
                    if (cost < _cost[next])
                    {
                        _cost[next] = cost;
                        _previous[next] = cell;
                        Push(cost + Remaining(_map.PositionOf(nextColumn, nextRow), towards), next);
                    }
                }
            }

            return null;
        }

        private static float Remaining(MapPosition here, MapPosition? towards)
        {
            // Sous la distance réelle : l'arrivée est une zone autour du point, pas le point.
            return towards is MapPosition target
                ? Math.Max(0f, Math.Abs(target.X - here.X) + Math.Abs(target.Row - here.Row) - 4f)
                : 0f;
        }

        /// <summary>
        /// Case de départ, la plus proche du joueur. Un monstre qui le touche peut la couvrir : le pilote pousserait
        /// contre lui sans jamais l'atteindre.
        /// </summary>
        private int NearestCell(MapPosition position)
        {
            return NearestCell(position, FreeStartRadius, true)
                ?? NearestCell(position, StartSearchRadius, false)
                ?? throw new JourneyFailure($"Le joueur ne tient nulle part autour de {position}");
        }

        private int? NearestCell(MapPosition position, int maxRadius, bool avoidsBodies)
        {
            (int column, int row) = _map.CellAt(position);
            for (int radius = 0; radius <= maxRadius; radius++)
            {
                float bestDistance = float.PositiveInfinity;
                int best = -1;
                for (int y = row - radius; y <= row + radius; y++)
                {
                    for (int x = column - radius; x <= column + radius; x++)
                    {
                        if (_map.At(x, y) != WalkMap.Room.Blocked
                            && !(avoidsBodies && _danger[(y * _map.Width) + x] >= BodyCost)
                            && _map.PositionOf(x, y).DistanceTo(position) < bestDistance)
                        {
                            bestDistance = _map.PositionOf(x, y).DistanceTo(position);
                            best = (y * _map.Width) + x;
                        }
                    }
                }

                if (best >= 0)
                {
                    return best;
                }
            }

            return null;
        }

        private List<MapPosition> Trace(int goal)
        {
            var cells = new List<int>();
            for (int cell = goal; cell >= 0; cell = _previous[cell])
            {
                cells.Add(cell);
            }

            cells.Reverse();
            return cells
                .Where((cell, i) => i == 0 || i == cells.Count - 1 || cell - cells[i - 1] != cells[i + 1] - cell)
                .Select(cell => _map.PositionOf(cell % _map.Width, cell / _map.Width))
                .ToList();
        }

        private void SpreadDanger(IEnumerable<MapPosition> threats)
        {
            Array.Clear(_danger, 0, _danger.Length);
            int reach = (int)Math.Ceiling(DangerRadius / WalkMap.Step);
            foreach (MapPosition threat in threats)
            {
                (int column, int row) = _map.CellAt(threat);
                for (int y = Math.Max(0, row - reach); y <= Math.Min(_map.Depth - 1, row + reach); y++)
                {
                    for (int x = Math.Max(0, column - reach); x <= Math.Min(_map.Width - 1, column + reach); x++)
                    {
                        float distance = _map.PositionOf(x, y).DistanceTo(threat);
                        if (distance < DangerRadius)
                        {
                            _danger[(y * _map.Width) + x] += DangerCost * (1f - (distance / DangerRadius));
                        }
                    }
                }
            }
        }

        private void AvoidBodies(IEnumerable<TileRect> bodies)
        {
            foreach (TileRect body in bodies)
            {
                int reach = (int)Math.Ceiling((Math.Max(body.Width, body.Depth) + 1) / WalkMap.Step);
                (int column, int row) = _map.CellAt(new MapPosition((float)body.Center.X, (float)body.Center.L));
                for (int y = Math.Max(0, row - reach); y <= Math.Min(_map.Depth - 1, row + reach); y++)
                {
                    for (int x = Math.Max(0, column - reach); x <= Math.Min(_map.Width - 1, column + reach); x++)
                    {
                        if (_map.BodyAt(_map.PositionOf(x, y)).Overlaps(body))
                        {
                            _danger[(y * _map.Width) + x] += BodyCost;
                        }
                    }
                }
            }
        }

        private void Push(float priority, int cell)
        {
            _heap.Add((priority, cell));
            int child = _heap.Count - 1;
            while (child > 0)
            {
                int parent = (child - 1) / 2;
                if (_heap[parent].Priority <= _heap[child].Priority)
                {
                    break;
                }

                (_heap[parent], _heap[child]) = (_heap[child], _heap[parent]);
                child = parent;
            }
        }

        private (float Priority, int Cell) Pop()
        {
            (float, int) top = _heap[0];
            int last = _heap.Count - 1;
            _heap[0] = _heap[last];
            _heap.RemoveAt(last);
            int parent = 0;
            while (true)
            {
                int child = (2 * parent) + 1;
                if (child >= last)
                {
                    return top;
                }

                if (child + 1 < last && _heap[child + 1].Priority < _heap[child].Priority)
                {
                    child++;
                }

                if (_heap[parent].Priority <= _heap[child].Priority)
                {
                    return top;
                }

                (_heap[parent], _heap[child]) = (_heap[child], _heap[parent]);
                parent = child;
            }
        }
    }
}
