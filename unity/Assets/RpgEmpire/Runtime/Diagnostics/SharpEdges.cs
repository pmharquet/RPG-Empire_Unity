using System.Collections.Generic;
using UnityEngine;

namespace RpgEmpire.Runtime.Diagnostics
{
    /// <summary>
    /// Bords et plis d'un maillage, sans les traits qui découpent une face plane en triangles. Les sommets posés au
    /// même endroit n'en font qu'un, et une face à deux côtés compte comme une seule.
    /// </summary>
    public static class SharpEdges
    {
        private const float WeldsPerTile = 1024f;
        private const float FlatCosine = -0.9999f;

        /// <returns>Deux points par arête.</returns>
        public static Vector3[] Find(IReadOnlyList<Vector3> positions, IReadOnlyList<int> triangles)
        {
            var corners = new Dictionary<Vector3Int, int>();
            var welded = new int[positions.Count];
            for (int i = 0; i < welded.Length; i++)
            {
                Vector3Int place = Vector3Int.RoundToInt(positions[i] * WeldsPerTile);
                if (!corners.TryGetValue(place, out welded[i]))
                {
                    welded[i] = i;
                    corners.Add(place, i);
                }
            }

            // Pour chaque arête, le côté où s'étend chacune de ses faces.
            var sides = new Dictionary<(int, int), List<Vector3>>();
            for (int i = 0; i < triangles.Count; i += 3)
            {
                int a = welded[triangles[i]];
                int b = welded[triangles[i + 1]];
                int c = welded[triangles[i + 2]];
                AddSide(a, b, c);
                AddSide(b, c, a);
                AddSide(c, a, b);
            }

            var edges = new List<Vector3>();
            foreach (KeyValuePair<(int From, int To), List<Vector3>> edge in sides)
            {
                if (IsSharp(edge.Value))
                {
                    edges.Add(positions[edge.Key.From]);
                    edges.Add(positions[edge.Key.To]);
                }
            }

            return edges.ToArray();

            void AddSide(int from, int to, int opposite)
            {
                Vector3 along = positions[to] - positions[from];
                Vector3 across = positions[opposite] - positions[from];
                Vector3 side = Vector3.ProjectOnPlane(across, along).normalized;
                if (side == Vector3.zero || along == Vector3.zero)
                {
                    return;
                }

                (int, int) key = from < to ? (from, to) : (to, from);
                if (!sides.TryGetValue(key, out List<Vector3> known))
                {
                    known = new List<Vector3>(2);
                    sides.Add(key, known);
                }

                known.Add(side);
            }
        }

        /// <summary>Faux si chaque face se prolonge à plat de l'autre côté de l'arête.</summary>
        private static bool IsSharp(List<Vector3> sides)
        {
            foreach (Vector3 side in sides)
            {
                if (!sides.Exists(other => Vector3.Dot(side, other) < FlatCosine))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
