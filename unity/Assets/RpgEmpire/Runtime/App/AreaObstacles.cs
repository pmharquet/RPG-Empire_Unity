using System;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Player;

namespace RpgEmpire.Runtime.App
{
    /// <summary>Obstacles de la carte, plus les bords de la partie chargée : au-delà, il n'y a pas de décor.</summary>
    public sealed class AreaObstacles : IPlayerObstacles
    {
        private readonly IPlayerObstacles _map;
        private readonly TileArea _area;

        public AreaObstacles(IPlayerObstacles map, TileArea area)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _area = area;
        }

        public bool IsBlocked(TileRect footprint) =>
            footprint.X < _area.X
            || footprint.Y < _area.Line
            || footprint.Right > _area.X + _area.Width
            || footprint.Top > _area.Line + _area.Height
            || _map.IsBlocked(footprint);
    }
}
