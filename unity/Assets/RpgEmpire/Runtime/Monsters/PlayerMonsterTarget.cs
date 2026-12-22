using System;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>
    /// Branche les monstres sur le joueur de la partie. Chacun des deux a besoin de l'autre : créer cet objet, puis
    /// les monstres, puis le joueur, et renseigner <see cref="Player"/> en dernier. D'ici là, il n'y a pas de cible.
    /// </summary>
    public sealed class PlayerMonsterTarget : IMonsterTarget
    {
        private readonly Health _health;
        private readonly Func<int, TileVector, int> _damagePlayer;

        /// <param name="health">PV de la partie.</param>
        /// <param name="damagePlayer">
        /// Reçoit chaque coup, avec ses dégâts bruts et le centre de l'attaquant, et rend les PV perdus. C'est
        /// <c>GameSession.DamagePlayer</c>, ou ce qui l'enveloppe pour jouer un son.
        /// </param>
        public PlayerMonsterTarget(Health health, Func<int, TileVector, int> damagePlayer)
        {
            _health = health ?? throw new ArgumentNullException(nameof(health));
            _damagePlayer = damagePlayer ?? throw new ArgumentNullException(nameof(damagePlayer));
        }

        public PlayerSimulation? Player { get; set; }

        public TileVector BoxCenter => Body.Center;

        public TileVector BoxSize => new TileVector((float)Body.Width, (float)Body.Height);

        public bool IsAlive => Player != null && !_health.IsDead;

        private TileRect Body => Player?.Body ?? default;

        public void TakeHit(int rawDamage, TileVector attackerCenter) =>
            _damagePlayer(rawDamage, attackerCenter);
    }
}
