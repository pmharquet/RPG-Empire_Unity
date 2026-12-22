using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>Le joueur vu par les monstres. Positions et tailles en tuiles.</summary>
    public interface IMonsterTarget
    {
        /// <summary>Centre de la boîte de collision, et non les pieds.</summary>
        TileVector BoxCenter { get; }

        TileVector BoxSize { get; }

        /// <summary>Un joueur mort n'est ni poursuivi, ni frappé, ni un obstacle.</summary>
        bool IsAlive { get; }

        /// <summary>
        /// Encaisse un coup. L'appel peut tuer le joueur et déclencher aussitôt
        /// <see cref="MonsterSimulation.ResetAll"/>.
        /// </summary>
        /// <param name="rawDamage">Dégâts avant blocage et armure.</param>
        /// <param name="attackerCenter">Centre de la boîte du monstre, pour le blocage de face.</param>
        void TakeHit(int rawDamage, TileVector attackerCenter);
    }
}
