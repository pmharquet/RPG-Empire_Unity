using System.Collections.Generic;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;
using RpgEmpire.Runtime.Monsters;
using RpgEmpire.Runtime.Player;
using UnityEngine;

namespace RpgEmpire.Runtime.App
{
    /// <summary>La carte telle que l'import la livre au jeu.</summary>
    public interface IWorldMap
    {
        /// <summary>Obstacles au sol, à la ligne L, quelle que soit la hauteur affichée.</summary>
        CollisionMap Collisions { get; }

        IGroundHeight Ground { get; }

        /// <summary>Zones nommées, dans l'ordre du calque Tiled.</summary>
        ZoneMap Zones { get; }

        /// <summary>Monstres du calque « mob », au point Tiled : coin bas gauche de l'image, et non les pieds.</summary>
        IReadOnlyList<MonsterSpawn> Monsters { get; }

        /// <summary>Crée le décor visible sous cet objet.</summary>
        /// <param name="area">Partie à créer, ou null pour toute la carte.</param>
        void CreateDecor(Transform parent, TileArea? area);
    }
}
