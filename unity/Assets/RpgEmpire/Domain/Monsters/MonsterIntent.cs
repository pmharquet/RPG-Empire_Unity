using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Monsters
{
    /// <summary>Ce qu'un monstre veut faire pendant ce pas. L'appelant applique le mouvement et les dégâts.</summary>
    public readonly struct MonsterIntent
    {
        internal MonsterIntent(
            TileVector velocity,
            MonsterFacing facing,
            MonsterAnimation animation,
            bool attackStarted = false,
            int damage = 0,
            bool respawned = false)
        {
            Velocity = velocity;
            Facing = facing;
            Animation = animation;
            AttackStarted = attackStarted;
            Damage = damage;
            Respawned = respawned;
        }

        /// <summary>Vitesse désirée, en tuiles par seconde, à soumettre aux collisions.</summary>
        public TileVector Velocity { get; }

        public MonsterFacing Facing { get; }

        public MonsterAnimation Animation { get; }

        /// <summary>Vrai au premier pas d'une attaque (son, animation).</summary>
        public bool AttackStarted { get; }

        /// <summary>Dégâts bruts portés au joueur à ce pas, avant blocage et armure. Au plus une fois par attaque.</summary>
        public int Damage { get; }

        /// <summary>Vrai au pas de la réapparition : replacer le monstre à <see cref="Monster.Position"/>.</summary>
        public bool Respawned { get; }
    }
}
