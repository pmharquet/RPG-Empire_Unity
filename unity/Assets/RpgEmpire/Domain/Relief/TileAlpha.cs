using System.Collections.Generic;

namespace RpgEmpire.Domain.Relief
{
    /// <summary>Partage des pixels entre la découpe et le mélange.</summary>
    public static class TileAlpha
    {
        /// <summary>
        /// Alpha (0 à 1) à partir duquel la découpe garde un pixel ; le mélange prend les autres. Entre 254/255
        /// et 1 : plus bas, des pixels à demi transparents deviendraient opaques.
        /// </summary>
        public const float OpaqueThreshold = 254.5f / 255;

        /// <summary>Transparence d'une tuile d'après l'alpha de ses pixels, toutes frames confondues.</summary>
        public static TileOpacity Classify(IEnumerable<byte> alphas)
        {
            bool opaque = false;
            bool empty = false;
            bool translucent = false;
            foreach (byte alpha in alphas)
            {
                opaque |= alpha == 255;
                empty |= alpha == 0;
                translucent |= alpha != 0 && alpha != 255;
            }

            return translucent ? (opaque ? TileOpacity.Blended : TileOpacity.Translucent)
                : empty ? TileOpacity.Cutout : TileOpacity.Opaque;
        }
    }
}
