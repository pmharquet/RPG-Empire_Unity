using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.World.Collisions
{
    /// <summary>
    /// Arrête les flèches sur les volumes physiques, pour comparer. Elles volent le long d'un axe : le cercle est
    /// arrondi à son carré englobant, comme pour un déplacement sur <see cref="CollisionMap"/>.
    /// </summary>
    public sealed class VolumeArrowObstacles : IArrowObstacles
    {
        private readonly ObstacleVolumes _volumes;

        public VolumeArrowObstacles(ObstacleVolumes volumes)
        {
            _volumes = volumes;
        }

        public bool TryGetContact(TileVector from, TileVector to, float radius, out float distance)
        {
            distance = 0f;
            var path = new Vector3(to.X - from.X, 0f, to.Y - from.Y);
            float length = path.magnitude;
            return length > 0f && _volumes.TryGetContact(
                new Vector3(from.X, ObstacleVolumes.Height / 2f, from.Y), Vector3.one * radius, path / length, length, out distance);
        }
    }
}
