using System;

namespace RpgEmpire.Tiled
{
    /// <summary>
    /// Retournements d'une tuile posée. Tiled applique d'abord la diagonale (échange des coins haut droit
    /// et bas gauche), puis l'horizontal et le vertical.
    /// </summary>
    [Flags]
    public enum TileFlip : byte
    {
        None = 0,
        Horizontal = 1,
        Vertical = 2,
        Diagonal = 4,
    }

    public static class TileFlipExtensions
    {
        /// <summary>
        /// Point de l'image source affiché au point donné de la tuile posée. Les deux repères vont de 0 à 1,
        /// origine en bas à gauche, axe vers le haut.
        /// </summary>
        public static TiledVector ToSource(this TileFlip flip, TiledVector displayed)
        {
            double x = (flip & TileFlip.Horizontal) != 0 ? 1 - displayed.X : displayed.X;
            double y = (flip & TileFlip.Vertical) != 0 ? 1 - displayed.Y : displayed.Y;

            // La diagonale échange x et y dans le repère de Tiled (axe vers le bas), d'où les compléments à 1.
            return (flip & TileFlip.Diagonal) != 0 ? new TiledVector(1 - y, 1 - x) : new TiledVector(x, y);
        }

        /// <summary>Point source (de 0 à 1) à échantillonner à chaque coin de la tuile posée.</summary>
        public static TileCorners SourceCorners(this TileFlip flip) => new TileCorners(
            flip.ToSource(new TiledVector(0, 0)),
            flip.ToSource(new TiledVector(0, 1)),
            flip.ToSource(new TiledVector(1, 1)),
            flip.ToSource(new TiledVector(1, 0)));
    }
}
