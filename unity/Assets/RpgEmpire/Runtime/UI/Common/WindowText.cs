using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace RpgEmpire.Runtime.UI.Common
{
    /// <summary>
    /// Textes des cadres repris du jeu Java : même repère de sélection, mêmes retours à la ligne. Les largeurs sont
    /// celles de sa police, lsans-15 de libGDX, en pixels au corps 15 ; RpgEmpireSans-Regular.ttf a les mêmes.
    /// </summary>
    public static class WindowText
    {
        private const int UnknownAdvance = 8;

        // libGDX ne compte pas le blanc qui suit ces signes en fin de ligne.
        private const string EndingSigns = ".,:;!";

        // L'indice est l'avance.
        private static readonly string[] SignsByAdvance =
        {
            "",
            "",
            "",
            "'Iijl|¦ÌÍÎÏìíîï",
            " ,./:;[\\]ft\u00A0",
            "!\"()-^`r{}¡·",
            "*",
            "Jkvxyýÿ",
            "#$0123456789?LZ_abcdeghnopqsuz¢£¤¥µàáâãäåçèéêëðñòóôõöøùúûüþ",
            "+<=>AFTVXY~¿ÀÁÂÃÄÅÝß",
            "&BEHKNPSUÈÉÊËÑÙÚÛÜÞ",
            "CDGMRwÇÐ",
            "OQÒÓÔÕÖØ",
            "%mæ",
            "",
            "@WÆ"
        };

        // Paires de signes rapprochées d'un pixel, puis de deux.
        private static readonly string[] PairsByKerning =
        {
            "",
            " A11A ATAVAWAYFAL LTLVLWLYLyPAT-TATiTrTuTwTyV,V-V.V:V;VAVaVeVoVrVuVyW,W.WAWaY-Y:Y;YAYaYeYiYoYpYqYuYvr,r.v,"
            + "v.w,w.y,y.",
            "F,F.P,P.T,T.T:T;TaTcTeToTsY,Y."
        };

        private static readonly Dictionary<char, int> Advances = SignsByAdvance
            .SelectMany((signs, advance) => signs.Select(sign => (sign, advance)))
            .ToDictionary(entry => entry.sign, entry => entry.advance);

        private static readonly Dictionary<(char, char), int> Kernings = PairsByKerning
            .SelectMany((pairs, kerning) => Enumerable.Range(0, pairs.Length / 2)
                .Select(i => (pair: (pairs[2 * i], pairs[(2 * i) + 1]), kerning)))
            .ToDictionary(entry => entry.pair, entry => entry.kerning);

        public static string Mark(string label, bool isSelected) => isSelected ? $"-> {label}" : label;

        /// <summary>
        /// Remplace par un retour à la ligne chaque espace où le jeu Java coupe. La longueur du texte ne change pas.
        /// </summary>
        /// <param name="width">Largeur disponible, en pixels au corps 15.</param>
        public static string Wrap(string text, int width)
        {
            var wrapped = new StringBuilder(text);
            int start = 0;
            int space = -1;
            for (int end = NextSpace(text, 0); ; end = NextSpace(text, end + 1))
            {
                if (space >= start && Measure(text, start, end) > width)
                {
                    wrapped[space] = '\n';
                    start = space + 1;
                }

                if (end == text.Length)
                {
                    return wrapped.ToString();
                }

                space = end;
            }
        }

        private static int NextSpace(string text, int start)
        {
            int index = text.IndexOf(' ', start);
            return index < 0 ? text.Length : index;
        }

        private static int Measure(string text, int start, int end)
        {
            int width = 0;
            for (int i = start; i < end; i++)
            {
                width += Advances.TryGetValue(text[i], out int advance) ? advance : UnknownAdvance;
                if (i > start && Kernings.TryGetValue((text[i - 1], text[i]), out int kerning))
                {
                    width -= kerning;
                }
            }

            return end > start && EndingSigns.IndexOf(text[end - 1]) >= 0 ? width - 1 : width;
        }
    }
}
