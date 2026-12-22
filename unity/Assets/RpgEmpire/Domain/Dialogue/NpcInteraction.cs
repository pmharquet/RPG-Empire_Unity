#nullable enable

using System.Collections.Generic;

namespace RpgEmpire.Domain.Dialogue
{
    /// <summary>Portée d'interaction, mesurée de pieds à pieds, en tuiles.</summary>
    public static class NpcInteraction
    {
        public const float Reach = 70f / 48f;

        /// <summary>Hauteur du bas de l'invite « F » au-dessus des pieds ; elle est centrée sur le PNJ.</summary>
        public const float PromptHeight = 70f / 48f;

        public static bool IsInReach(NpcDefinition npc, float playerX, float playerY) =>
            SquaredDistance(npc, playerX, playerY) < Reach * Reach;

        /// <summary>PNJ le plus proche à portée, ou null.</summary>
        public static NpcDefinition? FindNearest(IEnumerable<NpcDefinition> npcs, float playerX, float playerY)
        {
            NpcDefinition? nearest = null;
            var best = Reach * Reach;
            foreach (var npc in npcs)
            {
                var distance = SquaredDistance(npc, playerX, playerY);
                if (distance < best)
                {
                    best = distance;
                    nearest = npc;
                }
            }

            return nearest;
        }

        private static float SquaredDistance(NpcDefinition npc, float x, float y)
        {
            var dx = npc.X - x;
            var dy = npc.Y - y;
            return dx * dx + dy * dy;
        }
    }
}
