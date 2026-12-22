using System.Collections.Generic;

namespace RpgEmpire.Domain.Combat
{
    public enum AttackKind
    {
        None,
        Melee,
        Block,
        Projectile
    }

    public enum WeaponStyle
    {
        None,
        OneHanded,
        Shield,
        Polearm,
        Bow,
        Quiver
    }

    /// <summary>Attaque validée. Distances en tuiles, durées en secondes.</summary>
    public sealed class AttackDefinition
    {
        internal AttackDefinition(string id, string name, AttackKind kind, double duration, int damage,
            double cooldown, float hitboxWidth, float hitboxDepth, ProjectileDefinition? projectile)
        {
            Id = id;
            Name = name;
            Kind = kind;
            Duration = duration;
            Damage = damage;
            Cooldown = cooldown;
            HitboxWidth = hitboxWidth;
            HitboxDepth = hitboxDepth;
            Projectile = projectile;
        }

        public string Id { get; }
        public string Name { get; }
        public AttackKind Kind { get; }
        public double Duration { get; }

        /// <summary>Dégâts de contact ; ceux d'un tir sont portés par <see cref="Projectile"/>.</summary>
        public int Damage { get; }

        public double Cooldown { get; }

        /// <summary>Étendue en travers de l'orientation.</summary>
        public float HitboxWidth { get; }

        /// <summary>Étendue vers l'avant.</summary>
        public float HitboxDepth { get; }

        /// <summary>Présent seulement pour un tir.</summary>
        public ProjectileDefinition? Projectile { get; }
    }

    public sealed class ProjectileDefinition
    {
        internal ProjectileDefinition(int damage, float range, float speed, float radius, double releaseTime)
        {
            Damage = damage;
            Range = range;
            Speed = speed;
            Radius = radius;
            ReleaseTime = releaseTime;
        }

        public int Damage { get; }
        public float Range { get; }
        public float Speed { get; }
        public float Radius { get; }

        /// <summary>Instant du lâcher depuis le début de l'attaque.</summary>
        public double ReleaseTime { get; }
    }

    public sealed class ToolDefinition
    {
        internal ToolDefinition(string id, string name, WeaponStyle style, IReadOnlyList<AttackDefinition> attacks)
        {
            Id = id;
            Name = name;
            Style = style;
            Attacks = attacks;
        }

        public string Id { get; }
        public string Name { get; }
        public WeaponStyle Style { get; }

        /// <summary>Attaques dans l'ordre du combo.</summary>
        public IReadOnlyList<AttackDefinition> Attacks { get; }
    }

    public sealed class WeaponSet
    {
        internal WeaponSet(ToolDefinition primary, ToolDefinition? secondary)
        {
            Primary = primary;
            Secondary = secondary;
        }

        public ToolDefinition Primary { get; }

        /// <summary>Nul si la seconde main est libre.</summary>
        public ToolDefinition? Secondary { get; }
    }
}
