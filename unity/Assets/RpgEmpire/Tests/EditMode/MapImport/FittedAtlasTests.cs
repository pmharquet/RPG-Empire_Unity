using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Editor.Map.Planning;
using RpgEmpire.Tiled;
using Import = RpgEmpire.Editor.Map.Planning.MapImport;

namespace RpgEmpire.Tests.EditMode.MapImport
{
    /// <summary>Les mélanges ajustés, posés en linéaire, redonnent l'image du jeu d'origine en sRGB.</summary>
    public sealed class FittedAtlasTests
    {
        private static readonly byte[] Blue = { 40, 60, 200, 255 };
        private static readonly byte[] Sand = { 230, 200, 120, 255 };
        private static readonly byte[] Orange = { 255, 144, 0, 100 };
        private static readonly byte[] Shade = { 0, 0, 0, 90 };

        [Test]
        public void OneBackdropIsExact([Values(1, 60, 128, 200)] int alpha)
        {
            byte[] glass = { 255, 144, 0, (byte)alpha };
            byte[] texel = FirstTexel(Build("1,1,1,1", "2,2,2,2", Blue, glass));

            Assert.That(Errors(texel, glass, Blue), Is.All.LessThanOrEqualTo(1));
        }

        /// <summary>
        /// Presque opaque : 255 étant réservé aux texels opaques, 1 − k s'arrête à 254 et il reste toujours 1/255 du
        /// fond, en linéaire. Un canal que le jeu d'origine peint plus sombre que ce reste ne peut pas l'atteindre.
        /// </summary>
        [Test]
        public void NearlyOpaqueTexelsAreOffByTheLastStepOnly()
        {
            byte[] glass = { 255, 144, 0, 254 };
            byte[] texel = FirstTexel(Build("1,1,1,1", "2,2,2,2", Blue, glass));

            // Bleu 200 : le reste vaut 7, le jeu d'origine peint 200 × 1/255, soit 1.
            int remainder = (int)Math.Round(ToLevel(ToLinear(Blue[2]) / 255));
            Assert.That(remainder, Is.EqualTo(7));
            Assert.That((texel[2], texel[3]), Is.EqualTo(((byte)0, (byte)254)));
            int[] errors = Errors(texel, glass, Blue);
            Assert.That(errors.Take(2), Is.All.LessThanOrEqualTo(1));
            Assert.That(errors[2], Is.EqualTo(remainder - 1));

            // Un seul cran de plus, sur la couleur ou sur 1 − k, dépasse cette limite.
            byte[] brighter = { texel[0], texel[1], 1, 254 };
            byte[] clearer = { texel[0], texel[1], 0, 253 };
            Assert.That(Errors(brighter, glass, Blue)[2], Is.GreaterThan(remainder - 1));
            Assert.That(Errors(clearer, glass, Blue)[2], Is.GreaterThan(remainder - 1));
        }

        [Test]
        public void TwoBackdropsShareOneImage()
        {
            FittedAtlas fitted = Build("1,3,1,3", "2,2,2,2", Blue, Shade, Sand);

            Assert.That((fitted.Count, fitted.CopyCount, fitted.WrongPixelCount), Is.EqualTo((1, 0, 0d)));
            Assert.That(Errors(FirstTexel(fitted), Shade, Blue), Is.All.LessThanOrEqualTo(FittedAtlas.Tolerance));
            Assert.That(Errors(FirstTexel(fitted), Shade, Sand), Is.All.LessThanOrEqualTo(FittedAtlas.Tolerance));
        }

        /// <summary>Un personnage peut passer sous un calque du haut : l'import ajoute des fonds.</summary>
        [Test]
        public void UpperLayersAlsoFitCharacters()
        {
            byte[] character = { 192, 96, 32, 255 };
            FittedAtlas lower = Build("1,1,1,1", "2,2,2,2", Blue, Orange);
            FittedAtlas upper = Build("1,1,1,1", "2,2,2,2", Blue, Orange, layer: "toit-1");

            Assert.That(
                Errors(FirstTexel(upper), Orange, character).Max(),
                Is.LessThan(Errors(FirstTexel(lower), Orange, character).Max()));
        }

