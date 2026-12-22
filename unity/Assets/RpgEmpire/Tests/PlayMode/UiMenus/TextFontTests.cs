#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;

namespace RpgEmpire.Tests.PlayMode.UiMenus
{
    /// <summary>
    /// Compare la police des textes, fabriquée par <c>TextFont</c>, aux longueurs du Java et au fichier .ttf. Mesures
    /// et images vont dans TestResults/police. Exige un GPU.
    /// </summary>
    [Timeout(60000)]
    public sealed class TextFontTests
    {
        private const float Enlargement = 8f;
        private const float JavaSize = 15f;

        // Unity arrondit au pixel supérieur la taille mesurée d'un texte.
        private const float Tolerance = 1.1f;

        // Taille entière : le fichier .ttf s'y affiche juste, et les deux images doivent être les mêmes.
        private const float ExactSize = 24f;

        // Écart admis entre deux images d'une même lettre : 16 niveaux, sur un pixel allumé pour mille.
        private const int ColorTolerance = 16;
        private const float DifferentShare = 0.001f;

        // La taille change de 2 % en 720 lignes : les bords ne tombent pas aux mêmes places sur les pixels.
        private const float SharpnessShare = 0.95f;

        private const string Signs =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.,:;!?'\"()+-%/<>«»" +
            "ÀÂÇÈÉÊËÎÏÔÙÛÜŒàâçèéêëîïôùûüœ’";

        /// <summary>Taille voulue, et longueur dans le Java au corps 15, crénage compris.</summary>
        private static readonly (string Text, float Size, int Java)[] Texts =
        {
            ("Rapportez-moi dix de leurs peaux... Oui, leurs peaux ! Cela suffira", 22.5f, 427),
            ("J'espère que les choses s'amélioreront un jour, mais pour l'instant,", 22.5f, 431),
            ("Bouclier solide, qui arrête les coups de face.", 22.5f, 287),
            ("APPUYEZ SUR \"G\" POUR FERMER", 22.5f, 239),
            ("-> Bouclier en carbone (x1)", 22.5f, 177),
            ("Inventaire", 33.75f, 62),
            ("Forêt Sanglante", 30f, 103)
        };

        private FontPage? _page;

        [SetUp]
        public void SetUp() => _page = new FontPage();

        [TearDown]
        public void TearDown()
        {
            _page?.Dispose();
            _page = null;
        }

        [UnityTest]
        public IEnumerator Texts_HaveTheLengthOfTheJavaGame()
        {
            FontAsset asset = LoadAsset();
            List<Label> labels = Texts
                .Select(text => _page!.AddLabel(text.Text, text.Size * Enlargement, FontDefinition.FromSDFFont(asset)))
                .ToList();
            yield return FontPage.WaitForDrawing();

            var lines = new List<string> { "texte;java;largeur" };
            var defects = new List<string>();
            for (int i = 0; i < Texts.Length; i++)
            {
                (string text, float size, int java) = Texts[i];
                float expected = java * size / JavaSize;
                float width = FontPage.Measure(labels[i]).x;
                string line = FormattableString.Invariant($"{text};{expected:F2};{width:F2}");
                lines.Add(line);
                if (Mathf.Abs(width - expected) > Tolerance)
                {
                    defects.Add(line);
                }
            }

            File.WriteAllLines(FontPage.ResultPath("largeurs-textes.csv"), lines);
            Assert.That(asset.faceInfo.scale, Is.EqualTo(1f / Enlargement));
            Assert.That(defects, Is.Empty);
            Assert.That(EditorUtility.IsDirty(asset), Is.False, "jouer dans l'éditeur réécrirait la police");
        }

        /// <summary>20 px par ligne au corps 15 dans le Java, donc 30 px à 22,5.</summary>
        [UnityTest]
        public IEnumerator Lines_HaveTheHeightOfTheJavaGame()
        {
            Label label = _page!.AddLabel("a\nb\nc\nd", 22.5f * Enlargement, FontDefinition.FromSDFFont(LoadAsset()));
            yield return FontPage.WaitForDrawing();

            Assert.That(FontPage.Measure(label).y, Is.EqualTo(4 * 30f).Within(Tolerance));
        }

