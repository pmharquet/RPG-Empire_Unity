using NUnit.Framework;
using RpgEmpire.Runtime.UI;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.UI
{
    public sealed class PixelScaleTests
    {
        private static readonly Vector2Int Image = new Vector2Int(960, 540);

        [TestCase(960, 540, 1, 960, 540)]
        [TestCase(1920, 1080, 2, 1920, 1080)]
        [TestCase(1920, 1200, 2, 1920, 1080)]
        [TestCase(3840, 2160, 4, 3840, 2160)]
        public void Fill_KeepsExactFactors(int width, int height, int factor, int imageWidth, int imageHeight)
        {
            PixelScale scale = PixelScale.Fill(new Vector2Int(width, height), Image);

            Assert.That(scale.IsWhole, Is.True);
            Assert.That(scale.Factor, Is.EqualTo(factor));
            Assert.That(scale.Size, Is.EqualTo(new Vector2Int(imageWidth, imageHeight)));
            AssertCentered(scale, width, height);
        }

        [TestCase(1280, 720, 2, 1280, 720)]
        [TestCase(1366, 768, 2, 1366, 768)]
        [TestCase(1600, 900, 2, 1600, 900)]
        [TestCase(2560, 1440, 3, 2560, 1440)]
        [TestCase(3440, 1440, 3, 2560, 1440)]
        [TestCase(1280, 1024, 2, 1280, 720)]
        [TestCase(800, 480, 1, 800, 450)]
        public void Fill_RoundsFactorUp_WhenNotExact(int width, int height, int factor, int imageWidth, int imageHeight)
        {
            PixelScale scale = PixelScale.Fill(new Vector2Int(width, height), Image);

            Assert.That(scale.IsWhole, Is.False);
            Assert.That(scale.Factor, Is.EqualTo(factor));
            Assert.That(scale.Size, Is.EqualTo(new Vector2Int(imageWidth, imageHeight)));
            AssertCentered(scale, width, height);
        }

        [Test]
        public void Fill_AlwaysReachesTwoEdges_KeepsProportionsAndEqualBands()
        {
            for (int width = 0; width < 4000; width += 37)
            {
                for (int height = 0; height < 2300; height += 23)
                {
                    PixelScale scale = PixelScale.Fill(new Vector2Int(width, height), Image);
                    int screenWidth = Mathf.Max(width, 2);
                    int screenHeight = Mathf.Max(height, 2);
                    string at = $"{width}x{height} : {scale.Size}, {scale.Offset}, facteur {scale.Factor}";

                    Assert.That(scale.Size.x == screenWidth || scale.Size.y == screenHeight, Is.True, at);
                    Assert.That(scale.Offset.x >= 0 && scale.Offset.y >= 0, Is.True, at);
                    Assert.That(scale.Size.x > 0 && scale.Size.y > 0, Is.True, at);
                    int bandsX = screenWidth - scale.Size.x - (2 * scale.Offset.x);
                    int bandsY = screenHeight - scale.Size.y - (2 * scale.Offset.y);

                    // Avec un facteur entier la taille est imposée : un pixel impair ne peut pas se partager.
                    int tolerated = scale.IsWhole ? 1 : 0;
                    Assert.That(bandsX >= 0 && bandsX <= tolerated && bandsY >= 0 && bandsY <= tolerated, Is.True, at);

                    float idealHeight = scale.Size.x * 9f / 16f;
                    float idealWidth = scale.Size.y * 16f / 9f;
                    float error = Mathf.Min(Mathf.Abs(scale.Size.y - idealHeight), Mathf.Abs(scale.Size.x - idealWidth));
                    Assert.That(error, Is.LessThanOrEqualTo(1.001f), at);
                    Assert.That(scale.Size.x, Is.LessThanOrEqualTo(Image.x * scale.Factor), at);
                    Assert.That(scale.Size.y, Is.LessThanOrEqualTo(Image.y * scale.Factor), at);
                    Assert.That(scale.Factor == 1 || scale.Size.x > Image.x * (scale.Factor - 1), Is.True, at);
                }
            }
        }

        private static void AssertCentered(PixelScale scale, int width, int height)
        {
            var expected = new Vector2Int((width - scale.Size.x) / 2, (height - scale.Size.y) / 2);
            Assert.That(scale.Offset, Is.EqualTo(expected));
        }
    }
}
