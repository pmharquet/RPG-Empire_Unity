using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Tiled;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>Entrées du générateur de relief, tirées de la carte et des relevés, et ce qu'il en calcule.</summary>
    public sealed class ReliefPlan
    {
        private readonly Dictionary<TileDefinition, AtlasTile> _tiles = new Dictionary<TileDefinition, AtlasTile>();
        private readonly SortedSet<string> _unclassified = new SortedSet<string>(StringComparer.Ordinal);

        private ReliefPlan(TiledMap map, TileAtlas atlas, MapSurveys surveys)
        {
            Map = new ReliefMap(map.TileLayers.Select(layer => ReadLayer(map, layer, atlas, surveys)).ToArray());
            Objects = ReadObjects(map, surveys);
            Ground = GroundSolver.Solve(Map, surveys.Levels);
            Surfaces = ReliefSurfaces.Build(
                Map, Ground, Objects.Select(item => item.Object).ToArray(), constructions: surveys.Constructions);
            Blocks = ReliefMeshBuilder.Build(Map, Surfaces);
        }

        public ReliefMap Map { get; }

        public GroundRelief Ground { get; }

        public ReliefSurfaces Surfaces { get; }

        public IReadOnlyList<ReliefMeshBlock> Blocks { get; }

        public IReadOnlyList<(ObjectPattern Pattern, PaintedObject Object)> Objects { get; }

        /// <summary>Tuiles posées sans nature connue, traitées comme posées à plat sur ce qui les porte.</summary>
        public IReadOnlyCollection<string> Unclassified => _unclassified;

        /// <summary>Tuiles d'ombre peinte gardées, voir <see cref="PaintedShadows.IsDrawn"/>.</summary>
        public int KeptShadowCount { get; private set; }

        /// <summary>Tuiles d'ombre peinte retirées, remplacées par les ombres du soleil.</summary>
        public int RemovedShadowCount { get; private set; }

        /// <summary>Images d'une tuile du maillage.</summary>
        public AtlasTile TileOf(TileDefinition definition) => _tiles[definition];

        public static ReliefPlan Create(TiledMap map, TileAtlas atlas, MapSurveys surveys) =>
            new ReliefPlan(map, atlas, surveys);

        private ReliefLayer ReadLayer(TiledMap map, TileLayer source, TileAtlas atlas, MapSurveys surveys)
        {
            var layer = new ReliefLayer(
                source.Name, MapSurveys.IsAboveCharacters(source.Name), source.Width, source.Height);
            var definitions = new Dictionary<(AtlasTile, TileKind), TileDefinition>();
            foreach (PlacedTile placed in source.EnumerateTiles())
            {
                if (!atlas.TryGetTile(source, placed, out AtlasTile? tile))
                {
                    continue;
                }

                int tilesetIndex = placed.Tile.TilesetIndex;
                int localId = placed.Tile.LocalId;
                string tileset = map.Tilesets[tilesetIndex].Tileset.Name;
                if (!surveys.TryGetKind(source.Name, tileset, localId, out TileKind kind))
                {
                    _unclassified.Add($"{tileset}:{localId}");
                    kind = TileKind.Overlay;
                }

                if (kind == TileKind.Shadow)
                {
                    if (surveys.PaintedShadows.IsDrawn(source.Name, placed.Column, placed.Line, tileset, localId))
                    {
                        kind = TileKind.Overlay;
                        KeptShadowCount++;
                    }
                    else
                    {
                        RemovedShadowCount++;
                    }
                }

                if (!definitions.TryGetValue((tile, kind), out TileDefinition definition))
                {
                    Sides lowSides = kind == TileKind.Top ? LedgeTiles.LowSidesOf(tileset, localId) : Sides.None;
                    definition = new TileDefinition(tilesetIndex, localId, kind, tile.Opacity, lowSides);
                    definitions.Add((tile, kind), definition);
                    _tiles.Add(definition, tile);
                }

                // TileFlip et TileFlips ont les mêmes valeurs.
                layer[placed.Column, placed.Line] = new MapTile(definition, (TileFlips)placed.Tile.Flip);
            }

            return layer;
        }

        private static List<(ObjectPattern, PaintedObject)> ReadObjects(TiledMap map, MapSurveys surveys)
        {
            var objects = new List<(ObjectPattern, PaintedObject)>();
            foreach (ObjectPattern pattern in surveys.Objects)
            {
                foreach (ObjectPlace place in pattern.Places)
                {
                    PaintedObjectTile[] tiles = pattern.Tiles.Select(tile => new PaintedObjectTile(
                        place.X + pattern.ColumnOf(tile, place.Mirrored),
                        map.Height - 1 - place.TopRow - tile.Row,
                        FindTileset(map, tile.Tileset),
                        tile.LocalId)).ToArray();
                    objects.Add((pattern, new PaintedObject(place.FootLine, pattern.Pose == "couche", tiles)));
                }
            }

            return objects;
        }

        internal static int FindTileset(TiledMap map, string name)
        {
            for (int i = 0; i < map.Tilesets.Count; i++)
            {
                if (map.Tilesets[i].Tileset.Name == name)
                {
                    return i;
                }
            }

            throw new InvalidDataException($"Tileset {name} absent de la carte.");
        }
    }
}
