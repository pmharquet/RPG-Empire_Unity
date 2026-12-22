using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Domain.Shadows;
using RpgEmpire.Tests.EditMode.Relief;

namespace RpgEmpire.Tests.EditMode.Shadows
{
    /// <summary>
    /// Carte entière : aucun volume ne passe devant une surface visible. Il dépasserait du dessin, et ombrerait cette
    /// surface ou sa voisine sans raison visible. Le relief est le maillage réel, les volumes ceux du fichier livré.
    ///
    /// Un point isolé par tuile est admis. Le contour d'un volume est un polygone, celui du dessin suit les pixels : au
    /// bord d'un toit ou d'un cône, l'un dépasse l'autre de moins d'un huitième de tuile, ce qui ne se voit pas.
    /// </summary>
    public sealed class VisibleSurfaceTests
    {
        /// <summary>Un point tous les 8 pixels.</summary>
        private const int PointsPerSide = 6;

        /// <summary>Écart de hauteur toléré, très inférieur au retrait des volumes.</summary>
        private const double Tolerance = 0.001;

        /// <summary>Points admis par tuile.</summary>
        private const int IsolatedPoints = 1;

        /// <summary>Alpha à partir duquel un texel cache ce qu'il recouvre.</summary>
        private const int Covering = 128;

        [Test]
        public void VisibleSurfaces_AreNeverBehindAVolume()
        {
            if (!GameMap.IsAvailable)
            {
                Assert.Ignore("Data/tiles ou Data/relief absent.");
            }

            using var file = new StreamReader(SurveyReader.VolumesPath);
            string[] tiles = FindBuried(GameMap.Instance, ShadowVolumeText.Read(file))
                .GroupBy(buried => (buried.Point.Column, buried.Point.Line, buried.Point.Kind))
                .Where(cell => cell.Count() > IsolatedPoints)
                .Select(cell => string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} en ({1}, {2}) : hauteur {3:0.##}, volume jusqu'à {4:0.##}, {5} points sur {6}",
                    cell.Key.Kind, cell.Key.Column, cell.Key.Line, cell.Min(buried => buried.Point.Height),
                    cell.Max(buried => buried.VolumeTop), cell.Count(), PointsPerSide * PointsPerSide))
                .ToArray();

            Assert.That(tiles, Is.Empty, $"{tiles.Length} tuiles\n{string.Join("\n", tiles)}");
        }

        internal static IEnumerable<(VisiblePoint Point, double VolumeTop)> FindBuried(
            GameMap map, IReadOnlyList<ShadowBlock> blocks)
        {
            ObliqueRayCaster camera = ObliqueRayCaster.TowardsCamera(blocks);
            foreach (VisiblePoint point in VisiblePoints(map))
            {
                double top = camera.TopAlongRay(point.X, point.Height, point.Z);
                if (top > point.Height + Tolerance)
                {
                    yield return (point, top);
                }
            }
        }

        /// <summary>Ce que la caméra voit, tuile par tuile, en <see cref="PointsPerSide"/> points de côté.</summary>
        internal static IEnumerable<VisiblePoint> VisiblePoints(GameMap map)
        {
            IEnumerable<IGrouping<(int X, int Line), Quad>> cells = map.Blocks
                .SelectMany(block => block.Parts)
                .SelectMany(part => Enumerable.Range(0, part.Tiles.Count).Select(index => new Quad(part, index)))
                .GroupBy(quad => (quad.X, quad.Line));
            foreach (IGrouping<(int X, int Line), Quad> cell in cells)
            {
                Quad[] fromTheTop = cell.OrderByDescending(quad => quad.Level).ToArray();
                for (int i = 0; i < PointsPerSide * PointsPerSide; i++)
                {
                    // Décalés du milieu des intervalles : aucun ne tombe sur l'arête d'un volume.
                    double u = ((i % PointsPerSide) + 0.513) / PointsPerSide;
                    double v = ((i / PointsPerSide) + 0.507) / PointsPerSide;
                    Quad? visible = fromTheTop.FirstOrDefault(quad => quad.AlphaAt(map, u, v) >= Covering);
                    if (visible != null)
                    {
                        (double x, double y, double z) = visible.PointAt(u, v);
                        yield return new VisiblePoint(cell.Key.X, cell.Key.Line, visible.Kind, x, y, z);
                    }
                }
            }
        }

        internal sealed class VisiblePoint
        {
            public VisiblePoint(int column, int line, TileKind kind, double x, double height, double z)
            {
                Column = column;
                Line = line;
                Kind = kind;
                X = x;
                Height = height;
                Z = z;
            }

            public int Column { get; }

            public int Line { get; }

            public TileKind Kind { get; }

            public double X { get; }

            public double Height { get; }

            public double Z { get; }
        }

        /// <summary>Tuile du maillage : quatre sommets, bas gauche, haut gauche, haut droit, bas droit.</summary>
        private sealed class Quad
        {
            private readonly ReliefMeshPart _part;
            private readonly int _index;

            public Quad(ReliefMeshPart part, int index)
            {
                _part = part;
                _index = index;
                Point3 corner = part.Positions[4 * index];
                X = (int)Math.Round(corner.X);
                Line = (int)Math.Round(corner.Y + corner.Z);
                Level = part.DepthOffsets[4 * index] + corner.Y;
            }

            public int X { get; }

            public int Line { get; }

            /// <summary>Croît avec le calque.</summary>
            public float Level { get; }

            public TileKind Kind => _part.Tiles[_index].Kind;

            public (double X, double Y, double Z) PointAt(double u, double v) => (
                Blend(corner => _part.Positions[corner].X, u, v),
                Blend(corner => _part.Positions[corner].Y, u, v),
                Blend(corner => _part.Positions[corner].Z, u, v));

            public int AlphaAt(GameMap map, double u, double v)
            {
                double column = Blend(corner => _part.TilePositions[corner].X, u, v) * Pixels.TileSize;
                double row = (1d - Blend(corner => _part.TilePositions[corner].Y, u, v)) * Pixels.TileSize;
                return Pixels.Alpha(map.Texel(_part.Tiles[_index], 0, (int)column, (int)row));
            }

            /// <summary>Interpole comme les deux triangles du maillage.</summary>
            private double Blend(Func<int, double> corner, double u, double v)
            {
                int first = 4 * _index;
                double bottomLeft = corner(first);
                double topRight = corner(first + 2);
                return v >= u
                    ? bottomLeft + (v * (corner(first + 1) - bottomLeft)) + (u * (topRight - corner(first + 1)))
                    : bottomLeft + (u * (corner(first + 3) - bottomLeft)) + (v * (topRight - corner(first + 3)));
            }
        }
    }
}
