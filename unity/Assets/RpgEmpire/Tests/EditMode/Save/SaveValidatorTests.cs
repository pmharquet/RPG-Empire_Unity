using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Save;

namespace RpgEmpire.Tests.EditMode.Save
{
    public sealed class SaveValidatorTests
    {
        private static readonly Guid ReplacementId = new Guid("11111111-2222-3333-4444-555555555555");

        private SaveValidator validator = null!;
        private SaveData data = null!;

        [SetUp]
        public void SetUp()
        {
            validator = new SaveValidator(NewGameTestData.Catalog, () => ReplacementId);
            data = NewGame.Create("Aria", Guid.NewGuid(), NewGameTestData.Create(), NewGameTestData.Catalog);
        }

        [Test]
        public void Repair_RemplaceLesValeursHorsBornes()
        {
            data.PlayerId = "abc";
            data.PlayerName = " \n ";
            data.Position = new SavePosition { X = float.NaN, Line = 3f };
            data.Facing = "nord";
            data.MaxHealth = -5;
            data.Health = 500;
            data.WeaponSet = 4;
            data.PlayTimeSeconds = double.NaN;

            var result = validator.Repair(data);

            Assert.That(result.Data.PlayerId, Is.EqualTo(ReplacementId.ToString()));
            Assert.That(result.Data.PlayerName, Is.EqualTo(SaveValidator.DefaultPlayerName));
            Assert.That(result.Data.Position.X, Is.EqualTo(NewGame.SpawnPosition.X));
            Assert.That(result.Data.Position.Line, Is.EqualTo(NewGame.SpawnPosition.Line));
            Assert.That(result.Data.Facing, Is.EqualTo(SaveFacing.Down));
            Assert.That(result.Data.MaxHealth, Is.EqualTo(100));
            Assert.That(result.Data.Health, Is.EqualTo(100));
            Assert.That(result.Data.WeaponSet, Is.EqualTo(1));
            Assert.That(result.Data.PlayTimeSeconds, Is.Zero);
            Assert.That(
                result.Warnings.Select(warning => warning.Field),
                Is.EquivalentTo(new[]
                {
                    "playerId", "playerName", "position", "facing", "maxHealth", "health", "weaponSet", "playTimeSeconds",
                }));
            Assert.That(data.WeaponSet, Is.EqualTo(4), "la source ne doit pas être modifiée");
        }

        [TestCase(float.NaN, 10f)]
        [TestCase(float.PositiveInfinity, 10f)]
        [TestCase(10f, float.NegativeInfinity)]
        public void Repair_RameneAuPortUnePositionNonFinie(float x, float line)
        {
            data.Position = new SavePosition { X = x, Line = line };

            var result = validator.Repair(data);

            Assert.That(result.Data.Position.X, Is.EqualTo(NewGame.SpawnPosition.X));
            Assert.That(result.Data.Position.Line, Is.EqualTo(NewGame.SpawnPosition.Line));
            Assert.That(result.Warnings.Count, Is.EqualTo(1));
        }

        [TestCase(-0.1f, 10f, 0f, 10f)]
        [TestCase(10f, 200f, 10f, 199.979f)]
        [TestCase(1e30f, -5f, 199.979f, 0f)]
        public void Repair_RameneAuBordUnePositionHorsCarte(float x, float line, float expectedX, float expectedLine)
        {
            data.Position = new SavePosition { X = x, Line = line };

            var result = validator.Repair(data);

            Assert.That(result.Data.Position.X, Is.EqualTo(expectedX).Within(0.001f));
            Assert.That(result.Data.Position.Line, Is.EqualTo(expectedLine).Within(0.001f));
            Assert.That(result.Warnings.Count, Is.EqualTo(1));
        }

        [Test]
        public void Repair_IgnoreLesIdentifiantsInconnusAvecAvertissement()
        {
            data.Inventory.Add(new SaveItem { ItemId = "excalibur", Quantity = 1 });
            data.Inventory.Add(new SaveItem { ItemId = null!, Quantity = 1 });
            data.Quests.Add(new SaveQuest { QuestId = 42, State = SaveQuestState.Accepted });

            var result = validator.Repair(data);

            Assert.That(result.Data.Inventory.Count, Is.EqualTo(3));
            Assert.That(result.Data.Quests.Count, Is.EqualTo(8));
            Assert.That(
                result.Warnings.Select(warning => warning.Code),
                Is.EqualTo(Enumerable.Repeat(SaveWarningCode.UnknownIdIgnored, 3)));
        }

        [Test]
        public void Repair_FusionneLesDoublonsEtBorneLesQuantites()
        {
            data.Inventory = new List<SaveItem>
            {
                new SaveItem { ItemId = "potion", Quantity = 2 },
                null!,
                new SaveItem { ItemId = "potion", Quantity = 3 },
                new SaveItem { ItemId = "boeuf", Quantity = 0 },
                new SaveItem { ItemId = "piece-astrale", Quantity = int.MaxValue },
                new SaveItem { ItemId = "piece-astrale", Quantity = int.MaxValue },
            };

            var inventory = validator.Repair(data).Data.Inventory;

            Assert.That(
                inventory.Select(item => item.ItemId + ":" + item.Quantity),
                Is.EqualTo(new[] { "potion:5", "piece-astrale:" + ItemLimits.MaxQuantity }));
        }

