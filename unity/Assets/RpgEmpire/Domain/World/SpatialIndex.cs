using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.World
{
    /// <summary>Grille régulière de formes. Les requêtes n'allouent rien et ne modifient pas l'index.</summary>
    public sealed class SpatialIndex
    {
        private static readonly CollisionShape[] Empty = Array.Empty<CollisionShape>();

        private readonly TileRect _bounds;
        private readonly double _cellSize;
        private readonly int _columns;
        private readonly int _rows;
        private readonly CollisionShape[][] _cells;

        /// <param name="bounds">Région indexée. Les formes qui en débordent restent trouvables : elles sont rangées dans les cellules du bord.</param>
        public SpatialIndex(TileRect bounds, IEnumerable<CollisionShape> shapes, double cellSize = 2)
        {
            if (!(cellSize > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(cellSize));
            }

            _bounds = bounds;
            _cellSize = cellSize;
            _columns = Math.Max(1, (int)Math.Ceiling(bounds.Width / cellSize));
            _rows = Math.Max(1, (int)Math.Ceiling(bounds.Depth / cellSize));

            var lists = new List<CollisionShape>[_columns * _rows];
            foreach (CollisionShape shape in shapes)
            {
                CellRange range = RangeOf(shape.Bounds);
                for (int row = range.FirstRow; row <= range.LastRow; row++)
                {
                    for (int column = range.FirstColumn; column <= range.LastColumn; column++)
                    {
                        int cell = row * _columns + column;
                        (lists[cell] ??= new List<CollisionShape>()).Add(shape);
                    }
                }
            }

            _cells = Array.ConvertAll(lists, list => list?.ToArray() ?? Empty);
        }

        public bool AnyOverlap(in TileRect rect)
        {
            CellRange range = RangeOf(rect);
            for (int row = range.FirstRow; row <= range.LastRow; row++)
            {
                for (int column = range.FirstColumn; column <= range.LastColumn; column++)
                {
                    foreach (CollisionShape shape in _cells[row * _columns + column])
                    {
                        if (shape.Overlaps(rect))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>Ajoute à <paramref name="results"/> chaque forme qui chevauche le rectangle, une seule fois.</summary>
        public void Query(in TileRect rect, List<CollisionShape> results)
        {
            CellRange range = RangeOf(rect);
            for (int row = range.FirstRow; row <= range.LastRow; row++)
            {
                for (int column = range.FirstColumn; column <= range.LastColumn; column++)
                {
                    foreach (CollisionShape shape in _cells[row * _columns + column])
                    {
                        // Une forme étalée sur plusieurs cellules n'est rendue que par la première cellule commune.
                        CellRange own = RangeOf(shape.Bounds);
                        if (row == Math.Max(own.FirstRow, range.FirstRow) &&
                            column == Math.Max(own.FirstColumn, range.FirstColumn) &&
                            shape.Overlaps(rect))
                        {
                            results.Add(shape);
                        }
                    }
                }
            }
        }

        private CellRange RangeOf(in TileRect rect) => new CellRange(
            CellOf(rect.MinX - _bounds.MinX, _columns),
            CellOf(rect.MaxX - _bounds.MinX, _columns),
            CellOf(rect.MinL - _bounds.MinL, _rows),
            CellOf(rect.MaxL - _bounds.MinL, _rows));

        private int CellOf(double offset, int count) =>
            (int)Math.Max(0, Math.Min(count - 1, Math.Floor(offset / _cellSize)));

        private readonly struct CellRange
        {
            public CellRange(int firstColumn, int lastColumn, int firstRow, int lastRow)
            {
                FirstColumn = firstColumn;
                LastColumn = lastColumn;
                FirstRow = firstRow;
                LastRow = lastRow;
            }

            public int FirstColumn { get; }

            public int LastColumn { get; }

            public int FirstRow { get; }

            public int LastRow { get; }
        }
    }
}
