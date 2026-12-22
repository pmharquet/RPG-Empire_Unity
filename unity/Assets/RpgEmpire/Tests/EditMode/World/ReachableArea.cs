using System;
using System.Collections.Generic;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.World
{
    /// <summary>
    /// Positions atteintes de proche en proche, sur un réseau de points aligné sur le départ.
    /// Chaque pas teste la surface balayée, pas seulement l'arrivée.
    /// </summary>
    internal sealed class ReachableArea
    {
        private readonly TilePoint _start;
        private readonly double _step;
        private readonly HashSet<(int, int)> _nodes = new HashSet<(int, int)>();

        public ReachableArea(CollisionMap map, Footprint footprint, TilePoint start, double step)
        {
            _start = start;
            _step = step;

            var queue = new Queue<(int, int)>();
            if (!map.IsBlocked(footprint.At(start)))
            {
                _nodes.Add((0, 0));
                queue.Enqueue((0, 0));
            }

            while (queue.Count > 0)
            {
                (int column, int row) = queue.Dequeue();
                TileRect from = footprint.At(PositionOf(column, row));
                foreach ((int dx, int dl) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    (int, int) next = (column + dx, row + dl);
                    if (_nodes.Contains(next))
                    {
                        continue;
                    }

                    TileRect to = footprint.At(PositionOf(column + dx, row + dl));
                    var swept = TileRect.FromBounds(
                        Math.Min(from.MinX, to.MinX), Math.Min(from.MinL, to.MinL),
                        Math.Max(from.MaxX, to.MaxX), Math.Max(from.MaxL, to.MaxL));
                    if (!map.IsBlocked(swept))
                    {
                        _nodes.Add(next);
                        queue.Enqueue(next);
                    }
                }
            }
        }

        public int Count => _nodes.Count;

        public IEnumerable<TilePoint> Positions
        {
            get
            {
                foreach ((int column, int row) in _nodes)
                {
                    yield return PositionOf(column, row);
                }
            }
        }

        public bool Any(Func<TilePoint, bool> predicate)
        {
            foreach (TilePoint position in Positions)
            {
                if (predicate(position))
                {
                    return true;
                }
            }

            return false;
        }

        private TilePoint PositionOf(int column, int row) =>
            new TilePoint(_start.X + column * _step, _start.L + row * _step);
    }
}
