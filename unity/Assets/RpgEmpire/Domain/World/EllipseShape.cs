using System;

namespace RpgEmpire.Domain.World
{
    /// <summary>Ellipse exacte d'axes parallèles à x et L (corrige l'approximation par un cercle, BUG-19).</summary>
    public sealed class EllipseShape : CollisionShape
    {
        /// <summary>
        /// Nombre de côtés du prisme extrudé. Une boîte qui le heurte selon X ou L s'arrête à moins de 0,8 % du
        /// rayon de l'arrêt exact.
        /// </summary>
        public const int PrismSides = 64;

        public EllipseShape(TilePoint center, double radiusX, double radiusL)
            : base(TileRect.FromCenter(center.X, center.L, 2 * radiusX, 2 * radiusL))
        {
            if (!(radiusX > TileRect.Epsilon) || !(radiusL > TileRect.Epsilon))
            {
                throw new ArgumentException("Ellipse sans surface.");
            }

            Center = center;
            RadiusX = radiusX;
            RadiusL = radiusL;
        }

        public TilePoint Center { get; }

        public double RadiusX { get; }

        public double RadiusL { get; }

        public override double Area => Math.PI * RadiusX * RadiusL;

        public override bool Overlaps(in TileRect rect) => Overlaps(Center, RadiusX, RadiusL, rect);

        public override bool Contains(TilePoint point)
        {
            double x = (point.X - Center.X) / RadiusX;
            double l = (point.L - Center.L) / RadiusL;
            return x * x + l * l <= 1;
        }

        public override ExtrudedPrimitive Extrude(double height, double baseHeight = 0)
        {
            const int sidesPerQuadrant = PrismSides / 4;
            var outline = new TilePoint[PrismSides];
            for (int i = 0; i < PrismSides; i++)
            {
                // Sommets resserrés vers les quatre pôles : une boîte qui les effleure en glissant selon un axe
                // y amplifie le moindre écart de contour.
                double t = (double)(i % sidesPerQuadrant) / sidesPerQuadrant;
                double angle = Math.PI / 2 * (i / sidesPerQuadrant + t * t * (3 - 2 * t));
                outline[i] = new TilePoint(Center.X + RadiusX * Math.Cos(angle), Center.L + RadiusL * Math.Sin(angle));
            }

            return ExtrudedPrimitive.Prism(Bounds, outline, baseHeight, height);
        }

        /// <summary>
        /// Une mise à l'échelle par axe ramène l'ellipse au cercle unité et laisse le rectangle aligné :
        /// il suffit alors de tester le point du rectangle le plus proche du centre.
        /// </summary>
        internal static bool Overlaps(TilePoint center, double radiusX, double radiusL, in TileRect rect)
        {
            double x = Math.Max(rect.MinX, Math.Min(center.X, rect.MaxX)) - center.X;
            double l = Math.Max(rect.MinL, Math.Min(center.L, rect.MaxL)) - center.L;
            x /= radiusX;
            l /= radiusL;
            return x * x + l * l < 1 - TileRect.Epsilon;
        }
    }
}
