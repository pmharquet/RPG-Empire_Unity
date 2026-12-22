#nullable enable

using System.Collections.Generic;
using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Dialogue;

namespace RpgEmpire.Runtime.Interaction
{
    /// <summary>Emplacement des cibles. Toutes les distances se mesurent depuis les pieds du joueur.</summary>
    public static class InteractionPlaces
    {
        private const float HerbPromptHeight = 0.75f;

        /// <summary>Tableau de quêtes, (2496, 2205) dans le jeu Java.</summary>
        public static readonly MapPosition QuestBoard = FromJavaPlayer(2496f, 2205f);

        /// <summary>Bas du point d'exclamation, au milieu de l'image 12×32 posée en (2515, 2269).</summary>
        public static readonly MapPosition QuestBoardMarker = MapPosition.FromPixels(2515f + 6f, 2269f);

        /// <summary>
        /// Centre du carré du diaporama (PPT-01), (8300 à 8348, 2530 à 2578) dans le jeu Java. Le joueur apparaît
        /// sur son coin bas gauche.
        /// </summary>
        public static readonly MapPosition Slideshow = FromJavaPlayer(8324f, 2554f);

        private const float QuestBoardMarkerDistance = 500f / MapPosition.PixelsPerTile;

        private const float SlideshowHalfSide = 0.5f;

        public static bool IsQuestBoardMarkerVisible(MapPosition player) =>
            QuestBoard.DistanceTo(player) < QuestBoardMarkerDistance;

        public static List<InteractionTarget> CreateTargets(IEnumerable<NpcDefinition> npcs, HerbPatches herbs)
        {
            var targets = new List<InteractionTarget>
            {
                new InteractionTarget("quest-board", InteractionKind.QuestBoard, QuestBoard,
                    NpcInteraction.Reach, NpcInteraction.PromptHeight),
                new InteractionTarget("slideshow", InteractionKind.Slideshow, Slideshow,
                    SlideshowHalfSide, NpcInteraction.PromptHeight, priority: -1, isSquare: true)
            };

            foreach (NpcDefinition npc in npcs)
            {
                targets.Add(new InteractionTarget(npc.Id, InteractionKind.Npc, new MapPosition(npc.X, npc.Y),
                    NpcInteraction.Reach, NpcInteraction.PromptHeight));
            }

            foreach (HerbSpot spot in herbs.Spots)
            {
                targets.Add(new InteractionTarget(spot.Id, InteractionKind.Herb, spot.Position,
                    NpcInteraction.Reach, HerbPromptHeight, isAvailable: () => herbs.IsGrown(spot.Id)));
            }

            return targets;
        }

        /// <summary>
        /// Le jeu Java mesure depuis le centre du sprite du joueur : les points qu'il lui compare descendent
        /// jusqu'aux pieds pour garder la même zone.
        /// </summary>
        private static MapPosition FromJavaPlayer(float x, float y) =>
            MapPosition.FromPixels(x, y - (PlayerMetrics.FeetToCenter * MapPosition.PixelsPerTile));
    }
}