        [Test]
        public void Repair_GardeUnSeulObjetEquipeParEmplacement()
        {
            data.Inventory = new List<SaveItem>
            {
                new SaveItem { ItemId = "epee-fer", Quantity = 1, Equipped = true },
                new SaveItem { ItemId = "epee-acier", Quantity = 1, Equipped = true },
                new SaveItem { ItemId = "lance-acier", Quantity = 1, Equipped = true },
                new SaveItem { ItemId = "piece-astrale", Quantity = 1, Equipped = true },
            };

            var result = validator.Repair(data);

            Assert.That(
                result.Data.Inventory.Where(item => item.Equipped).Select(item => item.ItemId),
                Is.EqualTo(new[] { "epee-fer", "lance-acier" }));
            Assert.That(result.Warnings.Count, Is.EqualTo(2));
        }

        [Test]
        public void Repair_RepareLesQuetes()
        {
            data.Quests = new List<SaveQuest>
            {
                new SaveQuest { QuestId = 7, State = SaveQuestState.Accepted, Progress = 99, TimesTurnedIn = 2 },
                new SaveQuest { QuestId = 3, State = "perdue", Progress = -1 },
                new SaveQuest { QuestId = 7, State = SaveQuestState.Completed },
                new SaveQuest { QuestId = 4, State = SaveQuestState.Available, TimesTurnedIn = -1 },
            };

            var result = validator.Repair(data);
            var quests = result.Data.Quests.ToDictionary(quest => quest.QuestId);

            Assert.That(quests.Count, Is.EqualTo(8));
            Assert.That(quests[7].State, Is.EqualTo(SaveQuestState.Accepted));
            Assert.That(quests[7].Progress, Is.EqualTo(10));
            Assert.That(quests[3].State, Is.EqualTo(SaveQuestState.Available));
            Assert.That(quests[3].Progress, Is.Zero);
            Assert.That(quests[7].TimesTurnedIn, Is.EqualTo(2));
            Assert.That(quests[4].TimesTurnedIn, Is.Zero);
            Assert.That(result.Warnings.Count, Is.EqualTo(5));
        }

        [Test]
        public void Repair_RepareLaRepousseDesHerbes()
        {
            data.Herbs = new List<SaveHerb>
            {
                new SaveHerb { HerbId = "herbe-1", RemainingSeconds = 42.5 },
                null!,
                new SaveHerb { HerbId = " ", RemainingSeconds = 10 },
                new SaveHerb { HerbId = "herbe-2", RemainingSeconds = double.NaN },
                new SaveHerb { HerbId = "herbe-3", RemainingSeconds = 0 },
                new SaveHerb { HerbId = "herbe-4", RemainingSeconds = double.PositiveInfinity },
                new SaveHerb { HerbId = "herbe-1", RemainingSeconds = 100 },
            };

            var result = validator.Repair(data);

            Assert.That(
                result.Data.Herbs.Select(herb => (herb.HerbId, herb.RemainingSeconds)),
                Is.EqualTo(new[] { ("herbe-1", 42.5), ("herbe-4", SaveValidator.HerbRegrowSeconds) }));
            Assert.That(result.Warnings.Count, Is.EqualTo(6));
            Assert.That(result.Warnings.All(warning => warning.Field == "herbs"), Is.True);
            Assert.That(data.Herbs.Count, Is.EqualTo(7), "la source ne doit pas être modifiée");
        }

        [TestCase(0f, true)]
        [TestCase(0.999f, true)]
        [TestCase(1f, false)]
        [TestCase(-0.1f, false)]
        [TestCase(float.NaN, false)]
        [TestCase(float.PositiveInfinity, false)]
        public void Repair_RameneUneHeureInvalideALHeureDeDepart(float timeOfDay, bool valid)
        {
            data.TimeOfDay = timeOfDay;

            var result = validator.Repair(data);

            Assert.That(result.Data.TimeOfDay, Is.EqualTo(valid ? timeOfDay : NewGame.TimeOfDay));
            Assert.That(result.Warnings.Select(warning => warning.Field), Is.EqualTo(valid ? new string[0] : new[] { "timeOfDay" }));
        }

        [Test]
        public void Repair_AccepteDesSectionsAbsentes()
        {
            var result = validator.Repair(new SaveData());

            Assert.That(result.Data.Health, Is.EqualTo(100));
            Assert.That(result.Data.Inventory, Is.Empty);
            Assert.That(result.Data.Quests.Count, Is.EqualTo(8));
            Assert.That(result.Data.Herbs, Is.Empty);
            Assert.That(result.Data.TimeOfDay, Is.EqualTo(NewGame.TimeOfDay));
            Assert.That(validator.Repair(result.Data).Warnings, Is.Empty);
        }

        [Test]
        public void Repair_GardeUnNomAccentueOuAvecEmoji()
        {
            data.PlayerName = "Éloïse \U0001F600";

            Assert.That(validator.Repair(data).Warnings, Is.Empty);

            data.PlayerName = "Bob\uD83D";
            Assert.That(validator.Repair(data).Data.PlayerName, Is.EqualTo("Bob"));
        }
    }
}
