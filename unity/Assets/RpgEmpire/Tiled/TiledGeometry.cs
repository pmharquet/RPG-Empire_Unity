using System;

namespace RpgEmpire.Tiled
{
    public readonly struct TiledVector : IEquatable<TiledVector>
    {
        public TiledVector(double x, double y)
        {
            X = x;
            Y = y;
        }

        public double X { get; }

        public double Y { get; }

        public bool Equals(TiledVector other) => X.Equals(other.X) && Y.Equals(other.Y);

        public override bool Equals(object? obj) => obj is TiledVector other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(X, Y);

        public override string ToString() => FormattableString.Invariant($"({X}, {Y})");
    }

    /// <summary>Rectangle dont (X, Y) est le coin bas gauche, axe vers le haut.</summary>
    public readonly struct TiledRect
    {
        public TiledRect(double x, double y, double width, double height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public double X { get; }

        public double Y { get; }

        public double Width { get; }

        public double Height { get; }

        public TiledVector Center => new TiledVector(X + Width / 2, Y + Height / 2);

        public override string ToString() => FormattableString.Invariant($"({X}, {Y}, {Width} x {Height})");
    }

    /// <summary>Un point par coin d'un quad affiché, axe vers le haut.</summary>
    public readonly struct TileCorners
    {
        public TileCorners(TiledVector bottomLeft, TiledVector topLeft, TiledVector topRight, TiledVector bottomRight)
        {
            BottomLeft = bottomLeft;
            TopLeft = topLeft;
            TopRight = topRight;
            BottomRight = bottomRight;
        }

        public TiledVector BottomLeft { get; }

        public TiledVector TopLeft { get; }

        public TiledVector TopRight { get; }

        public TiledVector BottomRight { get; }
    }
}
