using System;

namespace RpgEmpire.Domain.Items
{
    /// <summary>
    /// Définition immuable et validée d'un objet. Les paramètres du constructeur portent les noms
    /// des champs JSON (id, name, category, style, tier, value, healAmount, description).
    /// </summary>
    public sealed class ItemDefinition
    {
        public const int MaxTier = 3;

        public ItemDefinition(
            string id,
            string name,
            ItemCategory category,
            ItemStyle style = ItemStyle.None,
            int tier = 0,
            int value = 0,
            int healAmount = 0,
            string description = "")
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("Identifiant d'objet manquant.", nameof(id));
            }

            Require(!string.IsNullOrWhiteSpace(name), id, "nom manquant");
            Require(Enum.IsDefined(typeof(ItemCategory), category), id, "catégorie inconnue");
            Require(Enum.IsDefined(typeof(ItemStyle), style), id, "style inconnu");
            Require((category == ItemCategory.Weapon) == (style != ItemStyle.None), id, "le style est réservé aux armes, qui en ont toutes un");

            var equippable = category == ItemCategory.Weapon || category == ItemCategory.Outfit;
            Require(equippable ? tier >= 1 && tier <= MaxTier : tier == 0, id, "palier de 1 à 3 pour une arme ou une tenue, 0 sinon");
            Require(value >= 0, id, "valeur négative");
            Require(category == ItemCategory.Consumable ? healAmount > 0 : healAmount == 0, id, "soin positif pour un consommable, 0 sinon");

            Id = id;
            Name = name;
            Category = category;
            Style = style;
            Tier = tier;
            Value = value;
            HealAmount = healAmount;
            Description = description ?? "";
        }

        public string Id { get; }

        public string Name { get; }

        public ItemCategory Category { get; }

        public ItemStyle Style { get; }

        /// <summary>Palier de matière, de 1 à 3 ; 0 si l'objet ne s'équipe pas.</summary>
        public int Tier { get; }

        /// <summary>Prix d'achat en pièces astrales ; 0 si l'objet ne se vend pas.</summary>
        public int Value { get; }

        /// <summary>Points de vie rendus à la consommation.</summary>
        public int HealAmount { get; }

        public string Description { get; }

        /// <summary>Emplacement occupé une fois équipé, null si l'objet ne s'équipe pas.</summary>
        public EquipmentSlot? Slot
        {
            get
            {
                switch (Style)
                {
                    case ItemStyle.Spear: return EquipmentSlot.Spear;
                    case ItemStyle.Sword: return EquipmentSlot.Sword;
                    case ItemStyle.Bow: return EquipmentSlot.Bow;
                    case ItemStyle.Shield: return EquipmentSlot.Shield;
                    case ItemStyle.Quiver: return EquipmentSlot.Quiver;
                    default: return Category == ItemCategory.Outfit ? EquipmentSlot.Outfit : (EquipmentSlot?)null;
                }
            }
        }

        private static void Require(bool condition, string id, string problem)
        {
            if (!condition)
            {
                throw new ArgumentException($"Objet « {id} » : {problem}.");
            }
        }
    }
}
