using System;
using NUnit.Framework;
using RpgEmpire.Domain.Quests;

namespace RpgEmpire.Tests.EditMode.Quests
{
    public sealed class QuestDefinitionTests
    {
        [TestCase(null!, 1)]
        [TestCase(" ", 1)]
        [TestCase("rabbit", 0)]
        [TestCase("rabbit", -1)]
        public void ObjectiveAndReward_RejectInvalidValues(string id, int count)
        {
            Assert.That(() => QuestObjective.KillMonsters(id, count), Throws.InstanceOf<ArgumentException>());
            Assert.That(() => new QuestReward(id, count), Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void Objective_RejectsUnknownKind()
        {
            Assert.That(
                () => new QuestObjective((QuestObjectiveKind)9, "rabbit", 1),
                Throws.InstanceOf<ArgumentException>());
        }

        [Test]
        public void Place_ComparesByValue()
        {
            Assert.That(QuestPlace.Npc("damien"), Is.EqualTo(QuestPlace.Npc("damien")));
            Assert.That(QuestPlace.Npc("damien").GetHashCode(), Is.EqualTo(QuestPlace.Npc("damien").GetHashCode()));
            Assert.That(QuestPlace.Npc("damien"), Is.Not.EqualTo(QuestPlace.Npc("morgane")));
            Assert.That(QuestPlace.Npc("damien"), Is.Not.EqualTo(QuestPlace.Board));
            Assert.That(QuestPlace.Board.Equals(null), Is.False);
        }

        [Test]
        public void Place_RejectsInconsistentNpc()
        {
            Assert.That(() => QuestPlace.Npc(null!), Throws.ArgumentException);
            Assert.That(() => new QuestPlace(QuestPlaceKind.Board, "damien"), Throws.ArgumentException);
        }

        [Test]
        public void Definition_RejectsInvalidValues()
        {
            QuestObjective objective = QuestObjective.KillMonsters("rabbit", 1);
            Assert.That(() => QuestFixtures.Quest(0, objective, 1), Throws.InstanceOf<ArgumentException>());
            Assert.That(() => QuestFixtures.Quest(1, null!, 1), Throws.ArgumentNullException);
        }

        [Test]
        public void Catalog_RejectsDuplicateAndNull()
        {
            QuestDefinition quest = QuestFixtures.Quest(1, QuestObjective.KillMonsters("rabbit", 1), 1);
            Assert.That(() => new QuestCatalog(new[] { quest, quest }), Throws.ArgumentException);
            Assert.That(() => new QuestCatalog(new QuestDefinition[] { null! }), Throws.ArgumentException);
        }
    }
}
