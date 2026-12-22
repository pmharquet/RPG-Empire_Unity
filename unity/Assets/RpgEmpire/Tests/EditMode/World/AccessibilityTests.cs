using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.World
{
    /// <summary>MAP-12 : ce que le joueur peut atteindre à pied depuis son apparition.</summary>
    public class AccessibilityTests
    {
        private const double InteractionRange = 70 / 48.0;

        // 12 px, le pas de la simulation de l'inventaire.
        private static readonly Lazy<ReachableArea> Area = new Lazy<ReachableArea>(
            () => new ReachableArea(TmxTestMap.Instance.Collisions, Footprint.Player, Spawn, 12 / 48.0));

        // Pieds du joueur : 24 px sous la position du jeu Java, (8300, 2530).
        private static readonly TilePoint Spawn = FromPixels(8300, 2530 - 24);

        internal static ReachableArea FromSpawn => Area.Value;

        /// <summary>Point que le jeu Java compare à ses cibles : le centre du sprite.</summary>
        private static TilePoint JavaPosition(TilePoint feet) => new TilePoint(feet.X, feet.L + MapCoordinates.ToTiles(24));

        private static TilePoint FromPixels(double x, double y) =>
            new TilePoint(MapCoordinates.ToTiles(x), MapCoordinates.ToTiles(y));

        [TestCase("duc-michel", 8520, 3240)]
        [TestCase("jean-benoit", 1265, 1831)]
        [TestCase("damien", 750, 2550)]
        [TestCase("morgane", 1200, 3145)]
        [TestCase("fostine", 900, 580)]
        [TestCase("pierre", 5300, 4600)]
        [TestCase("marie", 5700, 4250)]
        [TestCase("jean", 8250, 2800)]
        [TestCase("luc", 8400, 2350)]
        [TestCase("paul", 7950, 2600)]
        [TestCase("claude", 5350, 2400)]
        [TestCase("gaspard", 6350, 3000)]
        public void Pnj_Atteignable(string id, double x, double y)
        {
            // Position = coin bas gauche d'un sprite de 96 px ; BUG-21 demande de mesurer depuis les pieds.
            TilePoint corner = FromPixels(x, y);
            TilePoint feet = FromPixels(x + 48, y);

            Assert.That(FromSpawn.Any(feetOfPlayer => JavaPosition(feetOfPlayer).DistanceTo(corner) < InteractionRange), Is.True, id + ", mesure Java");
            Assert.That(FromSpawn.Any(feetOfPlayer => feetOfPlayer.DistanceTo(feet) < InteractionRange), Is.True, id + ", de pieds à pieds");
        }

        [Test]
        public void TableauDeQuetes_Atteignable()
        {
            TilePoint board = FromPixels(2496, 2205);

            Assert.That(FromSpawn.Any(feet => JavaPosition(feet).DistanceTo(board) < InteractionRange), Is.True);
        }

        [Test]
        public void Boutique_Atteignable()
        {
            // Carré d'ouverture SHP-01.
            TilePoint min = FromPixels(1306, 1831);
            TilePoint max = FromPixels(1354, 1879);
            var shop = TileRect.FromBounds(min.X, min.L, max.X, max.L);

            Assert.That(FromSpawn.Any(feet => shop.Contains(JavaPosition(feet))), Is.True);
        }

        /// <summary>
        /// Preuve, et non échantillonnage : avec une boîte rognée d'un demi-pas de chaque côté, tout trajet continu
        /// de la vraie boîte aurait un équivalent sur le réseau. Si le réseau n'atteint pas un lieu, le joueur non plus.
        /// </summary>
        [Test]
        public void Ile_EtBordsDeCarte_HorsDAtteinte()
        {
            const double stepInPixels = 4;
            Footprint trimmed = Footprint.FromPixels(
                -15 + stepInPixels / 2, stepInPixels / 2, 30 - stepInPixels, 20 - stepInPixels);
            var area = new ReachableArea(TmxTestMap.Instance.Collisions, trimmed, Spawn, stepInPixels / 48);
            Zone island = TmxTestMap.Instance.Zones.Zones.Single(zone => zone.Name == "Île");

            string[] zones = area.Positions
                .Select(position => TmxTestMap.Instance.Zones.FindAt(position)?.Name ?? "aucune").Distinct().ToArray();
            double margin = area.Positions
                .Select(position => trimmed.At(position))
                .Min(rect => Math.Min(Math.Min(rect.MinX, rect.MinL), Math.Min(200 - rect.MaxX, 200 - rect.MaxL)));
            TestContext.WriteLine($"{area.Count} positions, marge au bord {margin:0.##} tuiles, zones : {string.Join(", ", zones)}");

            Assert.That(area.Any(feet => island.Contains(feet) || island.Contains(JavaPosition(feet))), Is.False);
            Assert.That(margin, Is.GreaterThan(stepInPixels / 48));
        }

        [Test]
        public void ToutesLesAutresZones_Atteignables()
        {
            string[] reached = FromSpawn.Positions
                .Select(position => TmxTestMap.Instance.Zones.FindAt(position)?.Name).OfType<string>().Distinct().ToArray();

            Assert.That(
                TmxTestMap.Instance.Zones.Zones.Select(zone => zone.Name).Distinct().Except(reached), Is.EqualTo(new[] { "Île" }));
        }
    }
}
