using System;

namespace RpgEmpire.Domain.World
{
    public sealed class RectangleShape : CollisionShape
    {
        public RectangleShape(TileRect rect)
            : base(rect)
        {
            if (!(rect.Width > TileRect.Epsilon) || !(rect.Depth > TileRect.Epsilon))
            {
                throw new ArgumentException("Rectangle sans surface.", nameof(rect));
            }
        }

        public override double Area => Bounds.Area;

        public override bool Overlaps(in TileRect rect) => Bounds.Overlaps(rect);

        public override bool Contains(TilePoint point) => Bounds.Contains(point);

        public override ExtrudedPrimitive Extrude(double height, double baseHeight = 0) =>
            ExtrudedPrimitive.Box(Bounds, baseHeight, height);
    }
}
