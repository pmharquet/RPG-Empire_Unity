using System;

namespace RpgEmpire.Domain.World
{
    /// <summary>Point, déplacement ou vitesse du plan logique, en tuiles : X vers la droite, Y vers le haut de la carte (ligne L).</summary>
    public readonly struct TileVector : IEquatable<TileVector>
    {
        public static readonly TileVector Zero = default;

        public TileVector(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float X { get; }
        public float Y { get; }
        public float Length => MathF.Sqrt((X * X) + (Y * Y));

        /// <summary>
        /// Longueur calculée en double puis arrondie : peut différer de <see cref="Length"/> au dernier bit. La
        /// vitesse du joueur et le blocage de face en dépendent.
        /// </summary>
        internal float LengthInDouble => (float)Math.Sqrt((double)X * X + (double)Y * Y);

        public TileVector Normalized()
        {
            var length = LengthInDouble;
            return length > 0f ? new TileVector(X / length, Y / length) : Zero;
        }

        public bool IsZero => X == 0f && Y == 0f;

        public float DistanceTo(TileVector other) => (other - this).Length;

        public static float Dot(TileVector a, TileVector b) => a.X * b.X + a.Y * b.Y;
        public static TileVector operator +(TileVector a, TileVector b) => new TileVector(a.X + b.X, a.Y + b.Y);
        public static TileVector operator -(TileVector a, TileVector b) => new TileVector(a.X - b.X, a.Y - b.Y);
        public static TileVector operator *(TileVector a, float factor) => new TileVector(a.X * factor, a.Y * factor);

        public bool Equals(TileVector other) => X.Equals(other.X) && Y.Equals(other.Y);
        public override bool Equals(object? obj) => obj is TileVector other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public override string ToString() => FormattableString.Invariant($"({X}, {Y})");
    }
}
