using System;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Runtime.World;
using UnityEngine;

namespace RpgEmpire.Runtime.Monsters
{
    /// <summary>
    /// Où placer un monstre et sa barre de vie. L'origine du monstre est aux pieds, à la hauteur du sol : les shaders
    /// des personnages et de leur ombre en déduisent leur ordre. La barre, à plat et sans ombre portée, prend le sien
    /// en étant montée jusqu'à son niveau de tri, ce qui ne déplace pas l'image (voir <see cref="DepthOrder"/>).
    /// </summary>
    public static class MonsterPlacement
    {
        /// <summary>Fond de la barre de vie, 52,5×16,5 px (MOB-22).</summary>
        public static readonly Vector2 FrameSize = new Vector2(52.5f, 16.5f) / MapPosition.PixelsPerTile;

        /// <summary>Jauge pleine, 31,5×6 px.</summary>
        public static readonly Vector2 GaugeSize = new Vector2(31.5f, 6f) / MapPosition.PixelsPerTile;

        /// <summary>
        /// Rangs distincts entre monstres affichés ensemble ; les suivants partagent le dernier. La carte en montre
        /// dix au plus à leur apparition.
        /// </summary>
        public const int Ranks = 16;

        // Tous les rangs tiennent sous l'avance des PNJ. Puissance de deux : le décalage reste exact partout sur la
        // carte, et vaut encore plusieurs fois le pas de la profondeur de la caméra.
        private const float RankStep = DepthOrder.NpcBias / Ranks;

        // Coins bas gauches par rapport à la position du jeu Java.
        private static readonly Vector2 FrameCorner = new Vector2(8.25f, 80f) / MapPosition.PixelsPerTile;
        private static readonly Vector2 GaugeCorner = new Vector2(24.125f, 85f) / MapPosition.PixelsPerTile;

        /// <summary>
        /// Origine du monstre. À même ligne de pieds, le rang le plus haut passe devant : le shader déduit l'ordre de
        /// cette ligne, abaissée ici de moins d'un vingtième de pixel, ce qui ne change pas l'image.
        /// </summary>
        /// <param name="ground">Hauteur du sol sous les pieds.</param>
        /// <param name="rank">Place parmi les monstres affichés, dans l'ordre de dessin du jeu Java.</param>
        public static Vector3 Body(MapPosition feet, float ground, int rank) =>
            WorldProjection.ToWorld(feet, ground) + (Vector3.back * (Clamp(rank) * RankStep));

        /// <summary>Coin bas gauche du fond de la barre, par rapport au monstre.</summary>
        /// <param name="feetOffset">Des pieds par rapport à la position du jeu Java.</param>
        /// <param name="rank">Celui du monstre : comme dans le jeu Java, sa barre couvre celles d'avant.</param>
        public static Vector3 Frame(Vector2 feetOffset, float ground, int rank) =>
            AtLevel(2 * Clamp(rank), ground, FrameCorner - feetOffset);

        /// <summary>Coin bas gauche de la jauge, par rapport au monstre.</summary>
        /// <param name="feetOffset">Des pieds par rapport à la position du jeu Java.</param>
        /// <param name="rank">Celui du monstre.</param>
        public static Vector3 Gauge(Vector2 feetOffset, float ground, int rank) =>
            AtLevel((2 * Clamp(rank)) + 1, ground, GaugeCorner - feetOffset);

        private static int Clamp(int rank) => Math.Min(rank, Ranks - 1);

        private static Vector3 AtLevel(int layer, float ground, Vector2 onImage)
        {
            float rise = DepthOrder.OverheadLevel + DepthOrder.Lift(layer) - ground;
            return new Vector3(onImage.x, rise, onImage.y - rise);
        }
    }
}
