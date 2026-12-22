using System.Collections.Generic;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.App;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using UnityEngine;

namespace RpgEmpire.Tests.PlayMode.App
{
    /// <summary>Carte plate et sans décor, avec les murs et les monstres voulus par le test.</summary>
    internal sealed class FlatWorldMap : IWorldMap, IGroundHeight
    {
        private const int Size = 300;

        public FlatWorldMap(IReadOnlyList<MonsterSpawn> monsters, params TileRect[] walls)
        {
            var shapes = new List<CollisionShape>();
            foreach (TileRect wall in walls)
            {
                shapes.Add(new RectangleShape(wall));
            }

            Collisions = new CollisionMap(TileRect.FromBounds(0, 0, Size, Size), shapes);
            Monsters = monsters;
        }

        public CollisionMap Collisions { get; }

        public IGroundHeight Ground => this;

        public ZoneMap Zones { get; } = new ZoneMap(new Zone[0]);

        public IReadOnlyList<MonsterSpawn> Monsters { get; }

        public void CreateDecor(Transform parent, TileArea? area)
        {
        }

        public float HeightAt(MapPosition ground) => 0f;
    }
}
