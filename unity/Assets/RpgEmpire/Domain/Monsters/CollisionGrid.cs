using System;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Monsters
{
    /// <summary>
    /// Carte des monstres tirée des formes exactes de <see cref="CollisionMap"/>. Tout est calculé à la
    /// construction : une requête lit un tableau et n'alloue rien.
    /// </summary>
    public sealed class CollisionGrid : IWalkabilityGrid
    {
        private readonly bool[] _walkable;
        private readonly int _width;
        private readonly int _height;

        public CollisionGrid(CollisionMap map)
        {
            _width = (int)Math.Floor(map.Bounds.MaxX);
            _height = (int)Math.Floor(map.Bounds.MaxL);
            _walkable = new bool[_width * _height];
            for (int y = 0; y < _height; y++)
            {
                for (int x = 0; x < _width; x++)
                {
                    _walkable[(y * _width) + x] = !map.IsBlocked(TileRect.FromBounds(x, y, x + 1, y + 1));
                }
            }
        }

        public bool IsWalkable(int x, int y) =>
            x >= 0 && x < _width && y >= 0 && y < _height && _walkable[(y * _width) + x];
    }
}
