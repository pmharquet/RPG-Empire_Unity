using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgEmpire.Domain.World
{
    /// <summary>
    /// Réduit un ensemble de rectangles sans changer d'un point la surface couverte : retire les rectangles
    /// inclus dans un autre et soude ceux qui partagent la même bande et se touchent ou se chevauchent.
    /// </summary>
    public static class RectangleMerger
    {
        public static IReadOnlyList<TileRect> Merge(IEnumerable<TileRect> rectangles)
        {
            List<TileRect> current = rectangles.ToList();
            int before;
            do
            {
                before = current.Count;
                current = RemoveContained(current);
                current = JoinAlong(current, Axis.X);
                current = JoinAlong(current, Axis.L);
            }
            while (current.Count < before);

            return current;
        }

        private static List<TileRect> RemoveContained(List<TileRect> rectangles)
        {
            var kept = new List<TileRect>();
            if (rectangles.Count == 0)
            {
                return kept;
            }

            var index = new CoverIndex(rectangles);
            foreach (TileRect candidate in rectangles.OrderByDescending(r => r.Area))
            {
                if (!index.IsCovered(candidate))
                {
                    kept.Add(candidate);
                    index.Add(candidate);
                }
            }

            return kept;
        }

        private static List<TileRect> JoinAlong(List<TileRect> rectangles, Axis axis)
        {
            var result = new List<TileRect>();
            IEnumerable<IGrouping<(double, double), TileRect>> bands = axis == Axis.X
                ? rectangles.GroupBy(r => (r.MinL, r.MaxL))
                : rectangles.GroupBy(r => (r.MinX, r.MaxX));

            foreach (IGrouping<(double, double), TileRect> band in bands)
            {
                TileRect? open = null;
                foreach (TileRect next in band.OrderBy(r => axis == Axis.X ? r.MinX : r.MinL))
                {
                    if (open is TileRect previous && Touches(previous, next, axis))
                    {
                        open = Union(previous, next);
                        continue;
                    }

                    if (open is TileRect finished)
                    {
                        result.Add(finished);
                    }

                    open = next;
                }

                if (open is TileRect last)
                {
                    result.Add(last);
                }
            }

            return result;
        }

        private static bool Touches(TileRect previous, TileRect next, Axis axis) =>
            axis == Axis.X ? next.MinX <= previous.MaxX : next.MinL <= previous.MaxL;

        // Comparaisons exactes, sans tolérance : aucune dérive de surface même sur des bords fractionnaires.
        private static bool Covers(TileRect outer, TileRect inner) =>
            outer.MinX <= inner.MinX && outer.MaxX >= inner.MaxX && outer.MinL <= inner.MinL && outer.MaxL >= inner.MaxL;

        private static TileRect Union(TileRect a, TileRect b) => TileRect.FromBounds(
            Math.Min(a.MinX, b.MinX), Math.Min(a.MinL, b.MinL), Math.Max(a.MaxX, b.MaxX), Math.Max(a.MaxL, b.MaxL));

        /// <summary>
        /// Rectangles rangés dans toutes les cases qu'ils touchent. Celui qui en couvre un autre touche la case de son
        /// coin : cette seule case est à parcourir.
        /// </summary>
        private sealed class CoverIndex
        {
            private const int Side = 64;

            private readonly List<TileRect>?[] _cells = new List<TileRect>?[Side * Side];
            private readonly TileRect _bounds;

            public CoverIndex(List<TileRect> rectangles)
            {
                _bounds = rectangles[0];
                foreach (TileRect rectangle in rectangles)
                {
                    _bounds = Union(_bounds, rectangle);
                }
            }

            public void Add(TileRect rectangle)
            {
                int lastColumn = Column(rectangle.MaxX);
                int lastRow = Row(rectangle.MaxL);
                for (int row = Row(rectangle.MinL); row <= lastRow; row++)
                {
                    for (int column = Column(rectangle.MinX); column <= lastColumn; column++)
                    {
                        (_cells[(row * Side) + column] ??= new List<TileRect>()).Add(rectangle);
                    }
                }
            }

            public bool IsCovered(TileRect candidate)
            {
                List<TileRect>? nearby = _cells[(Row(candidate.MinL) * Side) + Column(candidate.MinX)];
                if (nearby == null)
                {
                    return false;
                }

                foreach (TileRect other in nearby)
                {
                    if (Covers(other, candidate))
                    {
                        return true;
                    }
                }

                return false;
            }

            private int Column(double x) => CellOf(x, _bounds.MinX, _bounds.MaxX);

            private int Row(double l) => CellOf(l, _bounds.MinL, _bounds.MaxL);

            private static int CellOf(double value, double min, double max) =>
                max > min ? Math.Min(Side - 1, (int)((value - min) / (max - min) * Side)) : 0;
        }
    }
}
