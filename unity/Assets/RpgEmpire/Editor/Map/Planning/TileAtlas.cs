using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Tiled;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>Place d'une tuile posée dans l'atlas.</summary>
    public sealed class AtlasTile
    {
        internal AtlasTile(IReadOnlyList<int> frames, int frameDurationMs, TileOpacity opacity)
        {
            Frames = frames;
            FrameDurationMs = frameDurationMs;
            Opacity = opacity;
        }

        /// <summary>Numéros dans l'atlas, répétitions comprises ; un seul pour une tuile fixe.</summary>
        public IReadOnlyList<int> Frames { get; }

        /// <summary>0 pour une tuile fixe.</summary>
        public int FrameDurationMs { get; }

        /// <summary>Toutes frames confondues.</summary>
        public TileOpacity Opacity { get; }

        /// <summary>Vrai si une frame contient des pixels ni opaques ni invisibles.</summary>
        public bool HasPartialAlpha => Opacity == TileOpacity.Blended || Opacity == TileOpacity.Translucent;
    }

    /// <summary>
    /// Images d'origine des tuiles posées et de leurs frames. L'ordre ne dépend que de la carte et des images.
    /// </summary>
    public sealed class TileAtlas : TileSheet
    {
        public const int MaxFrames = 12;

        // Original : la tuile garde son ombre peinte (voir PaintedShadows).
        private readonly Dictionary<(int Tileset, int LocalId, bool Original), AtlasTile> _tiles =
            new Dictionary<(int, int, bool), AtlasTile>();

        private readonly HashSet<(string Layer, int X, int Line)> _originals = new HashSet<(string, int, int)>();

        private TileAtlas(int tileWidth, int tileHeight)
            : base(tileWidth, tileHeight)
        {
        }

        /// <summary>Nombre de tuiles distinctes posées, tuiles invisibles comprises.</summary>
        public int DistinctTileCount { get; private set; }

        /// <summary>Première tuile fixe entièrement opaque, s'il y en a une.</summary>
        public AtlasTile? SolidTile { get; private set; }

        /// <param name="readTile">Pixels RGBA d'une tuile ; appelée tileset par tileset.</param>
        public static TileAtlas Build(TiledMap map, MapSurveys surveys, Func<Tileset, int, byte[]> readTile)
        {
            var atlas = new TileAtlas(map.TileWidth, map.TileHeight);
            var placed = new HashSet<(int TilesetIndex, int LocalId, bool Original)>();
            foreach (TileLayer layer in map.TileLayers)
            {
                foreach (PlacedTile item in layer.EnumerateTiles())
                {
                    TileRef tile = item.Tile;
                    string tileset = map.Tilesets[tile.TilesetIndex].Tileset.Name;
                    bool original = surveys.PaintedShadows.IsKept(
                        layer.Name, item.Column, item.Line, tileset, tile.LocalId);
                    if (original)
                    {
                        atlas._originals.Add((layer.Name, item.Column, item.Line));
                    }

                    placed.Add((tile.TilesetIndex, tile.LocalId, original));
                }
            }

            atlas.DistinctTileCount = placed.Select(tile => (tile.TilesetIndex, tile.LocalId)).Distinct().Count();
            foreach ((int tilesetIndex, int localId, bool original) in placed.OrderBy(tile => tile))
            {
                Tileset tileset = map.Tilesets[tilesetIndex].Tileset;
                int[] ids = { localId };
                int duration = 0;
                if (tileset.Animations.TryGetValue(localId, out TileAnimation animation))
                {
                    ids = animation.Frames.Select(frame => frame.LocalId).ToArray();
                    duration = CheckAnimation(tileset, localId, animation);
                }

                byte[][] frames = ids.Select(id => original
                    ? readTile(tileset, id)
                    : surveys.PaintedShadows.Erase(tileset.Name, id, readTile(tileset, id), map.TileWidth)).ToArray();
                if (frames.Any(HasVisiblePixel))
                {
                    var tile = new AtlasTile(
                        frames.Select((frame, i) => atlas.Add(frame, surveys.Emission.Read(tileset.Name, ids[i])))
                            .ToArray(),
                        duration,
                        TileAlpha.Classify(frames.SelectMany(Alphas)));
                    atlas._tiles.Add((tilesetIndex, localId, original), tile);
                    if (tile.Opacity == TileOpacity.Opaque && frames.Length == 1)
                    {
                        atlas.SolidTile ??= tile;
                    }
                }
            }

            return atlas;
        }

        /// <summary>
        /// Tuile telle qu'elle est posée. Faux si elle est entièrement transparente : il n'y a alors rien à dessiner.
        /// </summary>
        public bool TryGetTile(TileLayer layer, PlacedTile placed, [NotNullWhen(true)] out AtlasTile? tile) =>
            _tiles.TryGetValue(
                (placed.Tile.TilesetIndex, placed.Tile.LocalId,
                    _originals.Contains((layer.Name, placed.Column, placed.Line))),
                out tile);

        /// <summary>Tuile sans son ombre peinte.</summary>
        public bool TryGetTile(int tilesetIndex, int localId, [NotNullWhen(true)] out AtlasTile? tile) =>
            _tiles.TryGetValue((tilesetIndex, localId, false), out tile);

        private static int CheckAnimation(Tileset tileset, int localId, TileAnimation animation)
        {
            if (animation.Frames.Count > MaxFrames)
            {
                throw new InvalidDataException(
                    $"{tileset.Path} : tuile {localId} : {animation.Frames.Count} frames, {MaxFrames} au maximum.");
            }

            int duration = animation.Frames[0].DurationMs;
            return animation.Frames.All(frame => frame.DurationMs == duration)
                ? duration
                : throw new InvalidDataException(
                    $"{tileset.Path} : tuile {localId} : durées de frame différentes non gérées.");
        }

        private static bool HasVisiblePixel(byte[] tile) => Alphas(tile).Any(alpha => alpha > 0);

        private static IEnumerable<byte> Alphas(byte[] tile)
        {
            for (int i = 3; i < tile.Length; i += BytesPerPixel)
            {
                yield return tile[i];
            }
        }
    }
}
