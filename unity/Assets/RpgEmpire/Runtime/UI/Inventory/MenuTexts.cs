using System;
using RpgEmpire.Domain.Items;
using RpgEmpire.Runtime.UI.Inventory.Contracts;

namespace RpgEmpire.Runtime.UI.Inventory
{
    /// <summary>Textes français communs à l'inventaire et à la boutique.</summary>
    public static class MenuTexts
    {
        public static string Category(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Weapon: return "Armes";
                case ItemCategory.Outfit: return "Tenue";
                case ItemCategory.Consumable: return "Consommable";
                case ItemCategory.Tool: return "Outil";
                case ItemCategory.Quest: return "Objet de quête";
                case ItemCategory.Misc: return "Divers";
                default: throw new ArgumentOutOfRangeException(nameof(category));
            }
        }

        public static string Coins(int amount) => amount > 1 ? $"{amount} pièces" : $"{amount} pièce";

        public static string NameWithQuantity(ItemEntry item)
        {
            return $"{item.Name} (x{item.Quantity})";
        }

        /// <summary>Effet en clair, ou chaîne vide si l'objet n'en a pas.</summary>
        public static string Effect(ItemEffect effect)
        {
            switch (effect.Kind)
            {
                case ItemEffectKind.DamageBonus:
                    return effect.Amount > 0 ? $"+{effect.Amount} dégâts" : "Dégâts de base";
                case ItemEffectKind.Heal:
                    return $"Rend {effect.Amount} PV";
                case ItemEffectKind.FrontalBlockPercent:
                    return $"Bloque {effect.Amount} % des dégâts de face";
                case ItemEffectKind.DamageReductionPercent:
                    return $"-{effect.Amount} % de dégâts subis";
                default:
                    return string.Empty;
            }
        }

        public static string Refusal(CommandResult result)
        {
            switch (result)
            {
                case CommandResult.NotEnoughCoins: return "Pas assez de pièces.";
                case CommandResult.NotSellable: return "Cet objet ne se vend pas.";
                case CommandResult.NotOwned: return "Cet objet n'est plus dans l'inventaire.";
                case CommandResult.NotUsable: return "Cet objet ne s'utilise pas ici.";
                case CommandResult.HealthFull: return "Les PV sont déjà au maximum.";
                case CommandResult.ItemEquipped: return "Objet équipé : il faut d'abord le retirer.";
                default: return "Action impossible.";
            }
        }
    }
}