        [UnityTest]
        public IEnumerator Letters_KeepTheirShapeAndPlace()
        {
            FontAsset asset = LoadAsset();
            FontDefinition file = FontPage.LoadFile("RpgEmpireSans-Regular.ttf");
            List<Label> labels = Signs.Select((sign, index) =>
            {
                Label label = _page!.AddLabel(sign.ToString(), ExactSize, file);
                label.style.left = 20f + (index % 20 * 62f);
                label.style.top = 20f + (index / 20 * 70f);
                return label;
            }).ToList();
            yield return FontPage.WaitForDrawing();
            Color32[] expected = _page!.Photograph("textes-ttf.png");

            foreach (Label label in labels)
            {
                label.style.unityFontDefinition = FontDefinition.FromSDFFont(asset);
                label.style.fontSize = ExactSize * Enlargement;
            }

            yield return FontPage.WaitForDrawing();
            Color32[] actual = _page!.Photograph("textes-prepares.png");

            int lit = expected.Count(pixel => pixel.r > ColorTolerance);
            int different = expected
                .Where((pixel, i) => Mathf.Abs(pixel.r - actual[i].r) > ColorTolerance)
                .Count();
            Assert.That(lit, Is.GreaterThan(3000), "lettres non dessinées");
            Assert.That(different, Is.LessThanOrEqualTo(lit * DifferentShare), $"{lit} pixels allumés");
        }

        /// <summary>
        /// Compare un texte des cadres à celui du fichier .ttf, sur un écran de 720, 1080 puis 1440 lignes. Un bord flou
        /// étale son changement de ton sur plus de pixels, donc chacun y change moins.
        /// </summary>
        [UnityTest]
        public IEnumerator Texts_StaySharp([Values(1f, 1.5f, 2f)] float zoom)
        {
            _page!.Dispose();
            _page = new FontPage(zoom);
            FontAsset asset = LoadAsset();
            Label label = _page.AddLabel(
                string.Join("\n", Texts.Take(5).Select(text => text.Text)), 22.5f,
                FontPage.LoadFile("RpgEmpireSans-Regular.ttf"));
            label.style.left = 20f;
            label.style.top = 20f;
            yield return FontPage.WaitForDrawing();
            string lines = (720f * zoom).ToString("0", CultureInfo.InvariantCulture);
            float expected = Sharpness(_page.Photograph($"nettete-{lines}-ttf.png"));

            label.style.unityFontDefinition = FontDefinition.FromSDFFont(asset);
            label.style.fontSize = 22.5f * Enlargement;
            yield return FontPage.WaitForDrawing();
            float actual = Sharpness(_page.Photograph($"nettete-{lines}-prepare.png"));

            File.WriteAllText(
                FontPage.ResultPath($"nettete-{lines}.csv"),
                FormattableString.Invariant($"ttf;préparée\n{expected:F2};{actual:F2}\n"));
            Assert.That(actual, Is.GreaterThan(expected * SharpnessShare));
        }

        /// <summary>Changement de ton moyen d'un pixel au suivant, là où il change ; les plus forts pèsent plus.</summary>
        private static float Sharpness(Color32[] pixels)
        {
            double sum = 0;
            double squares = 0;
            for (int i = 1; i < pixels.Length; i++)
            {
                double step = Math.Abs(pixels[i].r - pixels[i - 1].r);
                sum += step;
                squares += step * step;
            }

            Assert.That(sum, Is.GreaterThan(0), "texte non dessiné");
            return (float)(squares / sum);
        }

        private static FontAsset LoadAsset() => FontPage.LoadAsset("TextFont", "RpgEmpireSans.asset");
    }
}
#endif
