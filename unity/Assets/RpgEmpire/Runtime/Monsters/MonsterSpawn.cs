using System;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>Un point d'apparition : type de monstre et position en tuiles, Y vers le haut.</summary>
    public readonly struct MonsterSpawn
    {
        public MonsterSpawn(string typeId, TileVector position)
        {
            TypeId = typeId ?? throw new ArgumentNullException(nameof(typeId));
            Position = position;
        }

        public string TypeId { get; }

        public TileVector Position { get; }
    }
}
