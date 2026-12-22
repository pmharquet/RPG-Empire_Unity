using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Tests.EditMode.Relief
{
    public sealed class GroundSolverTests
    {
        private static GroundRelief Solve(string rows) => GroundSolver.Solve(SyntheticMap.Parse(("sol", rows)));

        [Test]
        public void ColumnOfCliffTilesRaisesThePlateau()
        {
            GroundRelief ground = Solve("...../...../#####/#####/...../...../.....");

            Assert.That(ground[2, 0], Is.EqualTo(TileSurface.Flat(0)));
            Assert.That(ground[2, 3], Is.EqualTo(TileSurface.Slope(0, 1)));
            Assert.That(ground[2, 4], Is.EqualTo(TileSurface.Slope(1, 2)));
            Assert.That(ground[2, 6], Is.EqualTo(TileSurface.Flat(2)));
            Assert.That(ground.Conflicts, Is.Empty);
        }

        [Test]
        public void LedgesCloseAPlateauWithoutConflict()
        {
            GroundRelief ground = Solve(
                "......../......../..[nn]../..o..e../..####../..####../......../......../........");

            Assert.That(ground[3, 5].Lowest, Is.EqualTo(2));
            Assert.That(ground[2, 6].Lowest, Is.EqualTo(2));
            Assert.That(ground[1, 5].Lowest, Is.EqualTo(0));
            Assert.That(ground[3, 7].Lowest, Is.EqualTo(0));
            Assert.That(ground.Conflicts, Is.Empty);
        }

        [Test]
        public void LedgeWithoutCliffStaysLevel()
        {
            GroundRelief ground = Solve("...../.onn./.o.../...../.....");

            Assert.That(ground.Conflicts, Is.Empty);
            Assert.That(ground[2, 2].Highest, Is.EqualTo(0));
            Assert.That(ground[1, 3].Highest, Is.EqualTo(0));
        }

        [Test]
        public void StairsSpreadTheRiseOfTheNeighboringCliff()
        {
            GroundRelief ground = Solve("....../....../##ss##/##ss##/....../......");

            Assert.That(ground[2, 2], Is.EqualTo(TileSurface.Slope(0, 1)));
            Assert.That(ground[2, 3], Is.EqualTo(TileSurface.Slope(1, 2)));
            Assert.That(ground.HeightAt(2.5, 2.5), Is.EqualTo(0.5f));
            Assert.That(ground.HeightAt(2.5, 3.999), Is.EqualTo(2).Within(0.01));
            Assert.That(ground.Conflicts, Is.Empty);
        }

        [Test]
        public void StairsAloneClimbAtFortyFiveDegrees()
        {
            GroundRelief ground = Solve(".../sss/sss/sss/sss/.../...");

            Assert.That(ground[1, 2], Is.EqualTo(TileSurface.Slope(0, 0.5f)));
            Assert.That(ground[1, 6].Lowest, Is.EqualTo(2));
        }

        [Test]
        public void ContradictionIsListedAndTheMajorityWins()
        {
            // Deux falaises de 2 et une de 3 entre les mêmes sols.
            const string rows = ".........../.........../###########/###########/...#......./.........../...........";
            GroundRelief ground = Solve(rows);
            GroundRelief again = Solve(rows);

            Assert.That(ground[0, 6].Lowest - ground[0, 0].Lowest, Is.EqualTo(2));
            ReliefConflict conflict = ground.Conflicts.Single();
            Assert.That(
                (conflict.Kind, conflict.X, conflict.Line, conflict.Expected, conflict.Actual),
                Is.EqualTo((ConflictKind.StepMismatch, 3, 2, 3, 2)));
            Assert.That(again.Conflicts, Is.EqualTo(ground.Conflicts));
        }

        [Test]
        public void CliffThatEndsInOpenGroundLeavesASeam()
        {
            GroundRelief ground = Solve(
                "............/............/########..../########..../............/............");

            Assert.That(ground.Conflicts, Is.Not.Empty);
            Assert.That(ground[0, 5].Lowest - ground[0, 0].Lowest, Is.EqualTo(2));
        }

        [Test]
        public void NarrowFlankJoinsBothSides()
        {
            GroundRelief ground = Solve(
                "....#..../....#..../....#..../....#..../#####..../#####..../........./.........");

            Assert.That(ground[0, 5].Lowest, Is.EqualTo(2));
            Assert.That(ground[4, 6], Is.EqualTo(new TileSurface(2, 2, 0, 0)));
        }

        [Test]
        public void GroundUnderARoofIgnoresTheWallHeight()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "......./......./......./......./......./......."),
                ("mur", "_______/_______/_______/_WWWWW_/_WWWWW_/_______"),
                ("^toit", "_______/_RRRRR_/_RRRRR_/_______/_______/_______"));
            GroundRelief ground = GroundSolver.Solve(map);

            Assert.That(ground.Conflicts, Is.Empty);
            Assert.That(ground[3, 3].Lowest, Is.EqualTo(0));
            ReliefSurfaces surfaces = ReliefSurfaces.Build(map, ground);
            Assert.That(surfaces[2, 3, 3], Is.EqualTo(TileSurface.Slope(2, 2.5f)));
            Assert.That(surfaces[2, 3, 4], Is.EqualTo(TileSurface.Slope(2.5f, 3)));
        }

        /// <summary>
        /// Un coin du plateau passe devant la falaise. Le sol d'à côté est plus bas de la hauteur peinte : c'est une
        /// face, posée depuis le haut. Sinon, c'est le flanc qui relie les deux niveaux.
        /// </summary>
        [TestCase(0)]
        [TestCase(1)]
        public void CliffWhoseFootIsHiddenHangsFromItsPlateau(int right)
        {
            ReliefMap map = SyntheticMap.Parse(("sol", ".../.#./.#./..."));
            var survey = new ReliefSurvey(new[] { "22" + right, "2|" + right, "2|" + right, "22" + right });

            GroundRelief ground = GroundSolver.Solve(map, survey);

            Assert.That(
                new[] { ground[1, 1], ground[1, 2] },
                Is.EqualTo(right == 0
                    ? new[] { TileSurface.Slope(0, 1), TileSurface.Slope(1, 2) }
                    : new[] { new TileSurface(2, 2, 1, 1), new TileSurface(2, 2, 1, 1) }));
            Assert.That(ground[1, 3], Is.EqualTo(TileSurface.Flat(2)));
        }

        [Test]
        public void SurveyPrevailsAndTheSolverFillsTheGaps()
        {
            // Falaise d'une seule tuile, relevée à trois niveaux ; la ligne du haut n'est pas relevée.
            ReliefMap map = SyntheticMap.Parse(("sol", "~~~/.../###/.../..."));
            GroundRelief ground = GroundSolver.Solve(map, new ReliefSurvey(new[] { "000", "000", "|||", "333", "???" }));

            Assert.That(ground[1, 1].Lowest, Is.EqualTo(0));
            Assert.That(ground[1, 2], Is.EqualTo(TileSurface.Slope(0, 1)));
            Assert.That(ground[1, 3].Lowest, Is.EqualTo(3));
            Assert.That(ground[1, 4].Lowest, Is.EqualTo(2.75f), "eau en léger creux");
            Assert.That(
                ground.Conflicts.Select(conflict => (conflict.Kind, conflict.Expected, conflict.Actual)),
                Is.EqualTo(Enumerable.Repeat((ConflictKind.StepMismatch, 1, 3), 3)));
        }

        [Test]
        public void SurveyedRampDescendsNorthward()
        {
            ReliefMap map = SyntheticMap.Parse(("sol", ".../.../.../..."));
            GroundRelief ground = GroundSolver.Solve(map, new ReliefSurvey(new[] { "333", "///", "///", "111" }));

            Assert.That(ground[1, 1], Is.EqualTo(TileSurface.Slope(3, 2)));
            Assert.That(ground[1, 2], Is.EqualTo(TileSurface.Slope(2, 1)));
        }

        [Test]
        public void PaintedObjectStandsOnItsFootLineAcrossLayers()
        {
            ReliefMap map = SyntheticMap.Parse(
                ("sol", "..../..../..../...."), ("deco", "____/____/_p__/____"), ("^toit", "_cc_/_cc_/____/____"));
            PaintedObjectTile Painted(int x, int line, char symbol) =>
                new PaintedObjectTile(x, line, SyntheticMap.TilesetOf(symbol), symbol);
            var tree = new PaintedObject(1, false, new[]
            {
                Painted(1, 1, 'p'), Painted(1, 2, 'c'), Painted(2, 2, 'c'), Painted(1, 3, 'c'), Painted(2, 3, 'c'),
            });
            ReliefSurfaces surfaces = ReliefSurfaces.Build(map, GroundSolver.Solve(map), new[] { tree });

            Assert.That(surfaces[1, 1, 1], Is.EqualTo(TileSurface.Slope(0, 1)));
            Assert.That(surfaces[2, 2, 2], Is.EqualTo(TileSurface.Slope(1, 2)));
            Assert.That(surfaces[2, 2, 3], Is.EqualTo(TileSurface.Slope(2, 3)));
        }
    }
}
