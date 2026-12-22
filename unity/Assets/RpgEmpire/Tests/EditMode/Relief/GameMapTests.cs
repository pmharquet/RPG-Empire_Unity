using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Tiled;

namespace RpgEmpire.Tests.EditMode.Relief
{
    /// <summary>Contrôles sur la vraie carte : image, personnages et hauteurs.</summary>
    public sealed class GameMapTests
    {
        private static readonly object[] Zones =
        {
            new object[] { "port, zone de validation", 164, 48, 24, 26 },
            new object[] { "ville", 0, 20, 20, 12 },
            new object[] { "ville, rempart sud", 34, 8, 20, 18 },
            new object[] { "cathédrale", 8, 52, 20, 18 },
            new object[] { "champs", 78, 40, 20, 12 },
            new object[] { "cimetière et tour ouest", 18, 56, 20, 24 },
            new object[] { "village", 90, 82, 20, 20 },
            new object[] { "plaine", 126, 50, 20, 12 },
            new object[] { "île", 165, 20, 20, 12 },
            new object[] { "forêt", 84, 118, 20, 14 },
            new object[] { "forêt sanglante", 168, 98, 20, 14 },
            new object[] { "forêt interdite", 100, 155, 20, 14 },
            new object[] { "forêt interdite, bord du voile", 75, 159, 24, 20 },
            new object[] { "voile sous d'autres tuiles", 165, 138, 20, 18 },
            new object[] { "arbre géant", 178, 180, 20, 18 },
            new object[] { "montagne, cascade", 45, 138, 22, 14 },
            new object[] { "montagne, fosse", 30, 164, 20, 16 },
            new object[] { "tour noire", 12, 98, 20, 20 },
        };

        private GameMap game;

        [OneTimeSetUp]
        public void Load() => game = GameMap.Instance;

        [TestCaseSource(nameof(Zones))]
        public void MeshShowsExactlyThePaintedLayers(string name, int x, int line, int width, int height)
        {
            var view = new View(x, line, width, height);
            foreach (int frame in new[] { 0, 1 })
            {
                uint[] expected = LayerComposer.Compose(game.Map, view, game.Texel, frame);
                foreach (DepthMode mode in new[] { DepthMode.Positions, DepthMode.Offsets })
                {
                    uint[] actual = SoftwareRasterizer.Render(game.Blocks, view, game.Texel, mode, frame);
                    Assert.That(Pixels.CountDifferences(expected, actual), Is.Zero, $"frame {frame}, {mode}");
                }
            }
        }

        [TestCaseSource(nameof(Zones))]
        public void CharactersAreOrderedAsInTheOriginal(string name, int x, int line, int width, int height)
        {
            List<TiledVector> points = game.WalkablePoints(new View(x, line, width, height), 12, 1);
            Assert.That(points, Is.Not.Empty);
            foreach (TiledVector feet in points)
            {
                var view = new View((int)feet.X - 2, (int)feet.Y - 1, 5, 5);
                CharacterCheck check = CharacterCheck.Run(
                    game.Map, game.Ground, game.Blocks, view, game.Texel, DepthMode.Offsets,
                    new Sprite(feet.X, feet.Y, 2.67, 2.7, 0.8));
                Assert.That(check.WrongPixels, Is.Zero, $"pieds en ({feet.X:0.00}, {feet.Y:0.00})");
            }
        }

        [Test]
        public void EveryTileIsClassified() => Assert.That(game.Unclassified, Is.Empty);

        /// <summary>L'ombre ovale des personnages se dessine entre les deux côtés.</summary>
        [Test]
        public void BlendedPartsAreRankedFromBelowToAboveCharacters()
        {
            Assert.That(
                game.Blocks.Count(block => block.Parts.Count(part => part.Blended && part.AboveCharacters) > 0
                    && block.Parts.Count(part => part.Blended && !part.AboveCharacters) > 0),
                Is.GreaterThan(0), "blocs qui ont les deux côtés");
            foreach (ReliefMeshBlock block in game.Blocks)
            {
                List<ReliefMeshPart> blended = block.Parts.Where(part => part.Blended).ToList();

                Assert.That(blended.Select(part => part.Layer), Is.EqualTo(Enumerable.Range(0, blended.Count)));
                Assert.That(blended.Select(part => part.AboveCharacters), Is.Ordered);
            }
        }

        [Test]
        public void SurveyedLevelsAreKept()
        {
            int known = 0;
            for (int cell = 0; cell < game.Map.Width * game.Map.Height; cell++)
            {
                int x = cell % game.Map.Width;
                int line = cell / game.Map.Width;
                if (game.Survey.LevelAt(x, line) is int level)
                {
                    known++;
                    Assert.That(game.Ground[x, line].Highest, Is.EqualTo(level).Within(0.25), $"({x}, {line})");
                }
            }

            Assert.That(known, Is.GreaterThan(30000));
        }

        [Test]
        public void ReliableCliffsRiseByTheirPaintedHeight()
        {
            List<JToken> cliffs = game.Data["falaises"]
                .Where(cliff => (bool)cliff["fiable"] && (string)cliff["type"] == "falaise").ToList();
            Assert.That(cliffs.Count, Is.GreaterThan(50));
            foreach (JToken cliff in cliffs)
            {
                for (int x = (int)cliff["x0"]; x <= (int)cliff["x1"]; x++)
                {
                    TileSurface foot = game.Ground[x, (int)cliff["pied"]];
                    TileSurface head = game.Ground[x, (int)cliff["pied"] + (int)cliff["hauteurDessinee"] - 1];
                    Assert.That(foot.BottomLeft, Is.EqualTo((float)cliff["niveauBas"]).Within(0.25), $"{cliff}");
                    Assert.That(head.TopLeft, Is.EqualTo((float)cliff["niveauHaut"]).Within(0.25), $"{cliff}");
                }
            }
        }

        /// <summary>Six lignes pour six niveaux : z reste constant et les pieds montent d'autant que L.</summary>
        [Test]
        public void CastleStairsClimbStraightUpAndMeetBothFloors([Values(182, 183)] int x)
        {
            for (int step = 0; step <= 48; step++)
            {
                double line = 60 + step / 8.0;
                Assert.That(game.Ground.HeightAt(x + 0.5, line), Is.EqualTo((float)(line - 60)), $"L = {line}");
            }

            Assert.That(game.Ground[x, 59], Is.EqualTo(TileSurface.Flat(0)));
            Assert.That(game.Ground[x, 60].BottomLeft, Is.EqualTo(game.Ground[x, 59].TopLeft));
            Assert.That(game.Ground[x, 65].TopRight, Is.EqualTo(game.Ground[x, 66].BottomRight));
            Assert.That(game.Ground[x, 66], Is.EqualTo(TileSurface.Flat(6)));
        }
    }
}
