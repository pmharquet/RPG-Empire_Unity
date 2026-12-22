using System;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>Collisions de la carte, pour le joueur et ses flèches.</summary>
    public sealed class MapObstacles : IPlayerObstacles, IArrowObstacles
    {
        private const float ContactPrecision = 1e-3f;

        private readonly CollisionMap _map;

        public MapObstacles(CollisionMap map)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
        }

        public bool IsBlocked(TileRect footprint) => _map.IsBlocked(footprint);

        /// <summary>
        /// Les flèches volent le long d'un axe : la surface balayée est un rectangle, qui arrondit le cercle au
        /// carré englobant.
        /// </summary>
        public bool TryGetContact(TileVector from, TileVector to, float radius, out float distance)
        {
            distance = 0f;
            TileVector path = to - from;
            if (!IsBlocked(Sweep(from, to, radius)))
            {
                return false;
            }

            float length = path.Length;
            TileVector direction = path.Normalized();
            float blocked = length;
            while (blocked - distance > ContactPrecision)
            {
                float middle = (distance + blocked) / 2f;
                if (IsBlocked(Sweep(from, from + (direction * middle), radius)))
                {
                    blocked = middle;
                }
                else
                {
                    distance = middle;
                }
            }

            return true;
        }

        private static TileRect Sweep(TileVector from, TileVector to, float radius) => TileRect.FromSize(
            Math.Min(from.X, to.X) - radius,
            Math.Min(from.Y, to.Y) - radius,
            Math.Abs(to.X - from.X) + (2f * radius),
            Math.Abs(to.Y - from.Y) + (2f * radius));
    }
}
