using System;
using System.Collections.Generic;

namespace RpgEmpire.Domain.Relief
{
    /// <summary>Terrain résolu : une surface par case, sans les objets posés dessus ni les calques du dessus.</summary>
    public sealed class GroundRelief
    {
        private readonly TileSurface[] _surfaces;

        /// <param name="surfaces">Une surface par case, ligne du bas de la carte en premier.</param>
        public GroundRelief(
            int width, int height, TileSurface[] surfaces, IReadOnlyList<ReliefConflict> conflicts)
        {
            Width = width;
            Height = height;
            _surfaces = surfaces;
            Conflicts = conflicts;
        }

        public int Width { get; }

        public int Height { get; }

        public IReadOnlyList<ReliefConflict> Conflicts { get; }

        public TileSurface this[int x, int line] => _surfaces[line * Width + x];

        /// <summary>
        /// Hauteur du sol au point logique (x, L). Un personnage se pose en (x, h, L − h) : à l'écran il est
        /// toujours en (x, L), même là où la hauteur saute ou est fausse.
        /// </summary>
        public float HeightAt(double x, double line)
        {
            int column = Clamp((int)Math.Floor(x), Width);
            int row = Clamp((int)Math.Floor(line), Height);
            return this[column, row].HeightAt(Fraction(x - column), Fraction(line - row));
        }

        private static int Clamp(int value, int size) => Math.Max(0, Math.Min(size - 1, value));

        private static float Fraction(double value) => (float)Math.Max(0, Math.Min(1, value));
    }
}
