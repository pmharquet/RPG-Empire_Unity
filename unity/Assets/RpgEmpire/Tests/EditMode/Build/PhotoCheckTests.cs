using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Smoke;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Build
{
    public sealed class PhotoCheckTests
    {
        private static readonly Color32 Black = new Color32(0, 0, 0, 255);
        private static readonly Color32 Green = new Color32(40, 120, 50, 255);

        [Test]
        public void VariedImage_HasNoProblem()
        {
            Assert.IsNull(PhotoCheck.FindProblem(Image(Black, 50).Concat(Image(Green, 50)).ToArray(), 0.6f));
        }

        [Test]
        public void ImageOfOneColor_IsEmpty()
        {
            StringAssert.Contains("vide", PhotoCheck.FindProblem(Image(Black, 100), 0.98f));
        }

        [Test]
        public void ColorOverItsShare_IsEmpty()
        {
            StringAssert.Contains("vide", PhotoCheck.FindProblem(Image(Black, 70).Concat(Image(Green, 30)).ToArray(), 0.6f));
        }

        [Test]
        public void OneMagentaPixel_IsReported()
        {
            Color32[] pixels = Image(Black, 50).Concat(Image(Green, 49)).Append(new Color32(255, 0, 255, 255)).ToArray();

            Assert.AreEqual("1 pixels magenta", PhotoCheck.FindProblem(pixels, 0.6f));
        }

        [Test]
        public void PurpleOfTheGame_IsNotAnError()
        {
            Assert.IsNull(PhotoCheck.FindProblem(Image(new Color32(200, 60, 210, 255), 50).Concat(Image(Green, 50)).ToArray(), 0.6f));
        }

        [Test]
        public void ImageWithoutPixels_IsRefused()
        {
            Assert.Throws<ArgumentException>(() => PhotoCheck.FindProblem(Array.Empty<Color32>(), 0.6f));
        }

        [Test]
        public void DarkNoiseOfAVideo_IsBlack()
        {
            Assert.IsTrue(PhotoCheck.IsBlack(Image(new Color32(20, 24, 18, 255), 5000)));
        }

        [Test]
        public void FewPixelsOfADot_AreEnoughToBeSeen()
        {
            Assert.IsFalse(PhotoCheck.IsBlack(Image(Black, 4990).Concat(Image(Green, 10)).ToArray()));
        }

        private static Color32[] Image(Color32 color, int count) => Enumerable.Repeat(color, count).ToArray();
    }
}
