using System;

namespace RpgEmpire.Domain.Relief
{
    /// <summary>
    /// Surface d'une case : hauteur à chacun de ses coins à l'écran. Le coin (x, L) de hauteur h est en
    /// (x, h, L − h), donc à l'écran en (x, L) quelle que soit h.
    /// </summary>
    public readonly struct TileSurface : IEquatable<TileSurface>
    {
        public TileSurface(float bottomLeft, float topLeft, float topRight, float bottomRight)
        {
            BottomLeft = bottomLeft;
            TopLeft = topLeft;
            TopRight = topRight;
            BottomRight = bottomRight;
        }

        public float BottomLeft { get; }

        public float TopLeft { get; }

        public float TopRight { get; }

        public float BottomRight { get; }

        public float Lowest => Math.Min(Math.Min(BottomLeft, TopLeft), Math.Min(TopRight, BottomRight));

        public float Highest => Math.Max(Math.Max(BottomLeft, TopLeft), Math.Max(TopRight, BottomRight));

        public bool IsFlat => Lowest == Highest;

        /// <summary>Plan vertical : la hauteur monte d'une tuile par ligne.</summary>
        public bool IsUpright => TopLeft - BottomLeft == 1 && TopRight - BottomRight == 1;

        public static TileSurface Flat(float height) => new TileSurface(height, height, height, height);

        public static TileSurface Slope(float bottom, float top) => new TileSurface(bottom, top, top, bottom);

        /// <summary>Hauteur au point (u, v) de la case, avec le découpage en triangles du maillage.</summary>
        public float HeightAt(float u, float v) => v >= u
            ? BottomLeft + v * (TopLeft - BottomLeft) + u * (TopRight - TopLeft)
            : BottomLeft + u * (BottomRight - BottomLeft) + v * (TopRight - BottomRight);

        /// <summary>
        /// Plus haute des deux, coin par coin. Comme les deux surfaces partagent leur découpage en triangles,
        /// le résultat est au-dessus de chacune en tout point.
        /// </summary>
        public static TileSurface Max(TileSurface a, TileSurface b) => new TileSurface(
            Math.Max(a.BottomLeft, b.BottomLeft), Math.Max(a.TopLeft, b.TopLeft),
            Math.Max(a.TopRight, b.TopRight), Math.Max(a.BottomRight, b.BottomRight));

        public bool Equals(TileSurface other) =>
            BottomLeft == other.BottomLeft && TopLeft == other.TopLeft
            && TopRight == other.TopRight && BottomRight == other.BottomRight;

        public override bool Equals(object obj) => obj is TileSurface other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(BottomLeft, TopLeft, TopRight, BottomRight);

        public override string ToString() => $"[{BottomLeft} {TopLeft} {TopRight} {BottomRight}]";
    }
}
