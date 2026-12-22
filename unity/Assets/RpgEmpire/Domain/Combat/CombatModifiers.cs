using System;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Combat
{
    /// <summary>
    /// Effets de l'équipement de l'inventaire sur le combat. La valeur par défaut correspond à un
    /// joueur sans équipement.
    /// </summary>
    public readonly struct CombatModifiers
    {
        public CombatModifiers(int oneHandedBonus = 0, int polearmBonus = 0, int bowBonus = 0,
            int arrowBonus = 0, int? blockPercent = null, int armorPercent = 0)
        {
            if (oneHandedBonus < 0) throw new ArgumentOutOfRangeException(nameof(oneHandedBonus));
            if (polearmBonus < 0) throw new ArgumentOutOfRangeException(nameof(polearmBonus));
            if (bowBonus < 0) throw new ArgumentOutOfRangeException(nameof(bowBonus));
            if (arrowBonus < 0) throw new ArgumentOutOfRangeException(nameof(arrowBonus));
            if (blockPercent < 0 || blockPercent > 100) throw new ArgumentOutOfRangeException(nameof(blockPercent));
            if (armorPercent < 0 || armorPercent > 100) throw new ArgumentOutOfRangeException(nameof(armorPercent));
            OneHandedBonus = oneHandedBonus;
            PolearmBonus = polearmBonus;
            BowBonus = bowBonus;
            ArrowBonus = arrowBonus;
            BlockPercent = blockPercent;
            ArmorPercent = armorPercent;
        }

        public int OneHandedBonus { get; }
        public int PolearmBonus { get; }
        public int BowBonus { get; }
        public int ArrowBonus { get; }

        /// <summary>Réduction du bouclier équipé ; nul sans bouclier (valeur par défaut du catalogue).</summary>
        public int? BlockPercent { get; }

        public int ArmorPercent { get; }

        /// <summary>Bonus de dégâts d'un style d'arme ; les flèches s'ajoutent à l'arc.</summary>
        public int DamageBonus(WeaponStyle style)
        {
            switch (style)
            {
                case WeaponStyle.OneHanded: return OneHandedBonus;
                case WeaponStyle.Polearm: return PolearmBonus;
                case WeaponStyle.Bow: return BowBonus + ArrowBonus;
                default: return 0;
            }
        }
    }

    public static class DamageReduction
    {
        private const double AngleTolerance = 1e-6;

        /// <summary>
        /// Applique l'une après l'autre deux réductions en pourcentage. Arrondi au plus proche, la
        /// moitié vers le haut, en arithmétique entière.
        /// </summary>
        public static int Apply(int damage, int blockPercent, int armorPercent)
        {
            if (damage < 0) throw new ArgumentOutOfRangeException(nameof(damage));
            if (blockPercent < 0 || blockPercent > 100) throw new ArgumentOutOfRangeException(nameof(blockPercent));
            if (armorPercent < 0 || armorPercent > 100) throw new ArgumentOutOfRangeException(nameof(armorPercent));
            return (int)(((long)damage * (100 - blockPercent) * (100 - armorPercent) + 5000L) / 10000L);
        }

        /// <summary>
        /// Vrai si l'attaquant est dans le cône situé devant le défenseur, bornes comprises.
        /// Deux centres confondus comptent comme une attaque de face.
        /// </summary>
        public static bool IsFrontal(Facing facing, TileVector defender, TileVector attacker, float halfAngleDegrees)
        {
            var toAttacker = attacker - defender;
            var length = toAttacker.LengthInDouble;
            if (length <= 0f) return true;
            var cosine = TileVector.Dot(facing.ToVector(), toAttacker) / (double)length;
            return cosine >= Math.Cos(halfAngleDegrees * Math.PI / 180d) - AngleTolerance;
        }
    }
}
