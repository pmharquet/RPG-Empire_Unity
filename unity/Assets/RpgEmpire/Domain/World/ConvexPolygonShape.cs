using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.World
{
    public sealed class ConvexPolygonShape : CollisionShape
    {
        private readonly TilePoint[] _vertices;

        /// <param name="vertices">Contour convexe, dans un sens quelconque.</param>
        public ConvexPolygonShape(IReadOnlyList<TilePoint> vertices)
            : this(PolygonGeometry.Normalize(vertices))
        {
        }

        private ConvexPolygonShape(TilePoint[] normalized)
            : base(PolygonGeometry.BoundsOf(normalized))
        {
            if (normalized.Length < 3 || !PolygonGeometry.IsConvex(normalized))
            {
                throw new ArgumentException("Le polygone doit être convexe et avoir une surface.");
            }

            _vertices = normalized;
            Area = PolygonGeometry.SignedArea(normalized);
        }

        /// <summary>Sommets en sens trigonométrique, sans doublon ni point aligné.</summary>
        public IReadOnlyList<TilePoint> Vertices => _vertices;

        public override double Area { get; }

        /// <summary>Axes séparateurs : ceux du rectangle (boîte englobante), puis la normale de chaque côté.</summary>
        public override bool Overlaps(in TileRect rect)
        {
            if (!Bounds.Overlaps(rect))
            {
                return false;
            }

            for (int i = 0; i < _vertices.Length; i++)
            {
                TilePoint a = _vertices[i];
                TilePoint b = _vertices[(i + 1) % _vertices.Length];
                double normalX = b.L - a.L;
                double normalL = a.X - b.X;

                // Coin du rectangle le plus enfoncé derrière ce côté.
                double x = normalX > 0 ? rect.MinX : rect.MaxX;
                double l = normalL > 0 ? rect.MinL : rect.MaxL;
                double length = Math.Sqrt(normalX * normalX + normalL * normalL);
                if (normalX * (x - a.X) + normalL * (l - a.L) >= -TileRect.Epsilon * length)
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Contains(TilePoint point)
        {
            for (int i = 0; i < _vertices.Length; i++)
            {
                if (PolygonGeometry.Cross(_vertices[i], _vertices[(i + 1) % _vertices.Length], point) < 0)
                {
                    return false;
                }
            }

            return true;
        }

        public override ExtrudedPrimitive Extrude(double height, double baseHeight = 0) =>
            ExtrudedPrimitive.Prism(Bounds, _vertices, baseHeight, height);
    }
}
