using System.Collections.Generic;
using RpgEmpire.Domain.Save;
using RpgEmpire.Tests.EditMode.Items;
using RpgEmpire.Tests.EditMode.Quests;

namespace RpgEmpire.Tests.EditMode.Save
{
    internal static class NewGameTestData
    {
        public static readonly SaveCatalog Catalog = new SaveCatalog(TestItems.Catalog(), QuestFixtures.GameCatalog());

        /// <summary>Même contenu que Data/new-game.json.</summary>
        public static NewGameData Create() => new NewGameData
        {
            SchemaVersion = 1,
            Inventory = new List<SaveItem>
            {
                new SaveItem { ItemId = "piece-astrale", Quantity = 150 },
                new SaveItem { ItemId = "boeuf", Quantity = 3 },
                new SaveItem { ItemId = "potion", Quantity = 1 },
            },
        };
    }
}
