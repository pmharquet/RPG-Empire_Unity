using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>Assemble des volumes fermés et convexes, tous translatés du même retrait le long du rayon.</summary>
    internal sealed class ShadowMeshBuilder
    {
        private readonly List<ShadowVertex> _vertices = new List<ShadowVertex>();
        private readonly List<int> _triangles = new List<int>();
        private readonly double _setback;

        public ShadowMeshBuilder(double setback)
        {
            _setback = setback;
        }

        public ShadowMesh Build() => new ShadowMesh(_vertices.ToArray(), _triangles.ToArray());

        public void AddBox(double x0, double x1, double y0, double y1, double z0, double z1)
        {
            if (!(x1 > x0 && y1 > y0 && z1 > z0))
            {
                throw new ArgumentException($"Boîte vide : {x0}..{x1}, {y0}..{y1}, {z0}..{z1}.");
            }

            AddLoft(
                new[] { (x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0) },
                new[] { (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1) });
        }

        /// <summary>Profil convexe (z, y) étiré selon X.</summary>
        public void AddAlongX(IReadOnlyList<(double Z, double Y)> profile, double x0, double x1)
        {
            var near = new (double, double, double)[profile.Count];
            var far = new (double, double, double)[profile.Count];
            for (int i = 0; i < profile.Count; i++)
            {
                near[i] = (x0, profile[i].Y, profile[i].Z);
                far[i] = (x1, profile[i].Y, profile[i].Z);
            }

            AddLoft(near, far);
        }

        /// <summary>Emprise convexe (x, z) élevée de y0 à y1.</summary>
        public void AddUpright(IReadOnlyList<(double X, double Z)> footprint, double y0, double y1)
        {
            var bottom = new (double, double, double)[footprint.Count];
            var top = new (double, double, double)[footprint.Count];
            for (int i = 0; i < footprint.Count; i++)
            {
                bottom[i] = (footprint[i].X, y0, footprint[i].Z);
                top[i] = (footprint[i].X, y1, footprint[i].Z);
            }

            AddLoft(bottom, top);
        }

        /// <summary>Relie deux polygones convexes de même nombre de sommets, et ferme les deux bouts.</summary>
        public void AddLoft(
            IReadOnlyList<(double X, double Y, double Z)> near, IReadOnlyList<(double X, double Y, double Z)> far)
        {
            int n = near.Count;
            int first = _triangles.Count;
            int start = AddVertices(near);
            AddVertices(far);
            for (int i = 1; i < n - 1; i++)
            {
                AddTriangle(start, start + i, start + i + 1);
                AddTriangle(start + n, start + n + i + 1, start + n + i);
            }

            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                AddTriangle(start + i, start + n + i, start + n + next);
                AddTriangle(start + i, start + n + next, start + next);
            }

            FaceOutwards(first);
        }

        public void AddPyramid(
            IReadOnlyList<(double X, double Y, double Z)> footprint, (double X, double Y, double Z) apex)
        {
            int n = footprint.Count;
            int first = _triangles.Count;
            int start = AddVertices(footprint);
            AddVertices(new[] { apex });
            for (int i = 1; i < n - 1; i++)
            {
                AddTriangle(start, start + i, start + i + 1);
            }

            for (int i = 0; i < n; i++)
            {
                AddTriangle(start + i, start + n, start + ((i + 1) % n));
            }

            FaceOutwards(first);
        }

        private int AddVertices(IReadOnlyList<(double X, double Y, double Z)> points)
        {
            int start = _vertices.Count;
            foreach ((double x, double y, double z) in points)
            {
                _vertices.Add(new ShadowVertex(
                    (float)(x + (_setback * SunGeometry.DirectionX)),
                    (float)(y + (_setback * SunGeometry.DirectionY)),
                    (float)(z + (_setback * SunGeometry.DirectionZ))));
            }

            return start;
        }

        private void AddTriangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        /// <summary>Retourne le volume si ses faces regardent vers l'intérieur : le sens reçu est libre.</summary>
        private void FaceOutwards(int first)
        {
            double volume = 0d;
            ShadowVertex origin = _vertices[_triangles[first]];
            for (int i = first; i < _triangles.Count; i += 3)
            {
                volume += Determinant(
                    origin, _vertices[_triangles[i]], _vertices[_triangles[i + 1]], _vertices[_triangles[i + 2]]);
            }

            if (volume >= 0d)
            {
                return;
            }

            for (int i = first; i < _triangles.Count; i += 3)
            {
                (_triangles[i + 1], _triangles[i + 2]) = (_triangles[i + 2], _triangles[i + 1]);
            }
        }

        private static double Determinant(ShadowVertex origin, ShadowVertex a, ShadowVertex b, ShadowVertex c)
        {
            double ax = a.X - origin.X, ay = a.Y - origin.Y, az = a.Z - origin.Z;
            double bx = b.X - origin.X, by = b.Y - origin.Y, bz = b.Z - origin.Z;
            double cx = c.X - origin.X, cy = c.Y - origin.Y, cz = c.Z - origin.Z;
            return (ax * ((by * cz) - (bz * cy))) + (ay * ((bz * cx) - (bx * cz))) + (az * ((bx * cy) - (by * cx)));
        }
    }
}
