using RpgEmpire.Domain.World;

namespace RpgEmpire.Domain.Combat
{
    /// <summary>Mesures du joueur, converties des pixels du jeu d'origine en tuiles.</summary>
    public static class PlayerMetrics
    {
        private const float PixelsPerTile = 48f;

        public const int MaxHealth = 100;
        public const float WalkSpeed = 150f / PixelsPerTile;
        public const float RunSpeed = 300f / PixelsPerTile;

        /// <summary>
        /// Des pieds, la position logique, au centre du sprite : 24 px. Le jeu Java mesure tout depuis ce centre.
        /// </summary>
        public const float FeetToCenter = 24f / PixelsPerTile;

        /// <summary>Hitbox de 30×20 px posée sur les pieds, qui sont au milieu de son bord bas.</summary>
        public static TileRect HitboxAt(TileVector feet) => TileRect.FromSize(
            feet.X - 15f / PixelsPerTile, feet.Y,
            30f / PixelsPerTile, 20f / PixelsPerTile);
    }
}
