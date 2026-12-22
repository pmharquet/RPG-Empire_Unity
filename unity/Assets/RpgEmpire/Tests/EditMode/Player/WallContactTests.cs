using System;
using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Tests.EditMode.Player
{
    /// <summary>
    /// Joueur bord à bord avec un mur : le toucher ne bloque pas, le plus petit pas possible dans le mur bloque.
    /// Les bords attendus sont recalculés en simple précision, celle des positions du joueur.
    /// </summary>
    public sealed class WallContactTests
    {
        private const float Pixel = 1f / 48f;

        [TestCase(Facing.Up)]
        [TestCase(Facing.Down)]
        [TestCase(Facing.Left)]
        [TestCase(Facing.Right)]
        public void Player_EdgeToEdgeIsFree_OneStepInsideIsBlocked(Facing side)
        {
            foreach (TileVector feet in FeetAcrossTheMap())
            {
                float left = (float)(feet.X - (15f / 48f));
                float right = (float)(left + (30f / 48f));
                float top = (float)(feet.Y + (20f / 48f));
                float edge = side switch
                {
                    Facing.Up => top,
                    Facing.Down => feet.Y,
                    Facing.Left => left,
                    _ => right,
                };
                float inside = Step(edge, side == Facing.Up || side == Facing.Right ? -1 : 1);

                Assert.That(Wall(side, edge).IsBlocked(PlayerBody.At(feet)), Is.False, $"bord à bord, pieds {feet}");
                Assert.That(Wall(side, inside).IsBlocked(PlayerBody.At(feet)), Is.True, $"un pas dedans, pieds {feet}");
            }
        }

        [Test]
        public void Player_EdgeToEdge_SlidesAlongTheWall()
        {
            foreach (TileVector feet in FeetAcrossTheMap())
            {
                float right = (float)((float)(feet.X - (15f / 48f)) + (30f / 48f));

                TileVector moved = PlayerMotion.Move(
                    feet, new TileVector(3f * Pixel, 5f * Pixel), Wall(Facing.Right, right), Array.Empty<ArrowTarget>());

                Assert.That(moved, Is.EqualTo(new TileVector(feet.X, feet.Y + (5f * Pixel))), $"pieds {feet}");
            }
        }

        /// <summary>Positions en pixels entiers, réparties sur la carte pour parcourir les arrondis.</summary>
        private static IEnumerable<TileVector> FeetAcrossTheMap()
        {
            for (int pixel = 101; pixel < 9500; pixel += 293)
            {
                yield return new TileVector(pixel / 48f, (9600 - pixel) / 48f);
            }
        }

        /// <summary>Mur d'une tuile d'épaisseur, de ce côté du joueur. « face » : son bord tourné vers le joueur.</summary>
        private static MapObstacles Wall(Facing side, float face)
        {
            TileRect wall = side switch
            {
                Facing.Up => TileRect.FromBounds(0, face, 200, face + 1d),
                Facing.Down => TileRect.FromBounds(0, face - 1d, 200, face),
                Facing.Left => TileRect.FromBounds(face - 1d, 0, face, 200),
                _ => TileRect.FromBounds(face, 0, face + 1d, 200),
            };
            return new MapObstacles(new CollisionMap(TileRect.FromBounds(-1, -1, 201, 201), new[] { new RectangleShape(wall) }));
        }

        /// <summary>Flottant positif voisin, à ce nombre de pas.</summary>
        private static float Step(float value, int steps) =>
            BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value) + steps);
    }
}
