using System.Collections.Generic;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>
    /// Corps et toit d'une maison à pignon. Le relief donne à chaque colonne de toit une hauteur constante, celle du
    /// bas de son rampant : des marches d'une tuile, débord compris, dessinées jusqu'à la dernière ligne du vrai toit.
    /// Un volume au vrai faîte ombrerait ces marches. Celui-ci monte aussi haut qu'elles, d'une couche par marche, et
    /// recule jusqu'où elles sont dessinées : son ombre atteint alors la ligne du vrai faîte.
    ///
    /// Elle rejoint le bord de l'ombre du vrai toit à l'angle de chaque marche. Entre deux, il en manque un peu :
    /// limites et maisons dans docs/volumes-ombre.md, « Écarts admis ».
    /// </summary>
    internal static class SteppedGable
    {
        private const double Pixel = 1d / 48;

        /// <summary>Le retrait pousse le volume d'un pixel vers la droite, hors du bord oblique du toit.</summary>
        public const double OutlineMargin = 2d * Pixel;

        /// <summary>
        /// À gauche, le toit dessiné monte d'une ligne par tuile, l'ombre du vrai rampant de deux pour trois. Plus
        /// raide, l'ombre serait trop longue.
        /// </summary>
        private const double WestSlope = 2d / 3;

        /// <summary>
        /// La contremarche penche un peu plus que le rayon (deux pour un). Plus droite, elle ombrerait la marche du
        /// dessous ; exactement parallèle, elle s'ombrerait elle-même au gré des arrondis.
        /// </summary>
        private const double RiserRun = 0.5 + (Pixel / 2d);

        /// <summary>À droite du faîte, là où le toit dessiné repasse sous cette pente.</summary>
        private const double Crossing = 0.2;

        /// <summary>Bord droit de la lame posée sous le débord : le dessin du débord va de 0,3 à 0,48.</summary>
        private const double BladeReach = 0.46;

        /// <param name="mesh">Reçoit une couche sous l'égout, puis une par marche.</param>
        /// <param name="x0">Bord gauche.</param>
        /// <param name="x1">Bord droit.</param>
        /// <param name="foot">Hauteur du pied.</param>
        /// <param name="eaves">Hauteur de l'égout.</param>
        /// <param name="front">Plan de la façade.</param>
        /// <param name="back">Plan du pignon arrière.</param>
        /// <param name="steps">Marches de chaque rampant.</param>
        /// <param name="hasWestSlope">Faux si le bord de la carte coupe le rampant gauche.</param>
        public static void Add(
            ShadowMeshBuilder mesh, double x0, double x1, double foot, double eaves, double front, double back,
            int steps, bool hasWestSlope)
        {
            double drawnBack = back - OutlineMargin;
            AddLayer(
                mesh, front, drawnBack,
                new[] { (x0, foot, 0d), (x1, foot, 0d), (x1, eaves - 1d, 1d), (x0, eaves - 1d, 0d) });
            for (int step = 0; step < steps; step++)
            {
                double top = eaves + step;
                double west = hasWestSlope ? x0 + step : x0;
                double east = x1 - step;

                var profile = new List<(double X, double Y, double Reach)>
                {
                    (west, top - 1d, 0d), (east, top - 1d, 1d), (east - RiserRun, top, 0.5),
                };
                if (step == steps - 1)
                {
                    profile.Add((east - 1d + Crossing, top, 1d - Crossing));
                    profile.Add((east - 1d, top, WestSlope));
                }
                else
                {
                    profile.Add((east - 1d, top, 1d));
                    if (hasWestSlope)
                    {
                        profile.Add((west + (1d / WestSlope), top, 1d));
                    }
                }

                profile.Add((west, top, 0d));
                AddLayer(mesh, front, drawnBack, profile);

                // Derrière le bord dessiné de la marche du dessous, plus rien à ménager : ce coin rend son angle droit
                // à la contremarche.
                double side = east - Pixel;
                mesh.AddPyramid(
                    new[]
                    {
                        (side, top, drawnBack - 0.5 + Pixel), (side, top, drawnBack),
                        (side - 0.5, top, drawnBack + 0.5), (side - 0.5, top, drawnBack + Pixel),
                    },
                    (side, top - 1d, drawnBack + 1d));
            }
        }

        /// <summary>
        /// Ombre de l'égout droit, que les marches laissent trop courte d'une demi-tuile. Un volume sous l'égout
        /// ombrerait la tuile de débord, posée une tuile plus bas. Devant, une lame d'un pixel se tient donc sous cette
        /// tuile, qui la cache. Contre un mur collé au flanc droit, un coin sous l'égout suffit : le débord n'y est
        /// plus dessiné. Ce coin ne descend pas à plus d'une tuile : dessous, il ombrerait encore ce débord.
        /// </summary>
        public static void AddEavesShade(
            ShadowMeshBuilder mesh, BuildingSurvey building, IReadOnlyList<BuildingSurvey> buildings, double x1,
            double eaves, double front, double back)
        {
            double line = front + eaves;
            double lowest = eaves - 1d - (2d * BladeReach);
            double highest = eaves - 1d - Pixel;
            (double Z, double Y) Point(double drop, double y) => (line - drop - y, y);
            mesh.AddAlongX(
                new[]
                {
                    Point(0d, lowest), Point(0d, highest), Point(1d + Pixel - (2d * BladeReach), highest),
                    Point(BladeReach, eaves - (3d * BladeReach)), Point(BladeReach, lowest),
                },
                x1 + BladeReach - Pixel, x1 + BladeReach);

            double side = x1 - Pixel;
            foreach (BuildingSurvey other in buildings)
            {
                double wall = other.FootRow - other.FootLevel;
                if (other == building || other.X0 > x1 || other.X1 < x1 || wall <= front || wall >= back + 1d
                    || other.FootLevel + (other.FacadeHeight ?? 0) <= eaves - 1d)
                {
                    continue;
                }

                mesh.AddPyramid(
                    new[]
                    {
                        (side, eaves, wall - 1d), (side, eaves, wall),
                        (side - 0.5, eaves, wall), (side - 0.5, eaves, wall - 1d),
                    },
                    (side, eaves - 1d, wall));
            }
        }

        /// <summary>
        /// Le fond du toit pénètre-t-il dans un autre bâtiment ? Il finit alors sur une noue, bien avant son pignon
        /// arrière, et des marches prolongées ombreraient l'autre toit.
        /// </summary>
        public static bool EndsInAnotherBuilding(
            BuildingSurvey building, double back, IReadOnlyList<BuildingSurvey> buildings)
        {
            foreach (BuildingSurvey other in buildings)
            {
                double front = other.FootRow - other.FootLevel;
                double depth = other.Roof == RoofKind.EastWestRidge ? other.RoofRows : other.Depth ?? 1;
                if (other != building && other.X0 <= building.X1 && other.X1 >= building.X0
                    && front < back && back < front + depth)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Profil convexe, de la façade au fond, repoussé à chaque sommet de « Reach ».</summary>
        private static void AddLayer(
            ShadowMeshBuilder mesh, double front, double back,
            IReadOnlyList<(double X, double Y, double Reach)> profile)
        {
            var near = new (double X, double Y, double Z)[profile.Count];
            var far = new (double X, double Y, double Z)[profile.Count];
            for (int i = 0; i < near.Length; i++)
            {
                near[i] = (profile[i].X, profile[i].Y, front);
                far[i] = (profile[i].X, profile[i].Y, back + profile[i].Reach);
            }

            mesh.AddLoft(near, far);
        }
    }
}
