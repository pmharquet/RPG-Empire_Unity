using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Tiled;

namespace RpgEmpire.Tests.EditMode.Relief
{
    /// <summary>
    /// Rebords de plateau derrière lesquels on passe : on y marche au niveau du bas, mais la tuile montre le plateau.
    /// Dessinée en bas, elle recevait l'ombre de la case voisine : un carré sombre posé sur le plateau.
    /// </summary>
    public sealed class PlateauLedgeTests
    {
        /// <summary>Case, niveau où l'on marche, niveau dessiné ; lus sur l'image de la carte et non calculés.</summary>
        private static readonly object[] Ledges =
        {
            new object[] { 10, 172, 6, 8 }, new object[] { 11, 165, 6, 8 }, new object[] { 25, 163, 6, 9 },
            new object[] { 26, 159, 6, 9 }, new object[] { 43, 158, 6, 8 }, new object[] { 28, 156, 6, 9 },
            new object[] { 31, 155, 6, 9 }, new object[] { 45, 155, 6, 8 }, new object[] { 48, 153, 6, 8 },
            new object[] { 52, 152, 6, 8 }, new object[] { 53, 150, 6, 8 }, new object[] { 10, 140, 6, 8 },
            new object[] { 27, 138, 6, 8 }, new object[] { 29, 137, 6, 8 }, new object[] { 10, 123, 4, 6 },
            new object[] { 11, 118, 4, 6 }, new object[] { 175, 137, 0, 2 }, new object[] { 178, 136, 0, 2 },
            new object[] { 178, 117, 0, 2 },

            // Dessus des trois arches, où l'on passe dessous.
            new object[] { 35, 153, 6, 9 }, new object[] { 182, 117, 0, 2 }, new object[] { 183, 134, 0, 2 },
        };

        /// <summary>Créneaux en biais de la cour du château : personne n'y marche.</summary>
        private static readonly object[] Battlements =
        {
            new object[] { 180, 69, 0, 6 }, new object[] { 181, 68, 0, 6 },
        };

        [TestCaseSource(nameof(Ledges))]
        [TestCaseSource(nameof(Battlements))]
        public void LedgeIsDrawnOnThePlateauAndWalkedBelow(int x, int line, int walked, int drawn)
        {
            GameMap game = GameMap.Instance;
            int layer = Enumerable.Range(0, game.Map.Layers.Count)
                .Last(i => game.Map.Layers[i][x, line].Definition?.Kind == TileKind.Top);

            Assert.That(game.Surfaces[layer, x, line], Is.EqualTo(TileSurface.Flat(drawn)));
            Assert.That(game.Ground.HeightAt(x + 0.5, line + 0.5), Is.EqualTo(walked).Within(0.01f));
            Assert.That(
                game.Surfaces.Ledges.Where(ledge => ledge.X == x && ledge.Line == line)
                    .Select(ledge => (ledge.WalkedLevel, ledge.DrawnLevel)),
                Is.EqualTo(new[] { ((float)walked, (float)drawn) }));
        }

        /// <summary>Largeur des trois arches de la carte, lue sur l'image.</summary>
        [Test]
        public void OnlyLedgesOverAPassageAreArches()
        {
            Assert.That(
                GameMap.Instance.Surfaces.Ledges.Where(ledge => ledge.IsArch).GroupBy(ledge => ledge.Line)
                    .Select(row => (row.Key, row.Min(ledge => ledge.X), row.Max(ledge => ledge.X))),
                Is.EqualTo(new[]
                {
                    (117, 181, 183), (118, 181, 183), (134, 181, 184), (135, 181, 184), (136, 181, 184), (153, 34, 36), (154, 34, 36),
                }));
        }

        [TestCaseSource(nameof(Ledges))]
        public void CharactersStayBehindTheLedge(int x, int line, int walked, int drawn)
        {
            GameMap game = GameMap.Instance;
            List<TiledVector> points = game.WalkablePoints(new View(x, line, 1, 1), 6, 1);
            bool arch = game.Surfaces.Ledges.Any(ledge => ledge.X == x && ledge.Line == line && ledge.IsArch);
            Assert.That(points, Is.Not.Empty);
            foreach (TiledVector feet in points)
            {
                CharacterCheck check = CharacterCheck.Run(
                    game.Map, game.Ground, game.Blocks, new View(x - 2, line - 1, 5, 5), game.Texel, DepthMode.Offsets,
                    new Sprite(feet.X, feet.Y, 2.67, 2.7, 0.8));

                Assert.That(arch || check.VisiblePixels > 0, "seule une arche peut cacher tout le personnage");
                Assert.That(check.WrongPixels, Is.Zero, $"pieds en ({feet.X:0.00}, {feet.Y:0.00})");
            }
        }

        [Test]
        public void WhatIsPaintedOnTheLedgeStandsOnThePlateau()
        {
            ReliefSurfaces surfaces = Build(
                new[] { "0000", "2000", "2200" }, ("sol", "..../..../.e.."), ("^deco", "____/_]__/____"),
                ("^toit", "____/_p__/____"));

            Assert.That(surfaces[0, 1, 1], Is.EqualTo(TileSurface.Flat(0)));
            Assert.That(surfaces[1, 1, 1], Is.EqualTo(TileSurface.Flat(2)));
            Assert.That(surfaces[2, 1, 1], Is.EqualTo(TileSurface.Slope(2, 3)));
            Assert.That(surfaces.Ground.HeightAt(1.5, 1.5), Is.Zero);
        }

        [Test]
        public void LedgeKeepsItsLevelOverAnArch()
        {
            ReliefSurfaces surfaces = Build(
                new[] { "0000", "0000", "2002" }, ("sol", "..../..../...."), ("^deco", "____/nnnn/____"));

            Assert.That(
                Enumerable.Range(0, 4).Select(x => surfaces[1, x, 1]), Is.All.EqualTo(TileSurface.Flat(2)));
            Assert.That(
                surfaces.Ledges.Select(ledge => (ledge.X, ledge.Line, ledge.IsArch)),
                Is.EqualTo(new[] { (0, 1, false), (1, 1, true), (2, 1, true), (3, 1, false) }));
        }

        [Test]
        public void LedgePaintedUnderCharactersIsRaisedToo()
        {
            ReliefSurfaces surfaces = Build(new[] { "000", "200", "220" }, ("sol", ".../.]./.e."));

            Assert.That(surfaces[0, 1, 1], Is.EqualTo(TileSurface.Flat(2)));
            Assert.That(surfaces[0, 2, 1], Is.EqualTo(TileSurface.Flat(0)));
            Assert.That(surfaces.Ground.HeightAt(1.5, 1.5), Is.Zero);
        }

        /// <summary>Le plateau d'à côté finit par son propre liseré : ce n'est pas celui de la case.</summary>
        [Test]
        public void LedgeIgnoresAPlateauBehindAnotherLedge()
        {
            ReliefSurfaces surfaces = Build(new[] { "000", "032" }, ("sol", ".../.o."), ("^deco", "___/n__"));

            Assert.That(surfaces[1, 0, 0], Is.EqualTo(TileSurface.Flat(0)));
            Assert.That(surfaces.Ledges, Is.Empty);
        }

        /// <summary>Niveaux dessinés comme les calques, première ligne en haut ; le relevé commence par le bas.</summary>
        private static ReliefSurfaces Build(string[] levels, params (string Name, string Rows)[] layers)
        {
            ReliefMap map = SyntheticMap.Parse(layers);
            return ReliefSurfaces.Build(map, GroundSolver.Solve(map, new ReliefSurvey(levels.Reverse().ToList())));
        }
    }
}
