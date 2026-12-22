using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Tests.EditMode.Combat
{
    public sealed class CombatGeometryTests
    {
        [TestCase(-1f, 1f, Facing.Left)]
        [TestCase(-1f, -1f, Facing.Left)]
        [TestCase(1f, 1f, Facing.Right)]
        [TestCase(1f, -1f, Facing.Right)]
        [TestCase(0f, 1f, Facing.Up)]
        [TestCase(0f, -1f, Facing.Down)]
        [TestCase(0.7071f, 0.7072f, Facing.Right)]
        [TestCase(0.05f, 0.99f, Facing.Up)]
        [TestCase(-0.05f, -0.99f, Facing.Down)]
        [TestCase(0.99f, 0.05f, Facing.Right)]
        [TestCase(-0.99f, -0.05f, Facing.Left)]
        [TestCase(0f, 0f, Facing.Up)]
        public void MainAxisWins_HorizontalOnDiagonals_AndRestKeepsTheLastFacing(float x, float y, Facing expected)
        {
            Assert.That(Facing.Up.Turn(new TileVector(x, y)), Is.EqualTo(expected));
        }

        // Hitbox du joueur, pieds en (0, 0) : x de -15 à 15 px, y de 0 à 20 px, centre (0, 10).
        [TestCase(Facing.Up, -40f, 20f, 80f, 40f)]
        [TestCase(Facing.Down, -40f, -40f, 80f, 40f)]
        [TestCase(Facing.Left, -55f, -30f, 40f, 80f)]
        [TestCase(Facing.Right, 15f, -30f, 40f, 80f)]
        public void HitboxStartsAtTheEdgeOfThePlayer(Facing facing, float x, float y, float width, float height)
        {
            var hitbox = facing.HitboxInFront(PlayerMetrics.HitboxAt(TileVector.Zero), 80f / 48f, 40f / 48f);
            Assert.That(hitbox.X * 48f, Is.EqualTo(x).Within(0.001f));
            Assert.That(hitbox.Y * 48f, Is.EqualTo(y).Within(0.001f));
            Assert.That(hitbox.Width * 48f, Is.EqualTo(width).Within(0.001f));
            Assert.That(hitbox.Height * 48f, Is.EqualTo(height).Within(0.001f));
        }

        /// <summary>JOU-04 : autour du centre du sprite, x de -15 à 15 px et y de -24 à -4 px.</summary>
        [Test]
        public void HitboxCoversTheSameGroundAsInTheJavaGame()
        {
            const float spriteX = 8300f, spriteY = 2530f, feetOffset = -24f;
            var hitbox = PlayerMetrics.HitboxAt(new TileVector(spriteX / 48f, (spriteY + feetOffset) / 48f));
            Assert.That(hitbox.X * 48f, Is.EqualTo(spriteX - 15f).Within(0.01f));
            Assert.That(hitbox.Right * 48f, Is.EqualTo(spriteX + 15f).Within(0.01f));
            Assert.That(hitbox.Y * 48f, Is.EqualTo(spriteY - 24f).Within(0.01f));
            Assert.That(hitbox.Top * 48f, Is.EqualTo(spriteY - 4f).Within(0.01f));
        }

        [TestCase(0.5f, 0.5f, 1f, 1f, true)]
        [TestCase(0.25f, 0.25f, 0.5f, 0.5f, true)]
        [TestCase(1f, 0f, 1f, 1f, false)]
        [TestCase(0f, 1f, 1f, 1f, false)]
        [TestCase(2f, 0f, 1f, 1f, false)]
        [TestCase(0.5f, 0.5f, 0f, 0f, false)]
        public void RectangleAgainstRectangle(float x, float y, float width, float height, bool expected)
        {
            var unit = TileRect.FromSize(0f, 0f, 1f, 1f);
            var other = TileRect.FromSize(x, y, width, height);
            Assert.That(unit.Overlaps(other), Is.EqualTo(expected));
            Assert.That(other.Overlaps(unit), Is.EqualTo(expected));
        }

        [TestCase(0.5f, 0.5f, 0.1f, true)]
        [TestCase(1.4f, 0.5f, 0.5f, true)]
        [TestCase(1.5f, 0.5f, 0.5f, false)]
        [TestCase(1.4f, 1.4f, 0.5f, false)]
        [TestCase(1.3f, 1.3f, 0.5f, true)]
        [TestCase(0.5f, 0.5f, 0f, false)]
        public void RectangleAgainstCircle(float x, float y, float radius, bool expected)
        {
            var circle = new TileCircle(new TileVector(x, y), radius);
            Assert.That(TileRect.FromSize(0f, 0f, 1f, 1f).Overlaps(circle), Is.EqualTo(expected));
        }
    }
}
