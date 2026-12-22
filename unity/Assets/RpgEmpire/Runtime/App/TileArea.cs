using System;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Runtime.App
{
    /// <summary>Rectangle de tuiles de la carte, ligne comptée depuis le bas.</summary>
    public readonly struct TileArea
    {
        public TileArea(int x, int line, int width, int height)
        {
            if (width <= 0 || height <= 0)
            {
                throw new ArgumentException($"Rectangle vide : {width} x {height}.");
            }

            X = x;
            Line = line;
            Width = width;
            Height = height;
        }

        public int X { get; }

        public int Line { get; }

        public int Width { get; }

        public int Height { get; }

        public MapPosition Center => new MapPosition(X + (Width / 2f), Line + (Height / 2f));

        public bool Contains(MapPosition position) =>
            position.X >= X && position.X < X + Width && position.Row >= Line && position.Row < Line + Height;
    }
}
