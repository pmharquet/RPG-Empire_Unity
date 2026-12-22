using System;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.Diagnostics.Performance;

namespace RpgEmpire.Tests.EditMode.Diagnostics
{
    public sealed class BusiestPlaceTests
    {
        private static readonly MapPosition[] Places =
        {
            new MapPosition(0f, 0f), new MapPosition(1f, 0f), new MapPosition(2f, 0f),
        };

        [Test]
        public void Find_WeighsEachLoadByItsHighest_NotByItsUnit()
        {
            // Mille triangles de plus ne valent pas la moitié des monstres.
            BusiestPlace busiest = BusiestPlace.Find(
                Places, new[] { Load("triangles", 9000d, 8000d, 0d), Load("monstres", 0d, 5d, 10d) });

            Assert.That(busiest.Feet, Is.EqualTo(Places[1]));
            Assert.That(busiest.Score, Is.EqualTo((8000d / 9000d) + 0.5).Within(1e-9));
            Assert.That(busiest.Amounts["triangles"], Is.EqualTo(8000d));
            Assert.That(busiest.Highest["triangles"], Is.EqualTo(9000d));
            Assert.That(busiest.Highest["monstres"], Is.EqualTo(10d));
        }

        [Test]
        public void Find_IgnoresALoadAbsentFromTheZone()
        {
            BusiestPlace busiest = BusiestPlace.Find(
                Places, new[] { Load("lampes", 0d, 0d, 0d), Load("monstres", 1d, 2d, 3d) });

            Assert.That(busiest.Feet, Is.EqualTo(Places[2]));
            Assert.That(busiest.Score, Is.EqualTo(1d));
        }

        [Test]
        public void Find_RefusesToChooseWithoutAnyLoad()
        {
            Assert.Throws<ArgumentException>(() => BusiestPlace.Find(Places, new[] { Load("lampes", 0d, 0d, 0d) }));
            Assert.Throws<ArgumentException>(
                () => BusiestPlace.Find(Array.Empty<MapPosition>(), new[] { Load("lampes", 1d, 1d, 1d) }));
        }

        private static PlaceLoad Load(string name, params double[] amounts) =>
            new PlaceLoad(name, feet => amounts[(int)feet.X]);
    }
}
