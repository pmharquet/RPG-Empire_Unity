using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Shadows;

namespace RpgEmpire.Tests.EditMode.Shadows
{
    /// <summary>
    /// Lancer de rayons vers la source, contre les triangles. Tous les rayons de direction (k ; −1 ; 1) gardent
    /// u = x + k·y et v = y + z : on range les triangles par case (u, v), puis chaque rayon devient un test de point
    /// dans un triangle, la hauteur touchée étant interpolée. k = 0,5 donne le soleil, k = 0 la caméra.
    /// </summary>
    internal sealed class ObliqueRayCaster
    {
        private const double Epsilon = 1e-9;

        private readonly double _k;
        private readonly Dictionary<(int U, int V), List<int>> _bins = new Dictionary<(int U, int V), List<int>>();
        private readonly List<(double U, double V, double Y)> _points = new List<(double U, double V, double Y)>();

        private ObliqueRayCaster(double k, IEnumerable<ShadowBlock> blocks)
        {
            _k = k;
            foreach (ShadowBlock block in blocks)
            {
                foreach (int index in block.Mesh.Triangles)
                {
                    ShadowVertex vertex = block.Mesh.Vertices[index];
                    _points.Add((vertex.X + (k * vertex.Y), (double)vertex.Y + vertex.Z, vertex.Y));
                }
            }

            for (int i = 0; i < _points.Count; i += 3)
            {
                (double u0, double u1) = Range(_points[i].U, _points[i + 1].U, _points[i + 2].U);
                (double v0, double v1) = Range(_points[i].V, _points[i + 1].V, _points[i + 2].V);
                for (int v = (int)Math.Floor(v0); v <= (int)Math.Floor(v1); v++)
                {
                    for (int u = (int)Math.Floor(u0); u <= (int)Math.Floor(u1); u++)
                    {
                        if (!_bins.TryGetValue((u, v), out List<int>? bin))
                        {
                            bin = new List<int>();
                            _bins.Add((u, v), bin);
                        }

                        bin.Add(i);
                    }
                }
            }
        }

        public static ObliqueRayCaster TowardsSun(IEnumerable<ShadowBlock> blocks) =>
            new ObliqueRayCaster(SunGeometry.DirectionX, blocks);

        public static ObliqueRayCaster TowardsCamera(IEnumerable<ShadowBlock> blocks) =>
            new ObliqueRayCaster(0d, blocks);

        public bool IsBlocked(double x, double y, double z) => TopAlongRay(x, y, z) > y + 1e-6;

        /// <summary>Hauteur la plus grande touchée sur le rayon qui passe par ce point, ou moins l'infini.</summary>
        public double TopAlongRay(double x, double y, double z)
        {
            double u = x + (_k * y);
            double v = y + z;
            double best = double.NegativeInfinity;
            if (!_bins.TryGetValue(((int)Math.Floor(u), (int)Math.Floor(v)), out List<int>? bin))
            {
                return best;
            }

            foreach (int i in bin)
            {
                (double U, double V, double Y) a = _points[i], b = _points[i + 1], c = _points[i + 2];
                double area = ((b.U - a.U) * (c.V - a.V)) - ((c.U - a.U) * (b.V - a.V));
                if (Math.Abs(area) < Epsilon)
                {
                    continue;
                }

                double wb = (((u - a.U) * (c.V - a.V)) - ((c.U - a.U) * (v - a.V))) / area;
                double wc = (((b.U - a.U) * (v - a.V)) - ((u - a.U) * (b.V - a.V))) / area;
                if (wb >= -Epsilon && wc >= -Epsilon && wb + wc <= 1d + Epsilon)
                {
                    best = Math.Max(best, a.Y + (wb * (b.Y - a.Y)) + (wc * (c.Y - a.Y)));
                }
            }

            return best;
        }

        private static (double Low, double High) Range(double a, double b, double c) =>
            (Math.Min(a, Math.Min(b, c)), Math.Max(a, Math.Max(b, c)));
    }
}
