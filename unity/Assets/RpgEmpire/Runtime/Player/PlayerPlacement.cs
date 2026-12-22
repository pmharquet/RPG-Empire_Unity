using RpgEmpire.Domain.Combat;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.World;

namespace RpgEmpire.Runtime.Player
{
    /// <summary>
    /// Où afficher le joueur et ses flèches. Tout est calé sur la même grille de pixels que la caméra : leur
    /// écart à l'écran reste constant, donc rien ne tremble.
    /// </summary>
    public static class PlayerPlacement
    {
        /// <summary>
        /// Hauteur de vol au-dessus du sol : la flèche part du milieu de l'emprise, 14 px sous le centre du
        /// sprite, et s'affiche à hauteur de poitrine.
        /// </summary>
        public const float ArrowHeight = 14f / MapPosition.PixelsPerTile;

        /// <summary>Point du sol où poser les pieds du joueur, ou sous une flèche.</summary>
        public static MapPosition OnPixelGrid(TileVector position) =>
            new MapPosition(position.X, position.Y).SnappedToPixel();

        /// <summary>Centre du sprite, que la caméra garde au milieu de l'image.</summary>
        public static MapPosition CameraFocus(MapPosition feet) => new MapPosition(feet.X, feet.Row + PlayerMetrics.FeetToCenter);
    }
}
