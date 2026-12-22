using RpgEmpire.Domain.Items;
using RpgEmpire.Domain.Shop;
using RpgEmpire.Runtime.UI.Inventory.Contracts;

namespace RpgEmpire.Runtime.App.Adapters
{
    internal static class ItemEntries
    {
        public static ItemEntry Create(ItemDefinition item, int quantity, bool isEquipped) =>
            new ItemEntry(
                item.Id,
                item.Name,
                item.Description,
                item.Category,
                quantity,
                item.Value,
                ItemShop.GetResalePrice(item),
                EffectOf(item),
                item.Slot.HasValue,
                isEquipped);

        private static ItemEffect EffectOf(ItemDefinition item)
        {
            switch (item.Category)
            {
                case ItemCategory.Weapon when item.Style == ItemStyle.Shield:
                    return new ItemEffect(
                        ItemEffectKind.FrontalBlockPercent, EquipmentRules.BlockPercent(item.Tier));
                case ItemCategory.Weapon:
                    return new ItemEffect(ItemEffectKind.DamageBonus, EquipmentRules.DamageBonus(item.Tier));
                case ItemCategory.Outfit:
                    return new ItemEffect(
                        ItemEffectKind.DamageReductionPercent, EquipmentRules.ArmorReductionPercent(item.Tier));
                case ItemCategory.Consumable:
                    return new ItemEffect(ItemEffectKind.Heal, item.HealAmount);
                default:
                    return default;
            }
        }
    }
}