        [Test]
        public void OnlyBlendedTexelsAreStored()
        {
            TiledMap map = SampleMap.Create("2,2,2,2");
            Import import = Import.Build(
                map, SampleMap.Surveys(new[] { "floor", "floor" }), (_, id) => SampleMap.Pixels(200, 0, 128, 255, 128));

            byte[] alphas = Texels(import.Fitted).Select(texel => texel[3]).ToArray();
            Assert.That(alphas[0], Is.Zero);
            Assert.That(alphas[1], Is.InRange(1, 254));
            Assert.That(alphas[2], Is.Zero);
            Assert.That(alphas[3], Is.EqualTo(alphas[1]));
            Assert.That(Texels(import.Atlas).Select(texel => texel[3]), Is.EqualTo(new byte[] { 0, 128, 255, 128 }));
        }

        [Test]
        public void EmissionFollowsTheFittedImages()
        {
            Import import = Import.Build(
                SampleMap.Create("1,2,0,0"),
                SampleMap.Surveys(
                    new[] { "floor", "floor" },
                    emissive: "{'tileset':'A','id':1,'cell':0,'activation':'always'}"),
                (_, id) => id == 0 ? Tile(Blue) : Tile(Orange));

            Assert.That((import.Fitted.Count, import.Fitted.EmissiveCount), Is.EqualTo((1, 1)));
            Assert.That(
                import.Fitted.ToEmission().Take(4), Is.EqualTo(new byte[] { 10, 0, 11, 0 }));
        }

        private static FittedAtlas Build(
            string ground, string top, byte[] first, byte[] glass, byte[]? third = null, string layer = "deco-1")
        {
            TiledMap map = SampleMap.Create("", SampleMap.NoObjects, ("sol", ground), (layer, top));
            byte[][] colors = { first, glass, third ?? first };
            return Import.Build(
                map, SampleMap.Surveys(new[] { "floor", "overlay", "floor" }), (_, id) => Tile(colors[id])).Fitted;
        }

        private static byte[] Tile(byte[] color) => Enumerable.Repeat(color, 4).SelectMany(pixel => pixel).ToArray();

        /// <summary>Quatre texels de la première image, ligne du bas en premier.</summary>
        private static byte[][] Texels(TileSheet sheet)
        {
            byte[] image = sheet.ToImage();
            return new[] { 0, 1, sheet.Width, sheet.Width + 1 }
                .Select(pixel => image.Skip(pixel * 4).Take(4).ToArray()).ToArray();
        }

        private static byte[] FirstTexel(TileSheet sheet) => Texels(sheet)[0];

        /// <summary>Écart de chaque canal entre le mélange du GPU et celui du jeu d'origine sur ce fond.</summary>
        private static int[] Errors(byte[] texel, byte[] glass, byte[] backdrop) => Enumerable.Range(0, 3).Select(i =>
        {
            double drawn = ToLinear(texel[i]) + (ToLinear(backdrop[i]) * (1 - (texel[3] / 255.0)));
            double wanted = ((glass[i] * glass[3]) + (backdrop[i] * (255 - glass[3]))) / 255.0;
            return Math.Abs((int)Math.Round(ToLevel(drawn)) - (int)Math.Round(wanted));
        }).ToArray();

        private static double ToLinear(byte level) =>
            level <= 10 ? level / 255.0 / 12.92 : Math.Pow(((level / 255.0) + 0.055) / 1.055, 2.4);

        private static double ToLevel(double linear) => 255 * (linear <= 0.0031308
            ? linear * 12.92 : (1.055 * Math.Pow(Math.Min(linear, 1), 1 / 2.4)) - 0.055);
    }
}
