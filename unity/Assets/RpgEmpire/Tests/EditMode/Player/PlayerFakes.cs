using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Tests.EditMode.Player
{
    /// <summary>Murs rectangulaires, pour le joueur comme pour les flèches.</summary>
    internal sealed class FakeWalls : IPlayerObstacles, IArrowObstacles
    {
        private readonly TileRect[] _walls;

        public FakeWalls(params TileRect[] walls)
        {
            _walls = walls;
        }

        public float? ArrowContact { get; set; }

        public bool IsBlocked(TileRect footprint) => _walls.Any(wall => wall.Overlaps(footprint));

        public bool TryGetContact(TileVector from, TileVector to, float radius, out float distance)
        {
            distance = ArrowContact ?? 0f;
            return ArrowContact.HasValue;
        }
    }

    internal sealed class FakeMonsters : IPlayerTargets
    {
        private readonly List<ArrowTarget> _living = new List<ArrowTarget>();

        public IReadOnlyList<ArrowTarget> Living => _living;

        public List<(int Id, int Damage)> Hits { get; } = new List<(int Id, int Damage)>();

        public bool DieOnHit { get; set; }

        public FakeMonsters Add(int id, TileRect bounds)
        {
            _living.Add(new ArrowTarget(id, bounds));
            return this;
        }

        public void Hurt(int targetId, int damage)
        {
            Hits.Add((targetId, damage));
            if (DieOnHit)
            {
                _living.RemoveAll(target => target.Id == targetId);
            }
        }
    }
}
