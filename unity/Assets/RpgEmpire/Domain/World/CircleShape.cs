using System;

namespace RpgEmpire.Domain.World
{
    public sealed class CircleShape : CollisionShape
    {
        public CircleShape(TilePoint center, double radius)
            : base(TileRect.FromCenter(center.X, center.L, 2 * radius, 2 * radius))
        {
            if (!(radius > TileRect.Epsilon))
            {
                throw new ArgumentException("Cercle sans surface.", nameof(radius));
            }

            Center = center;
            Radius = radius;
        }

        public TilePoint Center { get; }

        public double Radius { get; }

        public override double Area => Math.PI * Radius * Radius;

        public override bool Overlaps(in TileRect rect) =>
            EllipseShape.Overlaps(Center, Radius, Radius, rect);

        public override bool Contains(TilePoint point) => Center.DistanceTo(point) <= Radius;

        public override ExtrudedPrimitive Extrude(double height, double baseHeight = 0) =>
            ExtrudedPrimitive.Cylinder(Bounds, Radius, baseHeight, height);
    }
}
