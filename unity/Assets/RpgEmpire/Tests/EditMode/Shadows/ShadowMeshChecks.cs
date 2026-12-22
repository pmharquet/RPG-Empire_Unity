using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Shadows;

namespace RpgEmpire.Tests.EditMode.Shadows
{
    internal static class ShadowMeshChecks
    {
        /// <summary>
        /// Volume fermé : chaque arête orientée est parcourue autant de fois dans un sens que dans l'autre. Faces
        /// tournées vers l'extérieur : le volume signé est positif.
        /// </summary>
        public static void AssertClosed(ShadowMesh mesh, string label)
        {
            var edges = new Dictionary<(ShadowVertex From, ShadowVertex To), int>();
            double volume = 0d;
            for (int i = 0; i < mesh.Triangles.Count; i += 3)
            {
                ShadowVertex a = mesh.Vertices[mesh.Triangles[i]];
                ShadowVertex b = mesh.Vertices[mesh.Triangles[i + 1]];
                ShadowVertex c = mesh.Vertices[mesh.Triangles[i + 2]];
                Count(edges, a, b);
                Count(edges, b, c);
                Count(edges, c, a);
                volume += (a.X * ((double)(b.Y * c.Z) - (b.Z * c.Y)))
                    + (a.Y * ((double)(b.Z * c.X) - (b.X * c.Z)))
                    + (a.Z * ((double)(b.X * c.Y) - (b.Y * c.X)));
            }

            foreach (KeyValuePair<(ShadowVertex From, ShadowVertex To), int> edge in edges)
            {
                Assert.That(edge.Value, Is.Zero, $"{label} : arête ouverte {edge.Key.From} - {edge.Key.To}");
            }

            if (mesh.Triangles.Count > 0)
            {
                Assert.That(volume, Is.GreaterThan(0d), $"{label} : faces retournées");
            }
        }

        private static void Count(
            IDictionary<(ShadowVertex From, ShadowVertex To), int> edges, ShadowVertex from, ShadowVertex to)
        {
            // Clé unique par arête, signe selon le sens de parcours.
            bool forward = from.X != to.X ? from.X < to.X : from.Y != to.Y ? from.Y < to.Y : from.Z < to.Z;
            (ShadowVertex, ShadowVertex) key = forward ? (from, to) : (to, from);
            edges.TryGetValue(key, out int count);
            edges[key] = count + (forward ? 1 : -1);
        }
    }
}
