using System;
using System.Collections.Generic;

namespace RpgEmpire.Runtime.Diagnostics.Performance
{
    /// <summary>Quantités posées sur la carte, rangées par tuile, pour compter vite ce que montre une vue.</summary>
    public sealed class TileCounts
    {
        private readonly int _width;
        private readonly int _depth;

        // Somme de tout ce qui est plus bas et plus à gauche : une vue se compte en quatre lectures.
        private readonly double[,] _sums;

        /// <param name="width">Largeur de la carte, en tuiles.</param>
        /// <param name="depth">Profondeur de la carte, en tuiles.</param>
        /// <param name="items">Positions en tuiles et quantités. Hors de la carte, elles sont ignorées.</param>
        public TileCounts(int width, int depth, IEnumerable<(float X, float Row, double Amount)> items)
        {
            if (width <= 0 || depth <= 0)
            {
                throw new ArgumentException("La carte doit avoir une taille positive.");
            }

            _width = width;
            _depth = depth;
            _sums = new double[width + 1, depth + 1];
            foreach ((float x, float row, double amount) in items)
            {
                int column = (int)Math.Floor(x);
                int line = (int)Math.Floor(row);
                if (column >= 0 && column < width && line >= 0 && line < depth)
                {
                    _sums[column + 1, line + 1] += amount;
                }
            }

            for (int column = 1; column <= width; column++)
            {
                for (int line = 1; line <= depth; line++)
                {
                    _sums[column, line] +=
                        _sums[column - 1, line] + _sums[column, line - 1] - _sums[column - 1, line - 1];
                }
            }
        }

        /// <summary>Quantité des tuiles que touche une vue centrée ici, même en partie.</summary>
        public double CountIn(float centerX, float centerRow, float viewWidth, float viewDepth)
        {
            int left = Clamp(Math.Floor(centerX - (viewWidth / 2d)), _width);
            int right = Clamp(Math.Ceiling(centerX + (viewWidth / 2d)), _width);
            int bottom = Clamp(Math.Floor(centerRow - (viewDepth / 2d)), _depth);
            int top = Clamp(Math.Ceiling(centerRow + (viewDepth / 2d)), _depth);
            return _sums[right, top] - _sums[left, top] - _sums[right, bottom] + _sums[left, bottom];
        }

        private static int Clamp(double value, int size) => (int)Math.Max(0d, Math.Min(size, value));
    }
}
