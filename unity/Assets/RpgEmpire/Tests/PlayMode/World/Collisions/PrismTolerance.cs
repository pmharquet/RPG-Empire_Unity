using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.PlayMode.World.Collisions
{
    /// <summary>
    /// Ce que PhysX simplifie sur un prisme, et sur lui seul. Les seuils viennent du code public de PhysX 4.1
    /// (QuickHullConvexHullLib et GuGJKSimplex). Ils n'ont pas été lus dans la version d'Unity.
    /// </summary>
    public static class PrismTolerance
    {
        /// <summary>
        /// Quatre points de contact coplanaires à moins de cette distance comptent pour un triangle : l'arrêt vient trop
        /// tôt, d'autant au plus.
        /// </summary>
        public const double Flatness = 0.0001;

        private const double PlaneTolerance = 0.0007;

        private const double Precision = 1e-7;

        /// <summary>
        /// Épaisseur que PhysX peut retirer au contour, en tuiles : 1,5 T, avec
        /// T = 0,0007 × max(1, (largeur + profondeur + hauteur) / 2).
        /// Il abandonne un sommet à moins de T de l'enveloppe. Il fusionne ensuite deux faces presque alignées, si aucun
        /// sommet n'est à plus de T de leur plan moyen. Ce plan passe au tiers de l'écart e du sommet perdu :
        /// e - e / 3 ≤ T, donc e ≤ 1,5 T.
        /// Nulle si chaque sommet est à plus de 1,5 T de la corde de ses voisins : PhysX les garde alors tous.
        /// </summary>
        public static double TrimOf(ConvexPolygonShape prism)
        {
            double halfSizes = (prism.Bounds.Width + prism.Bounds.Depth + ObstacleVolumes.Height) / 2;
            double trim = 1.5 * PlaneTolerance * Math.Max(1, halfSizes);
            IReadOnlyList<TilePoint> outline = prism.Vertices;
            int count = outline.Count;
            return Enumerable.Range(0, count).All(
                i => DistanceTo(outline[(i + count - 1) % count], outline[(i + 1) % count], outline[i]) > trim) ? 0 : trim;
        }

        /// <summary>
        /// Part du rognage admis qui explique que la physique ait traversé cette surface de l'obstacle. Infinie si PhysX
        /// n'en retire rien.
        /// </summary>
        public static double ShareOf(CollisionShape shape, TileRect crossed)
        {
            double trim = shape is ConvexPolygonShape outline ? TrimOf(outline) : 0;
            return trim > 0 && shape is ConvexPolygonShape prism ? DepthOf(prism, crossed) / trim : double.PositiveInfinity;
        }

        /// <summary>Épaisseur à retirer au contour pour que le rectangle ne touche plus le prisme.</summary>
        private static double DepthOf(ConvexPolygonShape prism, TileRect rect)
        {
            var corners = new[]
            {
                new TilePoint(rect.MinX, rect.MinL), new TilePoint(rect.MaxX, rect.MinL),
                new TilePoint(rect.MaxX, rect.MaxL), new TilePoint(rect.MinX, rect.MaxL),
            };
            double touching = 0;
            double clear = Math.Min(prism.Bounds.Width, prism.Bounds.Depth) / 2;
            while (clear - touching > Precision)
            {
                double middle = (touching + clear) / 2;
                if (ClipTo(prism, middle, corners).Count > 0)
                {
                    touching = middle;
                }
                else
                {
                    clear = middle;
                }
            }

            return clear;
        }

        /// <summary>Partie d'un contour convexe située dans le prisme, à plus de <paramref name="trim"/> de ses côtés.</summary>
        public static IReadOnlyList<TilePoint> ClipTo(ConvexPolygonShape prism, double trim, IReadOnlyList<TilePoint> outline)
        {
            for (int side = 0; side < prism.Vertices.Count && outline.Count > 0; side++)
            {
                TilePoint a = prism.Vertices[side];
                TilePoint b = prism.Vertices[(side + 1) % prism.Vertices.Count];
                var kept = new List<TilePoint>(outline.Count + 1);
                for (int i = 0; i < outline.Count; i++)
                {
                    TilePoint from = outline[i];
                    TilePoint to = outline[(i + 1) % outline.Count];
                    double fromOutside = DistanceTo(a, b, from) + trim;
                    double toOutside = DistanceTo(a, b, to) + trim;
                    if (fromOutside <= 0)
                    {
                        kept.Add(from);
                    }

                    if (fromOutside * toOutside < 0)
                    {
                        double part = fromOutside / (fromOutside - toOutside);
                        kept.Add(new TilePoint(from.X + ((to.X - from.X) * part), from.L + ((to.L - from.L) * part)));
                    }
                }

                outline = kept;
            }

            return outline;
        }

        /// <summary>Distance d'un point à la droite d'un côté, positive hors du contour, tourné en sens trigonométrique.</summary>
        private static double DistanceTo(TilePoint a, TilePoint b, TilePoint point)
        {
            double x = b.X - a.X;
            double l = b.L - a.L;
            return (((point.X - a.X) * l) - ((point.L - a.L) * x)) / Math.Sqrt((x * x) + (l * l));
        }
    }
}
