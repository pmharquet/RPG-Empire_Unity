using System.Collections.Generic;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>
    /// Projeteurs d'ombre d'un carré de carte. Un volume appartient au bloc de son pied, en coordonnées logiques :
    /// il peut dépasser du bloc.
    /// </summary>
    public sealed class ShadowBlock
    {
        public ShadowBlock(int column, int row, ShadowMesh mesh, IReadOnlyList<CutoutPlate> plates)
        {
            Column = column;
            Row = row;
            Mesh = mesh;
            Plates = plates;
        }

        /// <summary>Rang du bloc sur X.</summary>
        public int Column { get; }

        /// <summary>Rang du bloc sur L, depuis le bas de la carte.</summary>
        public int Row { get; }

        /// <summary>Coordonnées du monde, non relatives au bloc.</summary>
        public ShadowMesh Mesh { get; }

        public IReadOnlyList<CutoutPlate> Plates { get; }
    }
}
