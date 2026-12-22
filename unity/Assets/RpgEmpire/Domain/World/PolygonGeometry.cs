using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.World
{
    public static class PolygonGeometry
    {
        /// <summary>Double de la surface signée du triangle abc : positif si l'on tourne à gauche en b.</summary>
        internal static double Cross(TilePoint a, TilePoint b, TilePoint c) =>
            (b.X - a.X) * (c.L - a.L) - (b.L - a.L) * (c.X - a.X);

        /// <summary>Surface, positive si le contour est en sens trigonométrique.</summary>
        public static double SignedArea(IReadOnlyList<TilePoint> vertices)
        {
            double sum = 0;
            for (int i = 1; i + 1 < vertices.Count; i++)
            {
                sum += Cross(vertices[0], vertices[i], vertices[i + 1]);
            }

            return sum / 2;
        }

        /// <summary>
        /// Règle pair-impair, valable pour les contours concaves, refermés explicitement ou parcourus en
        /// aller-retour. Deux polygones mitoyens ne revendiquent jamais tous deux un point de leur frontière.
        /// </summary>
        public static bool Contains(IReadOnlyList<TilePoint> vertices, TilePoint point)
        {
            bool inside = false;
            for (int i = 0, j = vertices.Count - 1; i < vertices.Count; j = i++)
            {
                TilePoint a = vertices[i];
                TilePoint b = vertices[j];
                if (a.L > point.L != b.L > point.L &&
                    point.X < (b.X - a.X) * (point.L - a.L) / (b.L - a.L) + a.X)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        /// <summary>
        /// Découpe un polygone simple, concave ou non, en polygones convexes disjoints de même surface totale.
        /// </summary>
        /// <returns>Faux si le contour n'a pas de surface ou se croise.</returns>
        public static bool TryDecompose(IReadOnlyList<TilePoint> vertices, out IReadOnlyList<ConvexPolygonShape> parts)
        {
            parts = Array.Empty<ConvexPolygonShape>();
            TilePoint[] outline = Normalize(vertices);
            if (outline.Length < 3 || !IsSimple(outline))
            {
                return false;
            }

            var pieces = new List<TilePoint[]>();
            if (IsConvex(outline))
            {
                pieces.Add(outline);
            }
            else if (!TryTriangulate(outline, pieces))
            {
                return false;
            }

            MergeConvexPieces(pieces);
            parts = pieces.ConvertAll(piece => new ConvexPolygonShape(piece));
            return true;
        }

        /// <summary>Contour en sens trigonométrique, sans point répété ni aligné. Vide si la surface est nulle.</summary>
        internal static TilePoint[] Normalize(IReadOnlyList<TilePoint> vertices)
        {
            var points = new List<TilePoint>(vertices);
            int redundant;
            do
            {
                redundant = points.Count < 3 ? -1 : FindRedundant(points);
                if (redundant >= 0)
                {
                    points.RemoveAt(redundant);
                }
            }
            while (redundant >= 0);

            double area = points.Count < 3 ? 0 : SignedArea(points);
            if (!(Math.Abs(area) > TileRect.Epsilon))
            {
                return Array.Empty<TilePoint>();
            }

            if (area < 0)
            {
                points.Reverse();
            }

            return points.ToArray();
        }

        internal static bool IsConvex(IReadOnlyList<TilePoint> outline)
        {
            for (int i = 0; i < outline.Count; i++)
            {
                if (Cross(outline[i], outline[(i + 1) % outline.Count], outline[(i + 2) % outline.Count]) < 0)
                {
                    return false;
                }
            }

            return IsSimple(outline);
        }

        internal static TileRect BoundsOf(IReadOnlyList<TilePoint> vertices)
        {
            if (vertices.Count == 0)
            {
                throw new ArgumentException("Polygone sans surface.", nameof(vertices));
            }

            double minX = double.PositiveInfinity, minL = double.PositiveInfinity;
            double maxX = double.NegativeInfinity, maxL = double.NegativeInfinity;
            foreach (TilePoint vertex in vertices)
            {
                minX = Math.Min(minX, vertex.X);
                minL = Math.Min(minL, vertex.L);
                maxX = Math.Max(maxX, vertex.X);
                maxL = Math.Max(maxL, vertex.L);
            }

            return TileRect.FromBounds(minX, minL, maxX, maxL);
        }

        private static int FindRedundant(List<TilePoint> points)
        {
            for (int i = 0; i < points.Count; i++)
            {
                TilePoint previous = points[(i + points.Count - 1) % points.Count];
                TilePoint next = points[(i + 1) % points.Count];
                double length = previous.DistanceTo(points[i]);
                if (length <= TileRect.Epsilon || Math.Abs(Cross(previous, points[i], next)) <= TileRect.Epsilon * length)
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool IsSimple(IReadOnlyList<TilePoint> outline)
        {
            int count = outline.Count;
            for (int i = 0; i < count; i++)
            {
                for (int j = i + 2; j < count; j++)
                {
                    bool adjacent = i == 0 && j == count - 1;
                    if (!adjacent && SegmentsTouch(outline[i], outline[i + 1], outline[j], outline[(j + 1) % count]))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool SegmentsTouch(TilePoint a, TilePoint b, TilePoint c, TilePoint d)
        {
            if (Math.Max(a.X, b.X) < Math.Min(c.X, d.X) || Math.Max(c.X, d.X) < Math.Min(a.X, b.X) ||
                Math.Max(a.L, b.L) < Math.Min(c.L, d.L) || Math.Max(c.L, d.L) < Math.Min(a.L, b.L))
            {
                return false;
            }

            return Math.Sign(Cross(a, b, c)) * Math.Sign(Cross(a, b, d)) <= 0 &&
                   Math.Sign(Cross(c, d, a)) * Math.Sign(Cross(c, d, b)) <= 0;
        }

        /// <summary>Découpe par oreilles.</summary>
        private static bool TryTriangulate(TilePoint[] outline, List<TilePoint[]> triangles)
        {
            var remaining = new List<TilePoint>(outline);
            while (remaining.Count > 3)
            {
                int ear = FindEar(remaining);
                if (ear < 0)
                {
                    return false;
                }

                int count = remaining.Count;
                AddTriangle(remaining[(ear + count - 1) % count], remaining[ear], remaining[(ear + 1) % count], triangles);
                remaining.RemoveAt(ear);
            }

            AddTriangle(remaining[0], remaining[1], remaining[2], triangles);
            return true;
        }

        private static void AddTriangle(TilePoint a, TilePoint b, TilePoint c, List<TilePoint[]> triangles)
        {
            // Couper une oreille peut aligner les points restants : ce triangle plat ne couvre rien.
            if (Cross(a, b, c) > TileRect.Epsilon)
            {
                triangles.Add(new[] { a, b, c });
            }
        }

        private static int FindEar(List<TilePoint> outline)
        {
            int count = outline.Count;
            for (int i = 0; i < count; i++)
            {
                TilePoint a = outline[(i + count - 1) % count];
                TilePoint b = outline[i];
                TilePoint c = outline[(i + 1) % count];
                if (Cross(a, b, c) < 0)
                {
                    continue;
                }

                bool empty = true;
                for (int j = 0; j < count && empty; j++)
                {
                    TilePoint p = outline[j];
                    empty = p.Equals(a) || p.Equals(b) || p.Equals(c) ||
                            Cross(a, b, p) < 0 || Cross(b, c, p) < 0 || Cross(c, a, p) < 0;
                }

                if (empty)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Hertel-Mehlhorn : supprime les diagonales dont le retrait laisse un morceau convexe.</summary>
        private static void MergeConvexPieces(List<TilePoint[]> pieces)
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                for (int j = i + 1; j < pieces.Count; j++)
                {
                    if (TryJoin(pieces[i], pieces[j], out TilePoint[] joined))
                    {
                        pieces[i] = joined;
                        pieces.RemoveAt(j);
                        j = i;
                    }
                }
            }
        }

        private static bool TryJoin(TilePoint[] first, TilePoint[] second, out TilePoint[] joined)
        {
            for (int i = 0; i < first.Length; i++)
            {
                for (int j = 0; j < second.Length; j++)
                {
                    if (!first[i].Equals(second[(j + 1) % second.Length]) ||
                        !first[(i + 1) % first.Length].Equals(second[j]))
                    {
                        continue;
                    }

                    var points = new List<TilePoint>(first.Length + second.Length - 2);
                    for (int k = 1; k <= first.Length; k++)
                    {
                        points.Add(first[(i + k) % first.Length]);
                    }

                    for (int k = 2; k < second.Length; k++)
                    {
                        points.Add(second[(j + k) % second.Length]);
                    }

                    joined = Normalize(points);
                    return joined.Length >= 3 && IsConvex(joined);
                }
            }

            joined = Array.Empty<TilePoint>();
            return false;
        }
    }
}
