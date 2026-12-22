using System;
using RpgEmpire.Editor.Map.Planning;

namespace RpgEmpire.Editor.UI
{
    /// <summary>
    /// Le jeu d'origine mélange en sRGB, l'interface d'Unity en linéaire : un voile sombre y laisse voir bien plus du
    /// monde. Remplace chaque pixel semi-transparent par celui qui, en linéaire, s'approche le plus du mélange sRGB.
    /// </summary>
    public static class UiBlend
    {
        private const int BackdropStep = 15;

        /// <param name="pixels">Pixels RGBA en sRGB, laissés intacts.</param>
        /// <returns>Pixels à importer. Ceux qui sont opaques ou vides ne changent pas.</returns>
        public static byte[] Convert(byte[] pixels)
        {
            var fit = new BlendFit(pixels.Length / 4);
            fit.Start(pixels);

            // Le monde passe derrière l'interface : aucun fond n'est plus probable qu'un autre.
            for (int level = 0; level <= 255; level += BackdropStep)
            {
                fit.Add(((byte)level, (byte)level, (byte)level), 1);
            }

            byte[] added = fit.Solve();
            var result = (byte[])pixels.Clone();
            for (int i = 0; i < pixels.Length; i += 4)
            {
                if (BlendFit.IsPartial(pixels[i + 3]))
                {
                    Write(result, i, added);
                }
            }

            return result;
        }

        // L'ajustement donne ce que le pixel ajoute au fond ; l'interface attend sa couleur, au plus le blanc.
        private static void Write(byte[] result, int start, byte[] added)
        {
            double brightest = 0;
            for (int channel = 0; channel < 3; channel++)
            {
                brightest = Math.Max(brightest, SrgbMath.Linear[added[start + channel]]);
            }

            double coverage = Math.Max(added[start + 3], Math.Ceiling(brightest * 255)) / 255;
            for (int channel = 0; channel < 3; channel++)
            {
                result[start + channel] = SrgbMath.ToByte(SrgbMath.Linear[added[start + channel]] / coverage);
            }

            result[start + 3] = (byte)Math.Round(coverage * 255);
        }
    }
}
