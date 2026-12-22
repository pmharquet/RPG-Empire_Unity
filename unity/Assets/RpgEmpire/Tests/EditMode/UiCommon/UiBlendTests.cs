using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Editor.UI;

namespace RpgEmpire.Tests.EditMode.UiCommon
{
    /// <summary>Une image convertie, mélangée en linéaire, redonne à peu près le mélange sRGB du jeu Java.</summary>
    public sealed class UiBlendTests
    {
        /// <summary>Pixels semi-transparents du HUD : le voile du cadre, trois de l'épée, deux de l'arc.</summary>
        [TestCase(25, 21, 36, 199, 3, 10)]
        [TestCase(129, 87, 72, 224, 3, 9)]
        [TestCase(170, 129, 96, 224, 3, 9)]
        [TestCase(226, 225, 225, 31, 6, 11)]
        [TestCase(128, 80, 62, 240, 2, 5)]
        [TestCase(240, 240, 240, 15, 4, 7)]
        public void PartialPixel_LooksLikeTheJavaGame(int r, int g, int b, int a, double mean, double worst)
        {
            byte[] source = { (byte)r, (byte)g, (byte)b, (byte)a };

            double[] errors = Errors(source, UiBlend.Convert(source));

            Assert.That(errors.Average(), Is.LessThanOrEqualTo(mean), "écart moyen");
            Assert.That(errors.Max(), Is.LessThanOrEqualTo(worst), "écart maximal");
            Assert.That(errors.Average(), Is.LessThan(Errors(source, source).Average()), "pas mieux que l'original");
        }

        [Test]
        public void OpaqueAndEmptyPixels_AreUntouched()
        {
            byte[] source = { 10, 20, 30, 255, 40, 50, 60, 0 };

            Assert.That(UiBlend.Convert(source), Is.EqualTo(source));
        }

        private static double[] Errors(byte[] source, byte[] imported) =>
            Enumerable.Range(0, 256)
                .SelectMany(backdrop => Enumerable.Range(0, 3)
                    .Select(channel => Math.Abs(
                        LinearMix(imported[channel], imported[3], backdrop)
                        - SrgbMix(source[channel], source[3], backdrop))))
                .ToArray();

        private static double SrgbMix(int color, int alpha, int backdrop) =>
            ((color * alpha) + (backdrop * (255 - alpha))) / 255.0;

        private static double LinearMix(int color, int alpha, int backdrop)
        {
            double mixed = ((ToLinear(color) * alpha) + (ToLinear(backdrop) * (255 - alpha))) / 255;
            return 255 * (mixed <= 0.0031308 ? mixed * 12.92 : (1.055 * Math.Pow(mixed, 1 / 2.4)) - 0.055);
        }

        private static double ToLinear(int level)
        {
            double value = level / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }
}
