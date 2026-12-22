using NUnit.Framework;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Tests.EditMode.Player
{
    public sealed class InputLatchTests
    {
        [Test]
        public void Press_WaitsForTheNextStepAndIsServedOnce()
        {
            var latch = new InputLatch();
            latch.Push(new PlayerInput(primaryPressed: true, selectedSet: 2));
            latch.Push(new PlayerInput(secondaryPressed: true));

            PlayerInput first = latch.Take();
            PlayerInput second = latch.Take();

            Assert.That(first.PrimaryPressed && first.SecondaryPressed, Is.True);
            Assert.That(first.SelectedSet, Is.EqualTo(2));
            Assert.That(second.PrimaryPressed || second.SecondaryPressed, Is.False);
            Assert.That(second.SelectedSet, Is.Null);
        }

        [Test]
        public void HeldInputs_LastForEveryStep_AndFollowTheLatestFrame()
        {
            var latch = new InputLatch();
            latch.Push(new PlayerInput(new TileVector(1f, 0f), run: true));
            latch.Take();

            Assert.That(latch.Take().Move, Is.EqualTo(new TileVector(1f, 0f)));
            Assert.That(latch.Take().Run, Is.True);

            latch.Push(default);
            Assert.That(latch.Take().Move, Is.EqualTo(TileVector.Zero));
        }

        [Test]
        public void OpeningTheInterface_DropsPendingPresses()
        {
            var latch = new InputLatch();
            latch.Push(new PlayerInput(primaryPressed: true));
            latch.Push(new PlayerInput(interfaceOpen: true));
            latch.Push(default);

            Assert.That(latch.Take().PrimaryPressed, Is.False);
        }
    }
}
