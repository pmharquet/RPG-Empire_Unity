using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace RpgEmpire.Tests.EditMode.Shop
{
    /// <summary>
    /// SHP-06: the 26 items of the original shop, in its order. Spelling follows CHOIX-25, prices follow CHOIX-29.
    /// </summary>
    public sealed class JavaShopCatalogTests
    {
        private static readonly string[] Expected =
        {
            "Lance en ferite, armes, 30", "Lance en acier, armes, 60", "Lance en carbone, armes, 120",
            "Épée en fer, armes, 30", "Épée en acier, armes, 60", "Épée en carbone, armes, 120",
            "Arc en bois, armes, 30", "Arc en fer, armes, 60", "Arc en carbone, armes, 120",
            "Bouclier en bois, armes, 30", "Bouclier en fer, armes, 60", "Bouclier en carbone, armes, 120",
            "Flèche en bois, armes, 30", "Flèche en fer, armes, 60", "Flèche en carbone, armes, 120",
            "Armure de fer, tenue, 30", "Armure en acier, tenue, 60", "Armure en carbone, tenue, 120",
            "Hache, outil, 30", "Pioche, outil, 30",
            "Potion, consommable, 25", "Bœuf, consommable, 10", "Porc, consommable, 10", "Poulet, consommable, 10",
            "Divers 1, divers, 10", "Divers 2, divers, 20"
        };

        [Test]
        public void Shop_SellsTheItemsOfTheOriginal()
        {
            JToken[] items = Load("items.json")["items"]!.ToArray();
            JToken[] sold = Load("shop.json")["itemIds"]!
                .Select(id => items.Single(item => (string)item["id"]! == (string)id!))
                .ToArray();

            Assert.That(sold.Select(item => $"{item["name"]}, {item["category"]}, {item["value"]}"), Is.EqualTo(Expected));
            Assert.That(sold.Select(item => (bool?)item["buyable"] ?? true), Is.All.True);
        }

        private static JObject Load(string file) =>
            JObject.Parse(File.ReadAllText(Path.Combine(SourceFolder(), "../../../Data", file)));

        private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
    }
}
