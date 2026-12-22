using System.Collections.Generic;

namespace RpgEmpire.Domain.Combat
{
    /// <summary>Contenu brut de `Data/weapons.json`, dont <see cref="CombatCatalog"/> vérifie la présence des champs.</summary>
    public sealed class WeaponsData
    {
        public int PixelsPerTile { get; set; }
        public double ComboWindowSeconds { get; set; }
        public BlockData Block { get; set; } = null!;
        public List<AttackData> Attacks { get; set; } = null!;
        public List<ToolData> Tools { get; set; } = null!;
        public List<WeaponSetData> Sets { get; set; } = null!;
    }

    public sealed class BlockData
    {
        public int DefaultReductionPercent { get; set; }
        public float FrontHalfAngleDegrees { get; set; }
    }

    public sealed class AttackData
    {
        public string Id { get; set; } = null!;
        public string Name { get; set; } = null!;
        public AttackKind Kind { get; set; }
        public double DurationSeconds { get; set; }
        public int Damage { get; set; }
        public double CooldownSeconds { get; set; }
        public HitboxData HitboxPixels { get; set; } = null!;
        public ProjectileData? Projectile { get; set; }
    }

    public sealed class HitboxData
    {
        public float Width { get; set; }
        public float Height { get; set; }
    }

    public sealed class ProjectileData
    {
        public int Damage { get; set; }
        public float RangeTiles { get; set; }
        public float SpeedTilesPerSecond { get; set; }
        public float RadiusTiles { get; set; }
        public List<double> FrameDurationsSeconds { get; set; } = null!;

        /// <summary>Index, à partir de 0, de la frame au début de laquelle la flèche part.</summary>
        public int ReleaseFrame { get; set; }
    }

    public sealed class ToolData
    {
        public string Id { get; set; } = null!;
        public string Name { get; set; } = null!;
        public WeaponStyle Style { get; set; }
        public List<string> Attacks { get; set; } = null!;
    }

    public sealed class WeaponSetData
    {
        public string Primary { get; set; } = null!;
        public string? Secondary { get; set; }
    }
}
