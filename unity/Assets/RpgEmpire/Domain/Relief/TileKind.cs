using System;

namespace RpgEmpire.Domain.Relief
{
    /// <summary>Nature d'une tuile, telle que donnée par le classement (Data/tiles).</summary>
    public enum TileKind : byte
    {
        Floor,
        Wall,
        Cliff,
        Stairs,
        Water,
        Waterfall,
        Roof,
        Top,
        Prop,
        Canopy,
        Overlay,

        /// <summary>Ombre portée peinte, retirée du maillage.</summary>
        Shadow,
    }

    /// <summary>Transparence de la tuile, toutes frames confondues (voir TileAlpha.Classify).</summary>
    public enum TileOpacity : byte
    {
        Opaque,

        /// <summary>Chaque pixel est soit opaque, soit vide.</summary>
        Cutout,

        /// <summary>Des pixels opaques et d'autres à demi transparents.</summary>
        Blended,

        /// <summary>Des pixels à demi transparents, aucun opaque.</summary>
        Translucent,
    }

    /// <summary>Retournements de Tiled, appliqués dans l'ordre diagonale, horizontal, vertical.</summary>
    [Flags]
    public enum TileFlips : byte
    {
        None = 0,
        Horizontal = 1,
        Vertical = 2,
        Diagonal = 4,
    }

    [Flags]
    public enum Sides : byte
    {
        None = 0,
        North = 1,
        East = 2,
        South = 4,
        West = 8,
    }

    public static class TileKindExtensions
    {
        public static bool IsFlat(this TileKind kind) =>
            kind == TileKind.Floor || kind == TileKind.Water || kind == TileKind.Top;

        public static bool IsUpright(this TileKind kind) =>
            kind == TileKind.Wall || kind == TileKind.Cliff || kind == TileKind.Waterfall;

        /// <summary>Tuile qui façonne le terrain, par opposition à ce qui est posé dessus.</summary>
        public static bool IsTerrain(this TileKind kind) =>
            kind.IsFlat() || kind.IsUpright() || kind == TileKind.Stairs;
    }
}
