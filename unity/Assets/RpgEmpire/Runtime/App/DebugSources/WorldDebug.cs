using System;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.Diagnostics;
using RpgEmpire.Runtime.Input;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Runtime.World;
using UnityEngine.UIElements;

namespace RpgEmpire.Runtime.App.DebugSources
{
    /// <summary>Tout ce que le mode debug montre d'une partie.</summary>
    public static class WorldDebug
    {
        /// <param name="labels">Calque de l'interface qui recouvre exactement l'image du monde.</param>
        public static DebugContext Describe(
            GameWorld world,
            GameSession session,
            IWorldMap map,
            IPlayerInput input,
            WorldCamera camera,
            PointLightPool lamps,
            VisualElement labels)
        {
            Func<float> alpha = () => world.Alpha;
            return new DebugContext(input, camera, labels, session.Health)
            {
                Ground = new MapDebugGround(map.Ground),
                Sources =
                {
                    new MapDebugSource(map.Collisions, map.Zones),
                    new ShadowVolumeDebugSource(world.Decor),
                    new LampDebugSource(lamps),
                    new MonsterDebugSource(world.Monsters.Simulation, alpha),
                    new PlayerDebugSource(world.Player.Simulation, session.PlayerName, session.Health, alpha)
                }
            };
        }
    }
}
