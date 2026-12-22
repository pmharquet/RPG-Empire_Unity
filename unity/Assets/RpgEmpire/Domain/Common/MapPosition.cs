using System;

namespace RpgEmpire.Domain.Common
{
    /// <summary>
    /// Position logique sur la carte, en tuiles : seule unité de position du jeu et de la sauvegarde.
    /// L'origine est le coin bas gauche de la carte, <see cref="X"/> va vers la droite et <see cref="Row"/>
    /// (la ligne L) vers le haut de l'image. Pour un personnage, c'est le point de contact des pieds au sol.
    /// </summary>
    public readonly struct MapPosition : IEquatable<MapPosition>
    {
        /// <summary>Pixels d'art par tuile, et donc par unité Unity.</summary>
        public const int PixelsPerTile = 48;

        public MapPosition(float x, float row)
        {
            X = x;
            Row = row;
        }

        public float X { get; }

        public float Row { get; }

        /// <summary>Convertit des pixels de carte du jeu Java (Y vers le haut, voir l'inventaire).</summary>
        public static MapPosition FromPixels(float x, float y) => new MapPosition(x / PixelsPerTile, y / PixelsPerTile);

        /// <summary>
        /// Position la plus proche alignée sur la grille de pixels. Réservé à l'affichage : ne jamais réinjecter
        /// le résultat dans la simulation, les petits déplacements y seraient perdus.
        /// </summary>
        public MapPosition SnappedToPixel() => new MapPosition(Snap(X), Snap(Row));

        public float DistanceTo(MapPosition other)
        {
            float dx = other.X - X;
            float dRow = other.Row - Row;
            return MathF.Sqrt((dx * dx) + (dRow * dRow));
        }

        public bool Equals(MapPosition other) => X.Equals(other.X) && Row.Equals(other.Row);

        public override bool Equals(object? obj) => obj is MapPosition other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(X, Row);

        public override string ToString() => FormattableString.Invariant($"(x {X:0.###}, L {Row:0.###})");

        public static bool operator ==(MapPosition left, MapPosition right) => left.Equals(right);

        public static bool operator !=(MapPosition left, MapPosition right) => !left.Equals(right);

        // Floor(v + 0,5) et non Round : l'arrondi au pair ferait trembler un déplacement régulier.
        private static float Snap(float value) => MathF.Floor((value * PixelsPerTile) + 0.5f) / PixelsPerTile;
    }
}
