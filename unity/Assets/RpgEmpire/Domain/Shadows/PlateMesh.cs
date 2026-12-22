using System.Collections.Generic;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>Plaques découpées dans une même planche : un seul maillage, donc un seul appel de rendu.</summary>
    public sealed class PlateMesh
    {
        public PlateMesh(string tileset, ShadowMesh mesh, IReadOnlyList<PlateTexel> texels)
        {
            Tileset = tileset;
            Mesh = mesh;
            Texels = texels;
        }

        public string Tileset { get; }

        /// <summary>Quatre sommets par tuile, coordonnées du monde. À rendre sur ses deux faces.</summary>
        public ShadowMesh Mesh { get; }

        /// <summary>Un par sommet.</summary>
        public IReadOnlyList<PlateTexel> Texels { get; }
    }
}
