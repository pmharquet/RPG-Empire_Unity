#nullable enable

using NUnit.Framework;
using RpgEmpire.Domain.Dialogue;

namespace RpgEmpire.Tests.EditMode.Dialogue
{
    public sealed class NpcInteractionTests
    {
        private static NpcDefinition Npc(string id, float x) => new NpcDefinition { Id = id, X = x, Y = 20f };

        [TestCase(1.4f, true)]
        [TestCase(1.5f, false)]
        public void Bug21_PorteeIdentiqueDeTousLesCotes(float distance, bool expected)
        {
            var npc = Npc("a", 10f);
            Assert.That(NpcInteraction.IsInReach(npc, 10f - distance, 20f), Is.EqualTo(expected));
            Assert.That(NpcInteraction.IsInReach(npc, 10f + distance, 20f), Is.EqualTo(expected));
            Assert.That(NpcInteraction.IsInReach(npc, 10f, 20f - distance), Is.EqualTo(expected));
            Assert.That(NpcInteraction.IsInReach(npc, 10f, 20f + distance), Is.EqualTo(expected));
        }

        [Test]
        public void FindNearest_ChoisitUnSeulPnj()
        {
            var npcs = new[] { Npc("a", 10f), Npc("b", 11f) };
            Assert.That(NpcInteraction.FindNearest(npcs, 10.8f, 20f)!.Id, Is.EqualTo("b"));
            Assert.That(NpcInteraction.FindNearest(npcs, 15f, 20f), Is.Null);
        }
    }
}
