using System;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>
    /// Géométrie du soleil, de direction (0,5 ; −1 ; 1). Une ombre part vers la droite et le fond : un point à la
    /// hauteur h s'y projette à (+0,5 h ; +h) au sol. À l'écran (ligne = y + z) elle ne se décale que vers la droite.
    /// </summary>
    public static class SunGeometry
    {
        public const float DirectionX = 0.5f;
        public const float DirectionY = -1f;
        public const float DirectionZ = 1f;

        /// <summary>Longueur de (0,5 ; −1 ; 1).</summary>
        public const float DirectionLength = 1.5f;

        /// <summary>Longueur d'une ombre au sol pour une hauteur de 1 : √(0,5² + 1²).</summary>
        public const float GroundShadowRatio = 1.118034f;

        /// <summary>
        /// Retrait par défaut, en fraction du vecteur direction : 1 pixel vers la droite, 2 vers le bas, 2 vers le
        /// fond, soit 1/16 de tuile le long du rayon.
        /// </summary>
        public const float DefaultSetback = 1f / 24f;

        /// <summary>
        /// Recul minimal le long du rayon pour qu'une face éclairée, confondue avec le volume, ne s'ombre pas
        /// elle-même : la carte d'ombre ne connaît la profondeur qu'au centre d'un texel, soit une erreur d'une
        /// demi-diagonale fois la tangente de l'angle entre le soleil et la normale.
        /// </summary>
        /// <param name="texelSize">Côté d'un texel de la carte d'ombre, en tuiles.</param>
        /// <param name="cosine">Cosinus entre la normale de la face et la direction vers le soleil.</param>
        public static double MinimumRayOffset(double texelSize, double cosine)
        {
            if (!(cosine > 0d) || cosine > 1d)
            {
                throw new ArgumentOutOfRangeException(nameof(cosine), "La face doit être éclairée.");
            }

            return texelSize * Math.Sqrt(0.5d) * Math.Sqrt(1d - (cosine * cosine)) / cosine;
        }
    }
}
