using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.PlayMode.World.Collisions
{
    /// <summary>
    /// Juge un balayage de la physique d'après le domaine. PhysX gonfle la boîte balayée : il s'arrête donc parfois trop
    /// tôt, contre un obstacle que la boîte ne fait que frôler. Il simplifie aussi les prismes, dans les limites de
    /// <see cref="PrismTolerance"/>. Tout autre écart est une erreur.
    /// </summary>
    public static class SweepRule
    {
        /// <summary>
        /// Gonflement de PhysX, en part de la plus petite demi-dimension de la boîte. Mesuré sur la carte vide : 0,00048
        /// pour 0,1 (dont 0,00002 retiré alors à la boîte), 0,00104 pour 0,2083 et 0,00125 pour 0,25.
        /// </summary>
        private const double MarginRatio = 0.005;

        private const double SweepPrecision = 1e-6;

        /// <summary>Le domaine tel que la physique le voit : une ellipse y est le prisme de son volume.</summary>
        public static CollisionMap AsVolumes(CollisionMap map) => new CollisionMap(
            map.Bounds,
            map.Shapes.Select(shape => shape is EllipseShape ? new ConvexPolygonShape(shape.Extrude(1).Outline) : shape));

        /// <summary>Marge de PhysX pour cette boîte, en tuiles.</summary>
        public static double MarginOf(TileRect body, double halfHeight) =>
            MarginRatio * Math.Min(halfHeight, Math.Min(body.Width, body.Depth) / 2);

        /// <summary>Distance du premier contact exact le long d'un axe, ou l'infini s'il n'y en a pas.</summary>
        public static double ContactOf(CollisionMap map, TileRect body, TilePoint direction, double length)
        {
            if (!map.IsBlocked(Swept(body, direction, length)))
            {
                return double.PositiveInfinity;
            }

            double free = 0;
            double blocked = length;
            while (blocked - free > SweepPrecision)
            {
                double middle = (free + blocked) / 2;
                if (map.IsBlocked(Swept(body, direction, middle)))
                {
                    blocked = middle;
                }
                else
                {
                    free = middle;
                }
            }

            return blocked;
        }

        /// <param name="map">Obstacles vus par la physique, rendus par <see cref="AsVolumes"/>.</param>
        /// <param name="body">Emprise au sol de la boîte, au départ.</param>
        /// <param name="halfHeight">Demi-hauteur de la boîte.</param>
        /// <param name="direction">Sens du trajet, le long d'un axe.</param>
        /// <param name="length">Longueur du trajet.</param>
        /// <param name="stop">Distance d'arrêt de la physique, ou l'infini si rien ne l'arrête.</param>
        /// <returns>L'écart, avec la part de la borne qu'il utilise, ou rien si l'arrêt est juste sans elle.</returns>
        public static SweepGap? FindGap(
            CollisionMap map, TileRect body, double halfHeight, TilePoint direction, double length, double stop)
        {
            double rounding = RoundingOf(body, length);
            double free = Math.Min(length, stop) - rounding;
            if (free > 0)
            {
                double late = LateShareOf(map, Swept(Inflate(body, -rounding), direction, free));
                if (late > 0)
                {
                    double contact = ContactOf(map, body, direction, length);
                    return new SweepGap(
                        FormattableString.Invariant($"arrêt trop tard : contact à {contact:0.######}, arrêt à {stop:0.######}"), late);
                }
            }

            double margin = MarginOf(body, halfHeight) + rounding;
            if (stop <= length)
            {
                double early = EarlyShareOf(map, Inflate(Swept(body, direction, stop, stop), margin));
                if (early > 0)
                {
                    return new SweepGap(
                        FormattableString.Invariant($"arrêt trop tôt : à {stop:0.######}, sans obstacle à moins de {margin:0.######}"),
                        early);
                }
            }

            return null;
        }

        /// <summary>Part du rognage admis qui explique que la physique ait traversé cette surface, nulle si elle est libre.</summary>
        private static double LateShareOf(CollisionMap map, TileRect crossed)
        {
            if (!map.Bounds.Contains(crossed))
            {
                return double.PositiveInfinity;
            }

            return Query(map, crossed).Select(shape => PrismTolerance.ShareOf(shape, crossed)).DefaultIfEmpty(0).Max();
        }

        /// <summary>Part de l'écart de planéité qui explique un arrêt ici, nulle si un obstacle touche déjà cette surface.</summary>
        private static double EarlyShareOf(CollisionMap map, TileRect reached)
        {
            const int Steps = 100;
            if (map.IsBlocked(reached))
            {
                return 0;
            }

            for (int step = 1; step <= Steps; step++)
            {
                double share = (double)step / Steps;
                if (Query(map, Inflate(reached, share * PrismTolerance.Flatness)).Any(shape => shape is ConvexPolygonShape))
                {
                    return share;
                }
            }

            return double.PositiveInfinity;
        }

        private static List<CollisionShape> Query(CollisionMap map, TileRect rect)
        {
            var shapes = new List<CollisionShape>();
            map.Query(rect, shapes);
            return shapes;
        }

        /// <summary>Quatre fois l'écart entre deux nombres en simple précision, à la plus grande coordonnée du trajet.</summary>
        private static double RoundingOf(TileRect body, double length)
        {
            double farthest = Math.Max(Math.Abs(body.MaxX), Math.Abs(body.MaxL)) + length;
            return 4 * Math.Pow(2, Math.Floor(Math.Log(farthest, 2)) - 23);
        }

        private static TileRect Swept(TileRect body, TilePoint direction, double to) => Swept(body, direction, 0, to);

        /// <summary>Surface couverte entre deux distances du trajet.</summary>
        private static TileRect Swept(TileRect body, TilePoint direction, double from, double to)
        {
            TileRect a = body.Translate(direction.X * from, direction.L * from);
            TileRect b = body.Translate(direction.X * to, direction.L * to);
            return TileRect.FromBounds(
                Math.Min(a.MinX, b.MinX), Math.Min(a.MinL, b.MinL), Math.Max(a.MaxX, b.MaxX), Math.Max(a.MaxL, b.MaxL));
        }

        private static TileRect Inflate(TileRect rect, double by) =>
            TileRect.FromBounds(rect.MinX - by, rect.MinL - by, rect.MaxX + by, rect.MaxL + by);
    }
}
