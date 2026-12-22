using System.Collections.Generic;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>
    /// Volumes fermés d'un bloc. Triangles dans le sens horaire vus de l'extérieur, comme Unity. Aucune normale :
    /// le biais de normale d'URP écarterait les faces et ouvrirait des fentes.
    /// </summary>
    public sealed class ShadowMesh
    {
        public ShadowMesh(IReadOnlyList<ShadowVertex> vertices, IReadOnlyList<int> triangles)
        {
            Vertices = vertices;
            Triangles = triangles;
        }

        public IReadOnlyList<ShadowVertex> Vertices { get; }

        /// <summary>Indices, trois par triangle.</summary>
        public IReadOnlyList<int> Triangles { get; }

        public int TriangleCount => Triangles.Count / 3;
    }
}
