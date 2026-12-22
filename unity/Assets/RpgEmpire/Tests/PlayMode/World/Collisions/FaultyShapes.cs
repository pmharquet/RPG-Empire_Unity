using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.PlayMode.World.Collisions
{
    /// <summary>Obstacles faussés exprès, pour vérifier que <see cref="SweepRule"/> voit une panne.</summary>
    public static class FaultyShapes
    {
        /// <summary>Obstacle dont chaque côté recule de <paramref name="by"/>, ou rien s'il disparaît.</summary>
        public static CollisionShape? Shrink(CollisionShape shape, double by)
        {
            TileRect bounds = shape.Bounds;
            if (Math.Min(bounds.Width, bounds.Depth) <= 2.5 * by)
            {
                return null;
            }

            switch (shape)
            {
                case RectangleShape _:
                    return new RectangleShape(TileRect.FromBounds(
                        bounds.MinX + by, bounds.MinL + by, bounds.MaxX - by, bounds.MaxL - by));
                case CircleShape circle:
                    return new CircleShape(bounds.Center, circle.Radius - by);
                case EllipseShape ellipse:
                    return new EllipseShape(ellipse.Center, ellipse.RadiusX - by, ellipse.RadiusL - by);
                case ConvexPolygonShape prism:
                    IReadOnlyList<TilePoint> outline = PrismTolerance.ClipTo(prism, by, prism.Vertices);
                    return outline.Count < 3 ? null : new ConvexPolygonShape(outline);
                default:
                    throw new ArgumentOutOfRangeException(nameof(shape), shape, "Forme inconnue.");
            }
        }

        /// <summary>Point intérieur : toute droite qui y passe traverse l'obstacle.</summary>
        public static TilePoint InsideOf(CollisionShape shape) => shape is ConvexPolygonShape prism
            ? new TilePoint(prism.Vertices.Average(vertex => vertex.X), prism.Vertices.Average(vertex => vertex.L))
            : shape.Bounds.Center;
    }
}
