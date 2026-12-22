using System;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Save;

namespace RpgEmpire.Tests.EditMode.Save
{
    public sealed class NewGameTests
    {
        [Test]
        public void Create_DonneLEtatDeDepart()
        {
            var id = Guid.NewGuid();
            var data = NewGame.Create("Aria", id, NewGameTestData.Create(), NewGameTestData.Catalog);

            Assert.That(data.Version, Is.EqualTo(SaveData.CurrentVersion));
            Assert.That(data.PlayerId, Is.EqualTo(id.ToString()));
            Assert.That(data.PlayerName, Is.EqualTo("Aria"));
            Assert.That(data.Position.X, Is.EqualTo(172.9167f).Within(0.001f));
            Assert.That(data.Position.Line, Is.EqualTo(52.2083f).Within(0.001f));
            Assert.That(data.Facing, Is.EqualTo("down"));
            Assert.That(data.Health, Is.EqualTo(100));
            Assert.That(data.MaxHealth, Is.EqualTo(100));
            Assert.That(data.WeaponSet, Is.EqualTo(1));
            Assert.That(
                data.Inventory.Select(item => item.ItemId + ":" + item.Quantity),
                Is.EqualTo(new[] { "piece-astrale:150", "boeuf:3", "potion:1" }));
            Assert.That(data.Quests.Select(quest => quest.QuestId), Is.EqualTo(Enumerable.Range(1, 8)));
            Assert.That(data.Quests.All(quest => quest.State == "available" && quest.Progress == 0), Is.True);
            Assert.That(data.Herbs, Is.Empty);
            Assert.That(data.TimeOfDay, Is.EqualTo(0.375f));
            Assert.That(data.PlayTimeSeconds, Is.Zero);
        }

        [Test]
        public void Create_NeGardeRienDeLaPartiePrecedente()
        {
            var start = NewGameTestData.Create();
            var first = NewGame.Create("Aria", Guid.NewGuid(), start, NewGameTestData.Catalog);
            first.Inventory[0].Quantity = 9999;
            first.Quests[0].State = SaveQuestState.Completed;
            first.Position.X = 1f;

            var second = NewGame.Create("Bran", Guid.NewGuid(), start, NewGameTestData.Catalog);

            Assert.That(second.Inventory[0].Quantity, Is.EqualTo(150));
            Assert.That(second.Quests[0].State, Is.EqualTo(SaveQuestState.Available));
            Assert.That(second.Position.X, Is.GreaterThan(100f));
        }

        [Test]
        public void Create_PrendLInventaireDesDonnees()
        {
            var start = new NewGameData { Inventory = { new SaveItem { ItemId = "porc", Quantity = 7 } } };

            var data = NewGame.Create("Aria", Guid.NewGuid(), start, NewGameTestData.Catalog);

            Assert.That(data.Inventory.Select(item => item.ItemId + ":" + item.Quantity), Is.EqualTo(new[] { "porc:7" }));
        }

        [Test]
        public void Create_EstValideSansReparation()
        {
            var data = NewGame.Create("Aria", Guid.NewGuid(), NewGameTestData.Create(), NewGameTestData.Catalog);

            var result = new SaveValidator(NewGameTestData.Catalog).Repair(data);

            Assert.That(result.Warnings, Is.Empty);
        }
    }
}
