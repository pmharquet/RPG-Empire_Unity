using System;

namespace RpgEmpire.Domain.World
{
    /// <summary>
    /// Rectangle du plan logique, aligné sur les axes, en tuiles. Deux formes qui ne font que se toucher ne se
    /// chevauchent pas, et une forme d'aire nulle ne chevauche rien. Se construit par <see cref="FromBounds"/> ou
    /// <see cref="FromSize"/> : quatre nombres seuls ne diraient pas s'ils donnent des bornes ou une taille.
    /// </summary>
    public readonly struct TileRect : IEquatable<TileRect>
    {
        /// <summary>Pénétration en deçà de laquelle un contact n'est pas un chevauchement (bruit d'arrondi).</summary>
        public const double Epsilon = 1e-9;

        private TileRect(double minX, double minL, double maxX, double maxL, double width, double depth)
        {
            MinX = minX;
            MinL = minL;
            MaxX = maxX;
            MaxL = maxL;
            Width = width;
            Depth = depth;
        }

        public double MinX { get; }

        public double MinL { get; }

        public double MaxX { get; }

        public double MaxL { get; }

        /// <summary>Largeur ; celle demandée à <see cref="FromSize"/>, sans l'arrondi de ses bords.</summary>
        public double Width { get; }

        /// <summary>Taille selon L ; même remarque que <see cref="Width"/>.</summary>
        public double Depth { get; }

        /// <summary>Autre nom de <see cref="Depth"/>.</summary>
        public double Height => Depth;

        /// <summary>Bord gauche, en simple précision.</summary>
        public float X => (float)MinX;

        /// <summary>Bord bas, en simple précision.</summary>
        public float Y => (float)MinL;

        /// <summary>Bord droit, en simple précision.</summary>
        public float Right => (float)MaxX;

        /// <summary>Bord haut, en simple précision.</summary>
        public float Top => (float)MaxL;

        public double Area => Width * Depth;

        public TilePoint Center => new TilePoint(MinX + Width / 2, MinL + Depth / 2);

        public static TileRect FromBounds(double minX, double minL, double maxX, double maxL)
        {
            if (!(maxX >= minX) || !(maxL >= minL))
            {
                throw new ArgumentException("Les bornes du rectangle sont inversées ou invalides.");
            }

            return new TileRect(minX, minL, maxX, maxL, maxX - minX, maxL - minL);
        }

        /// <summary>
        /// Rectangle donné par son coin bas gauche et sa taille. Les bords droit et haut sont arrondis en simple
        /// précision, comme les positions du combat : deux corps posés bord à bord se touchent sans se chevaucher.
        /// </summary>
        public static TileRect FromSize(float x, float y, float width, float height)
        {
            if (!(width >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(width));
            }

            if (!(height >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(height));
            }

            return new TileRect(x, y, (float)(x + width), (float)(y + height), width, height);
        }

        public static TileRect FromCenter(TileVector center, float width, float height) =>
            FromSize(center.X - width / 2f, center.Y - height / 2f, width, height);

        public static TileRect FromCenter(double x, double l, double width, double depth) =>
            FromBounds(x - width / 2, l - depth / 2, x + width / 2, l + depth / 2);

        public bool Overlaps(in TileRect other) =>
            MinX < other.MaxX - Epsilon && MaxX > other.MinX + Epsilon &&
            MinL < other.MaxL - Epsilon && MaxL > other.MinL + Epsilon &&
            Area > 0 && other.Area > 0;

        public bool Overlaps(TileCircle circle)
        {
            if (!(Area > 0) || circle.Radius <= 0f)
            {
                return false;
            }

            float dx = circle.Center.X - Math.Max(X, Math.Min(circle.Center.X, Right));
            float dy = circle.Center.Y - Math.Max(Y, Math.Min(circle.Center.Y, Top));
            return dx * dx + dy * dy < circle.Radius * circle.Radius;
        }

        public bool Contains(in TileRect other) =>
            MinX <= other.MinX + Epsilon && MaxX >= other.MaxX - Epsilon &&
            MinL <= other.MinL + Epsilon && MaxL >= other.MaxL - Epsilon;

        public bool Contains(TilePoint point) =>
            point.X >= MinX && point.X <= MaxX && point.L >= MinL && point.L <= MaxL;

        public TileRect Translate(double dx, double dl) =>
            FromBounds(MinX + dx, MinL + dl, MaxX + dx, MaxL + dl);

        /// <summary>Surface balayée par ce rectangle lors d'une translation selon un seul axe.</summary>
        internal TileRect Sweep(Axis axis, double delta)
        {
            double before = Math.Min(delta, 0);
            double after = Math.Max(delta, 0);
            return axis == Axis.X
                ? FromBounds(MinX + before, MinL, MaxX + after, MaxL)
                : FromBounds(MinX, MinL + before, MaxX, MaxL + after);
        }

        public bool Equals(TileRect other) =>
            MinX.Equals(other.MinX) && MinL.Equals(other.MinL) && MaxX.Equals(other.MaxX) && MaxL.Equals(other.MaxL);

        public override bool Equals(object? obj) => obj is TileRect other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(MinX, MinL, MaxX, MaxL);

        public override string ToString() =>
            FormattableString.Invariant($"[{MinX:0.###} ; {MaxX:0.###}] x [{MinL:0.###} ; {MaxL:0.###}]");
    }

    internal enum Axis
    {
        X,
        L,
    }
}
