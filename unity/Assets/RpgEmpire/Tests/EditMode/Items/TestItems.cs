using System.Collections.Generic;
using RpgEmpire.Domain.Items;

namespace RpgEmpire.Tests.EditMode.Items
{
    /// <summary>Catalogue de test : valeurs de la boutique Java, règles retenues pour les soins.</summary>
    internal static class TestItems
    {
        public static ItemCatalog Catalog()
        {
            var items = new List<ItemDefinition>
            {
                new ItemDefinition(ItemIds.AstralCoin, "Pièce Astrale", ItemCategory.Misc),
                new ItemDefinition("peau-gobelin", "Peau de Gobelin", ItemCategory.Misc),
                new ItemDefinition("herbe-soin", "Herbe de soin", ItemCategory.Quest),
                new ItemDefinition("potion", "Potion", ItemCategory.Consumable, value: 25, healAmount: 50),
                new ItemDefinition("boeuf", "Boeuf", ItemCategory.Consumable, value: 10, healAmount: 20),
                new ItemDefinition("porc", "Porc", ItemCategory.Consumable, value: 10, healAmount: 15),
                new ItemDefinition("poulet", "Poulet", ItemCategory.Consumable, value: 10, healAmount: 10),
                new ItemDefinition("hache", "Hache", ItemCategory.Tool, value: 30),
                new ItemDefinition("pioche", "Pioche", ItemCategory.Tool, value: 30),
                new ItemDefinition("divers-1", "Divers 1", ItemCategory.Misc, value: 10),
                new ItemDefinition("bricole", "Bricole", ItemCategory.Misc, value: 1),
                new ItemDefinition("relique", "Relique", ItemCategory.Misc, value: int.MaxValue)
            };
            AddTiers(items, ItemCategory.Weapon, ItemStyle.Spear, "lance-ferite", "lance-acier", "lance-carbone");
            AddTiers(items, ItemCategory.Weapon, ItemStyle.Sword, "epee-fer", "epee-acier", "epee-carbone");
            AddTiers(items, ItemCategory.Weapon, ItemStyle.Bow, "arc-bois", "arc-fer", "arc-carbone");
            AddTiers(items, ItemCategory.Weapon, ItemStyle.Shield, "bouclier-bois", "bouclier-fer", "bouclier-carbone");
            AddTiers(items, ItemCategory.Weapon, ItemStyle.Quiver, "fleche-bois", "fleche-fer", "fleche-carbone");
            AddTiers(items, ItemCategory.Outfit, ItemStyle.None, "armure-fer", "armure-acier", "armure-carbone");
            return new ItemCatalog(items);
        }

        public static Inventory InventoryWith(params (string Id, int Quantity)[] stacks)
        {
            var inventory = new Inventory(Catalog());
            foreach (var (id, quantity) in stacks)
            {
                inventory.Add(id, quantity);
            }

            return inventory;
        }

        private static void AddTiers(List<ItemDefinition> items, ItemCategory category, ItemStyle style, params string[] ids)
        {
            for (var i = 0; i < ids.Length; i++)
            {
                items.Add(new ItemDefinition(ids[i], ids[i], category, style, i + 1, 30));
            }
        }
    }
}
