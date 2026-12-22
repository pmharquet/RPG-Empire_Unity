#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Tests.PlayMode.UiCaptures;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using FontAsset = UnityEngine.TextCore.Text.FontAsset;

namespace RpgEmpire.Tests.PlayMode.UiMenus
{
    /// <summary>
    /// Compare la police des titres sans crénage, fabriquée par <c>TitleFont</c>, au fichier .ttf et aux longueurs du
    /// Java. Mesures et images vont dans TestResults/police. Exige un GPU.
    /// </summary>
    [Timeout(60000)]
    public sealed class TitleFontTests
    {
        private const float WidthTolerance = 1f;
        private const float HeightTolerance = 0.1f;

        // Unity arrondit au pixel supérieur la taille mesurée d'un texte : dix fois plus grand, l'erreur est de 0,1 px.
        private const float Enlargement = 10f;

        // Écart admis entre deux images d'une même lettre : 16 niveaux, sur un pixel allumé pour mille.
        private const int ColorTolerance = 16;
        private const float DifferentShare = 0.001f;

        private const string Signs =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.,:;!?'-ÀÂÇÈÉÊËÎÏÔÙÛÜŒàâçèéêëîïôùûüœ’";

        /// <summary>
        /// Taille, espacement et longueur dans le Java : somme des avances de libGDX, aux tailles 48 et 72 d'une image
        /// de 1080 lignes, divisée par 1,5.
        /// </summary>
        private static readonly (string Text, float Size, float Spacing, float Java)[] Texts =
        {
            ("MENU PRINCIPAL", 48f, -0.35f, 248.67f),
            ("MENU PAUSE", 48f, -0.4f, 197.33f),
            ("Nouvelle Partie", 32f, -0.25f, 166.67f),
            ("Charger la dernière partie", 32f, -0.25f, 298f),
            ("Quitter le jeu", 32f, -0.25f, 144.67f),
            ("Reprendre", 32f, -0.55f, 119.33f),
            ("Sauvegarder", 32f, -0.55f, 144f),
            ("Quitter", 32f, -0.55f, 79.33f)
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
            var labels = new List<(Label File, Label Plain, Label Spaced)>();
            foreach ((string text, float size, float spacing, float _) in Texts)
            {
                labels.Add((
                    _page!.AddLabel(text, size * Enlargement, LoadFile()),
                    _page!.AddLabel(text, size * Enlargement, FontDefinition.FromSDFFont(asset)),
                    _page!.AddLabel(text, size * Enlargement, FontDefinition.FromSDFFont(asset))));
                labels[^1].Spaced.style.letterSpacing = spacing;
            }

            yield return FontPage.WaitForDrawing();

            var lines = new List<string> { "texte;java;ttf;sans crénage;sans crénage, resserré;hauteur ttf;hauteur" };
            var defects = new List<string>();
            for (int i = 0; i < Texts.Length; i++)
            {
                (string text, float _, float _, float java) = Texts[i];
                Vector2 file = FontPage.Measure(labels[i].File) / Enlargement;
                Vector2 plain = FontPage.Measure(labels[i].Plain) / Enlargement;
                Vector2 spaced = FontPage.Measure(labels[i].Spaced) / Enlargement;
                lines.Add(FormattableString.Invariant(
                    $"{text};{java};{file.x:F2};{plain.x:F2};{spaced.x:F2};{file.y:F2};{spaced.y:F2}"));
                if (Mathf.Abs(spaced.x - java) > WidthTolerance)
                {
                    defects.Add(FormattableString.Invariant($"{text} : largeur {spaced.x:F2} au lieu de {java}"));
                }

                if (Mathf.Abs(spaced.y - file.y) > HeightTolerance)
                {
                    defects.Add(FormattableString.Invariant($"{text} : hauteur {spaced.y:F2} au lieu de {file.y:F2}"));
                }
            }

            File.WriteAllLines(FontPage.ResultPath("largeurs.csv"), lines);
            var saved = new SerializedObject(asset);
            Assert.That(saved.FindProperty("m_GetFontFeatures").boolValue, Is.False);
            Assert.That(
                saved.FindProperty("m_FontFeatureTable.m_GlyphPairAdjustmentRecords").arraySize, Is.Zero, "crénage lu");
            Assert.That(defects, Is.Empty);
        }

        [UnityTest]
        public IEnumerator Letters_KeepTheirShapeAndPlace()
        {
            FontAsset asset = LoadAsset();
            List<Label> labels = Signs.Select((sign, index) =>
            {
                Label label = _page!.AddLabel(sign.ToString(), 48f, LoadFile());
                label.style.left = 20f + (index % 20 * 62f);
                label.style.top = 20f + (index / 20 * 70f);
                return label;
            }).ToList();
            yield return FontPage.WaitForDrawing();
            Color32[] expected = _page!.Photograph("lettres-ttf.png");

            foreach (Label label in labels)
            {
                label.style.unityFontDefinition = FontDefinition.FromSDFFont(asset);
            }

            yield return FontPage.WaitForDrawing();
            Color32[] actual = _page!.Photograph("lettres-sans-crenage.png");

            int lit = expected.Count(pixel => pixel.r > ColorTolerance);
            int different = expected
                .Where((pixel, i) => Mathf.Abs(pixel.r - actual[i].r) > ColorTolerance)
                .Count();
            Assert.That(lit, Is.GreaterThan(10000), "lettres non dessinées");
            Assert.That(different, Is.LessThanOrEqualTo(lit * DifferentShare), $"{lit} pixels allumés");
        }

        /// <summary>L'image se compare à MEN-01 du Java, lettre par lettre.</summary>
        [UnityTest]
        public IEnumerator MainMenu_IsPhotographed()
        {
            FontAsset asset = LoadAsset();
            UiStage stage = _page!.Stage;
            stage.Open(stage.MainMenu);
            yield return null;
            stage.Screen.Frame.Query<TextElement>().ForEach(text =>
            {
                bool isTitle = text.ClassListContains("rpg-title");
                text.style.unityFontDefinition = FontDefinition.FromSDFFont(asset);
                text.style.letterSpacing = isTitle ? Texts[0].Spacing : Texts[2].Spacing;
            });
            yield return FontPage.WaitForDrawing();

            Color32[] pixels = _page!.Photograph("menu-sans-crenage.png");
            Assert.That(pixels.Any(pixel => pixel.r > 200 && pixel.g < 50), Is.True, "titre absent");
        }

        private static FontAsset LoadAsset() => FontPage.LoadAsset("TitleFont", "SinisterRegular.asset");

        private static FontDefinition LoadFile() => FontPage.LoadFile("SinisterRegular.ttf");
    }
}
#endif
