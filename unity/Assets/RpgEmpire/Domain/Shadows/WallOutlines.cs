using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>
    /// Emprises des remparts obliques et du mausolée, que constructions.json ne donne que par leur boîte : une boîte
    /// dépasserait du dessin et ombrerait la façade. Points (x, y) du dessus à l'écran, relevés sur la carte ;
    /// polygones convexes. Les tronçons droits voisins sont recoupés au raccord.
    /// </summary>
    internal static class WallOutlines
    {
        /// <summary>Partie pleine de la dernière ligne : au-dessus, on voit le sol entre les merlons.</summary>
        private const double NorthParapet = 0.33;

        private static readonly Dictionary<string, WallOutline> Outlines =
            new Dictionary<string, WallOutline>(StringComparer.Ordinal)
            {
                ["rempart-oblique-nord"] = new WallOutline(
                    2, P((27, 72), (30, 69), (32, 69), (32, 69.33), (28, 73.33), (27, 73.33))),
                ["rempart-ouest"] = new WallOutline(2, P((30, 55.33), (32, 55.33), (32, 69), (30, 69))),
                ["rempart-oblique-ouest"] = new WallOutline(
                    2, P((30, 55), (33, 52), (34, 52), (34, 53.33), (31.33, 56), (30, 56))),
                ["rempart-nord"] = new WallOutline(2, P((34, 52), (60, 52), (60, 53.33), (34, 53.33))),

                // Du bord sud de la carte à la porte sud. Les coins coupés vont avec le tronçon qu'ils prolongent.
                ["rempart-sud-ouest"] = new WallOutline(
                    2, P((29, 0), (31, 0), (31, 10.33), (30, 10.33), (29, 9.33))),
                ["rempart-sud-ouest-coude"] = new WallOutline(
                    2,
                    P((31, 9), (36, 9), (36, 10.33), (31, 10.33)),
                    P((35, 10), (36, 10), (36, 11.33), (35, 10.33))),
                ["rempart-sud-interieur"] = new WallOutline(
                    2,
                    P((36, 9), (38, 11), (38, 12), (36, 12)),
                    P((36, 12), (38, 12), (38, 18), (36, 18))),
                ["rempart-oblique-sud"] = new WallOutline(
                    2,
                    P((38, 18), (40, 20), (40, 21.33), (39, 21.33), (36, 18.33), (36, 18)),
                    P((40, 20), (43, 20), (43, 21.33), (40, 21.33)),
                    P((43, 20), (45, 22), (45, 23.33), (44, 23.33), (42, 21.33))),

                // Porte ouverte en 51 et 52 : seul son dessus, à partir de 2, projette.
                ["rempart-sud"] = new WallOutline(
                    3,
                    P((45, 23), (51, 23), (51, 24.33), (45, 24.33)),
                    P((53, 23), (60, 23), (60, 24.33), (53, 24.33)),
                    new WallPiece(2, (51, 23), (53, 23), (53, 24.33), (51, 24.33))),
            };

        /// <summary>Terrasse octogonale du mausolée, plus étroite que son mur. Ses cornes ne projettent rien.</summary>
        private static readonly (double X, double Row)[] Mausoleum =
        {
            (19.34, 113), (21.64, 113), (21.64, 113.72), (20.96, 114.38), (20, 114.38), (19.34, 113.72),
        };

        /// <summary>Contour d'une terrasse crénelée ; nul si c'est un rectangle.</summary>
        public static IReadOnlyList<(double X, double Row)>? TerraceOf(string buildingId) =>
            buildingId == "mausolee" ? Mausoleum : null;

        /// <summary>
        /// Cases coupées en biais au pied d'un bâtiment, et si leur côté vide est à l'est. Le pied du bloc est du
        /// château passe de L60 à L59 dans sa première colonne, et de L58 à L59 dans la dernière.
        /// </summary>
        public static IEnumerable<(int X, int Z, bool OpenOnEast)> CutCornersOf(BuildingSurvey building)
        {
            if (building.Id == "chateau-bloc-est")
            {
                int front = building.FootRow - building.FootLevel;
                yield return (building.X0, front + 1, false);
                yield return (building.X1, front, true);
            }
        }

        public static WallOutline Resolve(WallSurvey wall)
        {
            if (Outlines.TryGetValue(wall.Id, out WallOutline? outline))
            {
                return outline;
            }

            return new WallOutline(wall.Height, P(
                (wall.X0, wall.Row0), (wall.X1 + 1, wall.Row0),
                (wall.X1 + 1, wall.Row1 + NorthParapet), (wall.X0, wall.Row1 + NorthParapet)));
        }

        private static WallPiece P(params (double X, double Row)[] points) => new WallPiece(0, points);
    }

    internal sealed class WallOutline
    {
        public WallOutline(int height, params WallPiece[] pieces)
        {
            Height = height;
            Pieces = pieces;
        }

        public int Height { get; }

        public IReadOnlyList<WallPiece> Pieces { get; }
    }

    internal sealed class WallPiece
    {
        public WallPiece(int bottom, params (double X, double Row)[] points)
        {
            Bottom = bottom;
            Points = points;
        }

        /// <summary>
        /// Bas du tronçon, au-dessus du pied du rempart. Jamais plus bas : le canal passe sous le rempart nord, et son
        /// eau se dessine jusque sous la façade.
        /// </summary>
        public int Bottom { get; }

        public IReadOnlyList<(double X, double Row)> Points { get; }
    }
}
