using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>Mort d'un monstre. Son butin est annoncé par <c>GameSession.MonsterLooted</c>.</summary>
    public readonly struct MonsterDeath
    {
        internal MonsterDeath(int id, string typeId, TileVector position)
        {
            Id = id;
            TypeId = typeId;
            Position = position;
        }

        public int Id { get; }

        /// <summary>Type du monstre (goblin, ogre...), comme dans monsters.json.</summary>
        public string TypeId { get; }

        public TileVector Position { get; }
    }
}
