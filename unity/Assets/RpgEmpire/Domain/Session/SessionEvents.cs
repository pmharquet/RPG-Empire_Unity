using System.Collections.Generic;
using RpgEmpire.Domain.Monsters;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Session
{
    /// <summary>Un monstre est mort. Le butin, peut-être vide, est déjà dans l'inventaire.</summary>
    public readonly struct MonsterLooted
    {
        public MonsterLooted(string monsterId, IReadOnlyList<LootDrop> drops)
        {
            MonsterId = monsterId;
            Drops = drops;
        }

        public string MonsterId { get; }

        public IReadOnlyList<LootDrop> Drops { get; }
    }

    /// <summary>Le joueur est entré dans une zone nommée.</summary>
    public readonly struct ZoneEntered
    {
        public ZoneEntered(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }

    /// <summary>
    /// Le joueur est mort. Quand l'événement part, il est déjà réapparu : c'est le moment de poser sa simulation à
    /// <see cref="GameSession.Position"/> et de remettre les monstres à neuf.
    /// </summary>
    public readonly struct PlayerDied
    {
        public PlayerDied(TileVector position)
        {
            Position = position;
        }

        /// <summary>Pieds du joueur au moment de la mort.</summary>
        public TileVector Position { get; }
    }

    public enum UseItemResult
    {
        Used,

        /// <summary>Objet absent de l'inventaire ou non consommable.</summary>
        NotUsable,

        /// <summary>PV déjà au maximum : l'objet n'est pas gaspillé.</summary>
        HealthFull,

        /// <summary>Le joueur est mort et n'a pas encore réapparu.</summary>
        PlayerDead
    }
}
