using System.Collections.Generic;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Combat
{
    /// <summary>
    /// Attaque lancée. Orientation, hitbox et dégâts sont figés à son début ; chaque cible n'est
    /// touchée qu'une fois.
    /// </summary>
    public sealed class ActiveAttack
    {
        private readonly HashSet<int> hitTargets = new HashSet<int>();

        internal ActiveAttack(AttackDefinition definition, ToolDefinition tool, Facing facing, TileRect body, int bonus)
        {
            Definition = definition;
            Tool = tool;
            Facing = facing;
            Origin = facing.FrontEdge(body);
            Hitbox = facing.HitboxInFront(body, definition.HitboxWidth, definition.HitboxDepth);
            var projectile = definition.Projectile;
            Damage = definition.Kind == AttackKind.Block ? 0 : (projectile?.Damage ?? definition.Damage) + bonus;
        }

        public AttackDefinition Definition { get; }
        public ToolDefinition Tool { get; }
        public Facing Facing { get; }

        /// <summary>Milieu du bord avant de la hitbox de l'attaquant, d'où part une flèche.</summary>
        public TileVector Origin { get; }

        public TileRect Hitbox { get; }

        /// <summary>Dégâts par cible, bonus d'équipement compris.</summary>
        public int Damage { get; }

        /// <summary>Temps écoulé depuis le début de l'attaque, en secondes.</summary>
        public double Elapsed { get; internal set; }

        internal bool ArrowReleased { get; set; }

        /// <summary>
        /// Enregistre l'impact et renvoie vrai si la cible est dans la hitbox et n'a pas encore été
        /// touchée. Toujours faux pour un blocage ou un tir.
        /// </summary>
        public bool TryHit(int targetId, TileRect target) => CanHit(Hitbox.Overlaps(target)) && hitTargets.Add(targetId);

        /// <inheritdoc cref="TryHit(int, TileRect)"/>
        public bool TryHit(int targetId, TileCircle target) => CanHit(Hitbox.Overlaps(target)) && hitTargets.Add(targetId);

        private bool CanHit(bool overlaps) => overlaps && Definition.Kind == AttackKind.Melee;
    }
}
