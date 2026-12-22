using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Tests.EditMode.Player
{
    public sealed class ReliefGroundTests
    {
        [Test]
        public void FlatGround_HasOneHeight()
        {
            ReliefGround ground = Solve("0000", "0000", "0000");

            Assert.That(ground.HeightAt(new MapPosition(0.1f, 0.1f)), Is.Zero);
            Assert.That(ground.HeightAt(new MapPosition(2.5f, 1.99f)), Is.Zero);
        }

        [Test]
        public void Terrace_IsHigherThanTheFootOfItsCliff()
        {
            // De bas en haut : plaine, falaise de deux tuiles, terrasse.
            ReliefGround ground = Solve("0000", "0000", "||||", "||||", "2222", "2222");

            Assert.That(ground.HeightAt(new MapPosition(1.5f, 1.5f)), Is.Zero);
            Assert.That(ground.HeightAt(new MapPosition(1.5f, 4.5f)), Is.EqualTo(2f));
            Assert.That(ground.HeightAt(new MapPosition(1.5f, 5.9f)), Is.EqualTo(2f));
        }

        [TestCase(59.5f, 0f)]
        [TestCase(60f, 0f)]
        [TestCase(60.25f, 0.25f)]
        [TestCase(62.5f, 2.5f)]
        [TestCase(65.75f, 5.75f)]
        [TestCase(66f, 6f)]
        [TestCase(66.5f, 6f)]
        public void PortStairs_RiseOneTilePerRow(float row, float height)
        {
            // Relevé du Port, à ses vraies coordonnées : l'escalier occupe les colonnes 182 et 183, lignes 60 à 65.
            var levels = new List<string>();
            for (int line = 0; line < 70; line++)
            {
                string stairs = line < 60 ? "0000" : line < 66 ? "#//#" : "6666";
                levels.Add(new string('0', 181) + stairs + "0");
            }

            ReliefGround ground = Solve(levels.ToArray());

            Assert.That(ground.HeightAt(new MapPosition(182f, row)), Is.EqualTo(height).Within(1e-4f));
            Assert.That(ground.HeightAt(new MapPosition(183.9f, row)), Is.EqualTo(height).Within(1e-4f));
        }

        /// <param name="levels">Niveaux relevés, ligne du bas en premier.</param>
        private static ReliefGround Solve(params string[] levels)
        {
            var bare = new ReliefLayer("sol-1", false, levels[0].Length, levels.Length);
            return new ReliefGround(GroundSolver.Solve(new ReliefMap(new[] { bare }), new ReliefSurvey(levels)));
        }
    }
}
