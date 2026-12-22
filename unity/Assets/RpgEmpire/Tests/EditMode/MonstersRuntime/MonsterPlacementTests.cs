using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.MonstersRuntime
{
    public sealed class MonsterPlacementTests
    {
        private static readonly MapPosition Feet = new MapPosition(50f, 80f);
        private static readonly Vector2 FeetOffset = new Vector2(0.6875f, 0.291667f);

        [TestCase(0f, 0)]
        [TestCase(1.5f, 0)]
        [TestCase(1.5f, MonsterPlacement.Ranks - 1)]
        public void HealthBar_IsWhereTheJavaGameDrewIt(float ground, int rank)
        {
            var java = new Vector2(Feet.X, Feet.Row) - FeetOffset;
            Vector3 body = MonsterPlacement.Body(Feet, ground, rank);

            Assert.That(body.y, Is.EqualTo(ground), "l'origine est à la hauteur du sol");
            AssertPixels(body, new Vector2(Feet.X, Feet.Row), 0f, 0f);
            AssertPixels(body + MonsterPlacement.Frame(FeetOffset, ground, rank), java, 8.25f, 80f);
            AssertPixels(body + MonsterPlacement.Gauge(FeetOffset, ground, rank), java, 24.125f, 85f);
        }

        [TestCase(0f)]
        [TestCase(1.5f)]
        public void Levels_KeepTheBarOverEveryone(float ground)
        {
            float below = DepthOrder.CharacterLevel + DepthOrder.MaxAboveFeet;
            for (int rank = 0; rank < MonsterPlacement.Ranks; rank++)
            {
                float feet = MonsterPlacement.Body(Feet, ground, rank).y;
                float frame = feet + MonsterPlacement.Frame(FeetOffset, ground, rank).y;
                float gauge = feet + MonsterPlacement.Gauge(FeetOffset, ground, rank).y;

                Assert.That(frame, Is.GreaterThan(below), $"fond {rank}");
                Assert.That(gauge, Is.GreaterThan(frame), $"jauge {rank}");
                below = gauge;
            }

            Assert.That(below, Is.LessThan(DepthOrder.AboveCharactersLevel));
        }

        // Le shader déduit l'ordre de y + z, en simple précision : l'écart entre deux rangs doit y survivre partout.
        [Test]
        public void SameFeetLine_EachRankIsInFrontOfThePreviousOneButBehindNpcs(
            [Values(0.5f, 80f, 191.9792f)] float row, [Values(0f, 1.5f, 2.3f)] float ground)
        {
            var feet = new MapPosition(50f, row);
            float first = Line(MonsterPlacement.Body(feet, ground, 0));
            float previous = first;
            for (int rank = 1; rank < MonsterPlacement.Ranks; rank++)
            {
                float line = Line(MonsterPlacement.Body(feet, ground, rank));
                Assert.That(line, Is.LessThan(previous), $"rang {rank}");
                previous = line;
            }

            Assert.That(first - previous, Is.LessThan(DepthOrder.NpcBias));
            Assert.That(Line(MonsterPlacement.Body(feet, ground, 1000)), Is.EqualTo(previous), "au-delà du dernier rang");
        }

        private static float Line(Vector3 body) => body.y + body.z;

        private static void AssertPixels(Vector3 point, Vector2 origin, float x, float y)
        {
            Vector2 pixels = (OnImage(point) - origin) * MapPosition.PixelsPerTile;
            Assert.That(pixels.x, Is.EqualTo(x).Within(0.05f));
            Assert.That(pixels.y, Is.EqualTo(y).Within(0.05f));
        }

        /// <summary>Un point (x, y, z) s'affiche en (x, y + z), quelle que soit sa hauteur.</summary>
        private static Vector2 OnImage(Vector3 world) => new Vector2(world.x, world.y + world.z);
    }
}
