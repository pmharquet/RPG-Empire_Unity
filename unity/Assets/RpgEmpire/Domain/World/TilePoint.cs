using System;

namespace RpgEmpire.Domain.World
{
    /// <summary>Point du plan logique (x, L), en tuiles. L croît vers le haut de la carte.</summary>
    public readonly struct TilePoint : IEquatable<TilePoint>
    {
        public TilePoint(double x, double l)
        {
            X = x;
            L = l;
        }

        public double X { get; }

        public double L { get; }

        /// <summary>Même point en simple précision, celle du combat et des déplacements.</summary>
        public static implicit operator TileVector(TilePoint point) => new TileVector((float)point.X, (float)point.L);

        public double DistanceTo(TilePoint other)
        {
            double dx = X - other.X;
            double dl = L - other.L;
            return Math.Sqrt(dx * dx + dl * dl);
        }

        public bool Equals(TilePoint other) => X.Equals(other.X) && L.Equals(other.L);

        public override bool Equals(object? obj) => obj is TilePoint other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(X, L);

        public override string ToString() => FormattableString.Invariant($"({X:0.###} ; {L:0.###})");
    }
}
