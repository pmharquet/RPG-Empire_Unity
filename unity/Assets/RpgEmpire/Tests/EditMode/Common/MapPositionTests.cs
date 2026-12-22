using NUnit.Framework;
using RpgEmpire.Domain.Common;

namespace RpgEmpire.Tests.EditMode.Common
{
    public sealed class MapPositionTests
    {
        [Test]
        public void FromPixels_ConvertsJavaCoordinates()
        {
            MapPosition spawn = MapPosition.FromPixels(8304f, 2544f);

            Assert.That(spawn, Is.EqualTo(new MapPosition(173f, 53f)));
        }

        [TestCase(10f, 480f)]
        [TestCase(10.005f, 480f)]
        [TestCase(10.0105f, 481f)]
        [TestCase(-0.005f, 0f)]
        [TestCase(-0.02f, -1f)]
        public void SnappedToPixel_RoundsToNearestPixel(float value, float expectedPixel)
        {
            MapPosition snapped = new MapPosition(value, value).SnappedToPixel();

            Assert.That(snapped.X * MapPosition.PixelsPerTile, Is.EqualTo(expectedPixel).Within(1e-3f));
            Assert.That(snapped.Row * MapPosition.PixelsPerTile, Is.EqualTo(expectedPixel).Within(1e-3f));
        }

        [Test]
        public void DistanceTo_IsInTiles()
        {
            Assert.That(new MapPosition(1f, 1f).DistanceTo(new MapPosition(4f, 5f)), Is.EqualTo(5f));
        }
    }
}
