using System;

namespace RpgEmpire.Domain.Items
{
    /// <summary>Effets d'équipement par palier de matière ; palier 0 = emplacement vide.</summary>
    public static class EquipmentRules
    {
        private static readonly int[] DamageBonusByTier = { 0, 0, 5, 10 };
        private static readonly int[] BlockPercentByTier = { 60, 60, 75, 90 };
        private static readonly int[] ArmorPercentByTier = { 0, 10, 20, 30 };

        public static int DamageBonus(int tier) => Lookup(DamageBonusByTier, tier);

        /// <summary>Part des dégâts de face arrêtée par un blocage, en pourcentage.</summary>
        public static int BlockPercent(int tier) => Lookup(BlockPercentByTier, tier);

        /// <summary>Réduction des dégâts subis, en pourcentage.</summary>
        public static int ArmorReductionPercent(int tier) => Lookup(ArmorPercentByTier, tier);

        private static int Lookup(int[] table, int tier)
        {
            return tier >= 0 && tier < table.Length
                ? table[tier]
                : throw new ArgumentOutOfRangeException(nameof(tier), tier, "Palier hors de 0 à 3.");
        }
    }
}
