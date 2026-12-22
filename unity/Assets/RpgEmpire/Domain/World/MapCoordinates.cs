namespace RpgEmpire.Domain.World
{
    /// <summary>Conversion des pixels Tiled (origine en haut, axe vers le bas) vers le plan logique (x, L).</summary>
    public readonly struct MapCoordinates
    {
        public const double PixelsPerTile = 48;

        private readonly double _heightInPixels;

        public MapCoordinates(int widthInTiles, int heightInTiles)
        {
            _heightInPixels = heightInTiles * PixelsPerTile;
            Bounds = TileRect.FromBounds(0, 0, widthInTiles, heightInTiles);
        }

        public TileRect Bounds { get; }

        /// <summary>Longueur ou position du jeu Java (axe déjà vers le haut), en tuiles.</summary>
        public static double ToTiles(double pixels) => pixels / PixelsPerTile;

        public TilePoint FromTiled(double x, double y) =>
            new TilePoint(ToTiles(x), ToTiles(_heightInPixels - y));

        /// <summary>Les bords sont convertis un à un : deux objets mitoyens en pixels le restent exactement en tuiles.</summary>
        public TileRect FromTiled(double x, double y, double width, double height) => TileRect.FromBounds(
            ToTiles(x),
            ToTiles(_heightInPixels - (y + height)),
            ToTiles(x + width),
            ToTiles(_heightInPixels - y));
    }
}
