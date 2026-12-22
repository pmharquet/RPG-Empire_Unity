using System;
using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Tests.EditMode.Player
{
    public sealed class PlayerPlacementTests
    {
        [TestCase(3.125f, 60)]
        [TestCase(3.125f, 144)]
        [TestCase(6.25f, 75)]
        public void PlayerNeverShakesUnderThePixelAlignedCamera(float speed, int framesPerSecond)
        {
            var clock = new FixedStepClock();
            var previous = new TileVector(172.9167f, 52.2083f);
            TileVector current = previous;
            var move = new TileVector(speed, speed) * (0.70710678f * FixedStepClock.StepSeconds);
            float lastX = float.MinValue;

            for (int frame = 0; frame < framesPerSecond * 5; frame++)
            {
                for (int steps = clock.Advance(1f / framesPerSecond); steps > 0; steps--)
                {
                    previous = current;
                    current += move;
                }

                MapPosition feet = PlayerPlacement.OnPixelGrid(previous + ((current - previous) * clock.Alpha));
                MapPosition camera = PlayerPlacement.CameraFocus(feet).SnappedToPixel();

                Assert.That((camera.X - feet.X) * 48f, Is.EqualTo(0f).Within(0.01f));
                Assert.That((camera.Row - feet.Row) * 48f, Is.EqualTo(24f).Within(0.01f));
                Assert.That(feet.X, Is.GreaterThanOrEqualTo(lastX), "jamais de retour en arrière");
                lastX = feet.X;
            }
        }

        [Test]
        public void Arrow_IsDrawnAtTheHeightOfTheSpriteCenter()
        {
            var feet = new TileVector(10f, 10f);
            TileVector origin = Facing.Right.FrontEdge(PlayerBody.At(feet));

            MapPosition below = PlayerPlacement.OnPixelGrid(origin);

            float center = PlayerPlacement.CameraFocus(PlayerPlacement.OnPixelGrid(feet)).Row;
            Assert.That(below.Row + PlayerPlacement.ArrowHeight, Is.EqualTo(center).Within(1e-3f));
            Assert.That(MathF.Abs((below.X * 48f) - MathF.Round(below.X * 48f)), Is.LessThan(0.01f));
        }
    }
}
