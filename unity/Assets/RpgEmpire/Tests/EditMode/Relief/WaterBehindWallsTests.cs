using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Tests.EditMode.Relief
{
    /// <summary>
    /// Eau peinte dans une case de mur. Dressée avec le mur, elle sortait de l'ombre que reçoit l'eau voisine : un
    /// rectangle clair entre les créneaux.
    /// </summary>
    public sealed class WaterBehindWallsTests
    {
        /// <summary>Case, niveau de l'eau voisine ; lus sur l'image de la carte et dans le relevé.</summary>
        [TestCase(177, 70, -0.25f, TestName = "créneaux du château, ouest")]
        [TestCase(178, 70, -0.25f, TestName = "créneaux du château, milieu")]
        [TestCase(179, 70, -0.25f, TestName = "créneaux du château, est")]
        [TestCase(176, 73, -0.25f, TestName = "tour du château")]
        [TestCase(27, 20, -1f, TestName = "parapet du canal")]
        public void WaterStaysAtItsLevelInAWallOfTheGameMap(int x, int line, float level)
        {
            GameMap game = GameMap.Instance;
            int[] water = Enumerable.Range(0, 3)
                .Where(layer => game.Map.Layers[layer][x, line].Definition?.Kind == TileKind.Water).ToArray();

            Assert.That(water, Is.Not.Empty);
            Assert.That(water.Select(layer => game.Surfaces[layer, x, line]), Is.All.EqualTo(TileSurface.Flat(level)));
            Assert.That(game.Ground[x, line].IsUpright, "le mur, lui, ne bouge pas");
        }

        /// <summary>Le mur du quai part du niveau de l'eau : à plat, elle passerait derrière lui.</summary>
        [TestCase(36, 28)]
        [TestCase(27, 17)]
        public void WaterAtTheFootOfAQuayStaysOnTheWall(int x, int line)
        {
            GameMap game = GameMap.Instance;

            Assert.That(game.Map.Layers[0][x, line].Definition.Kind, Is.EqualTo(TileKind.Water));
            Assert.That(game.Surfaces[0, x, line].IsUpright);
            Assert.That(game.Surfaces[0, x, line].Lowest, Is.EqualTo(-1f));
        }

        [Test]
        public void OnlyTheWaterLeavesTheWall()
        {
            ReliefSurfaces surfaces = Build(("sol-1", "~~~/~~~/..."), ("sol-2", "___/~~~/___"), ("mur", "___/ww_/___"));

            foreach (int layer in new[] { 0, 1 })
            {
                Assert.That(
                    Enumerable.Range(0, 3).Select(x => surfaces[layer, x, 1]), Is.All.EqualTo(TileSurface.Flat(-0.25f)));
            }

            Assert.That(surfaces[2, 0, 1], Is.EqualTo(surfaces.Ground[0, 1]));
            Assert.That(surfaces.Ground[0, 1], Is.EqualTo(TileSurface.Slope(2, 3)));
        }

        [Test]
        public void WaterPaintedOverTheWallStaysOnIt()
        {
            ReliefSurfaces surfaces = Build(("sol-1", "~~~/WWW/..."), ("sol-2", "___/~~~/___"));

            Assert.That(surfaces[1, 1, 1], Is.EqualTo(surfaces.Ground[1, 1]));
        }

        /// <summary>De haut en bas : l'eau à 0, un mur, une terrasse à 2.</summary>
        private static ReliefSurfaces Build(params (string Name, string Rows)[] layers)
        {
            ReliefMap map = SyntheticMap.Parse(layers);
            return ReliefSurfaces.Build(map, GroundSolver.Solve(map, new ReliefSurvey(new[] { "222", "###", "000" })));
        }
    }
}
