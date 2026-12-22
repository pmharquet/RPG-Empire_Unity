using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>Les monstres vus par le joueur : ils l'arrêtent, et ses coups et ses flèches les blessent.</summary>
    public sealed class MonsterTargets : IPlayerTargets
    {
        private readonly MonsterSimulation _simulation;
        private readonly List<ArrowTarget> _living;
        private int _revision = -1;

        public MonsterTargets(MonsterSimulation simulation)
        {
            _simulation = simulation;
            _living = new List<ArrowTarget>(simulation.Actors.Count);
        }

        /// <summary>Relevée après chaque pas ou mort, toujours dans l'ordre des identifiants.</summary>
        public IReadOnlyList<ArrowTarget> Living
        {
            get
            {
                if (_revision != _simulation.Revision)
                {
                    _revision = _simulation.Revision;
                    Rebuild();
                }

                return _living;
            }
        }

        public void Hurt(int targetId, int damage) => _simulation.Damage(targetId, damage);

        private void Rebuild()
        {
            _living.Clear();
            for (int i = 0; i < _simulation.Actors.Count; i++)
            {
                MonsterActor actor = _simulation.Actors[i];
                if (actor.IsAlive)
                {
                    TileVector size = actor.Definition.BoxSize;
                    _living.Add(new ArrowTarget(actor.Id, TileRect.FromCenter(actor.Position, size.X, size.Y)));
                }
            }
        }
    }
}
