using NUnit.Framework;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.World
{
    /// <summary>MAP-10 : la première zone de la liste qui contient le point l'emporte.</summary>
    public class ZoneMapTests
    {
        private static readonly TilePoint InBoth = new TilePoint(5, 5);
        private static readonly TilePoint InLargeOnly = new TilePoint(1, 1);

        private static readonly Zone Large = Square("Champs", 0, 10);
        private static readonly Zone Small = Square("Ville", 4, 6);

        [Test]
        public void ZonesSuperposees_LaPremiereLEmporte()
        {
            Assert.That(new ZoneMap(new[] { Large, Small }).FindAt(InBoth)?.Name, Is.EqualTo("Champs"));
            Assert.That(new ZoneMap(new[] { Small, Large }).FindAt(InBoth)?.Name, Is.EqualTo("Ville"));
        }

        [Test]
        public void PremiereZoneAilleurs_LaSuivanteEstTrouvee()
        {
            Assert.That(new ZoneMap(new[] { Small, Large }).FindAt(InLargeOnly)?.Name, Is.EqualTo("Champs"));
        }

        private static Zone Square(string name, double min, double max) => new Zone(name, new[]
        {
            new TilePoint(min, min), new TilePoint(max, min), new TilePoint(max, max), new TilePoint(min, max),
        });
    }
}
