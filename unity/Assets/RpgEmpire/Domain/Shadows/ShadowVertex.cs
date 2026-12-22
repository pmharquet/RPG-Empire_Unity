using System;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>Point du monde, en tuiles : X à droite, Y en hauteur, Z vers le fond (z = L − h).</summary>
    public readonly struct ShadowVertex : IEquatable<ShadowVertex>
    {
        public ShadowVertex(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float X { get; }

        public float Y { get; }

        public float Z { get; }

        public bool Equals(ShadowVertex other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);

        public override bool Equals(object? obj) => obj is ShadowVertex other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(X, Y, Z);

        public override string ToString() => FormattableString.Invariant($"({X:0.###} ; {Y:0.###} ; {Z:0.###})");
    }
}
