using System;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>Conversions entre sRGB, où le jeu d'origine mélange, et linéaire, où le GPU mélange.</summary>
    internal static class SrgbMath
    {
        private const int GuessCount = 4096;

        /// <summary>Valeur linéaire de chaque niveau sRGB.</summary>
        public static readonly double[] Linear = new double[256];

        /// <summary>Poids d'une erreur linéaire autour de chaque niveau, pour la compter en sRGB.</summary>
        public static readonly double[] ErrorWeight = new double[256];

        // Milieu, en linéaire, entre un niveau et le suivant.
        private static readonly double[] UpperBounds = new double[256];
        private static readonly byte[] Guesses = new byte[GuessCount + 1];

        static SrgbMath()
        {
            for (int level = 0; level < 256; level++)
            {
                Linear[level] = ToLinear(level / 255.0);
                double slope = Slope(level / 255.0);
                ErrorWeight[level] = 1 / (slope * slope);
                UpperBounds[level] = level == 255 ? double.PositiveInfinity : ToLinear((level + 0.5) / 255);
            }

            for (int i = 0; i <= GuessCount; i++)
            {
                Guesses[i] = (byte)Math.Round(ToSrgb(i / (double)GuessCount) * 255);
            }
        }

        public static double ToLinear(double srgb) =>
            srgb <= 0.04045 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);

        public static double ToSrgb(double linear) =>
            linear <= 0.0031308 ? linear * 12.92 : (1.055 * Math.Pow(linear, 1 / 2.4)) - 0.055;

        /// <summary>Dérivée de ToLinear.</summary>
        public static double Slope(double srgb) =>
            srgb <= 0.04045 ? 1 / 12.92 : 2.4 / 1.055 * Math.Pow((srgb + 0.055) / 1.055, 1.4);

        /// <summary>Niveau sRGB le plus proche, sans calculer de puissance.</summary>
        public static byte ToByte(double linear)
        {
            double value = Math.Min(Math.Max(linear, 0), 1);
            int level = Guesses[(int)(value * GuessCount)];
            while (value >= UpperBounds[level])
            {
                level++;
            }

            while (level > 0 && value < UpperBounds[level - 1])
            {
                level--;
            }

            return (byte)level;
        }

        /// <summary>Mélange du jeu d'origine : en sRGB, arrondi à chaque calque.</summary>
        public static byte Mix(byte color, byte alpha, byte below)
        {
            int sum = (color * alpha) + (below * (255 - alpha));
            return (byte)(((2 * sum) + 255) / 510);
        }
    }
}
