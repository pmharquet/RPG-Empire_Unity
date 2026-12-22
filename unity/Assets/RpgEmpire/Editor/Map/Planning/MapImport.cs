using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Tiled;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>Tout ce que l'import doit écrire, calculé sans Unity.</summary>
    public sealed class MapImport
    {
        private MapImport(
            TileAtlas atlas, FittedAtlas fitted, IReadOnlyList<BlockGeometry> blocks, string objectsJson, byte[] ground,
            MapImportReport report)
        {
            Atlas = atlas;
            Fitted = fitted;
            Blocks = blocks;
            ObjectsJson = objectsJson;
            Ground = ground;
            Report = report;
        }

        /// <summary>Images d'origine, pour les pixels opaques et la découpe des ombres.</summary>
        public TileAtlas Atlas { get; }

        /// <summary>Images des mélanges.</summary>
        public FittedAtlas Fitted { get; }

        /// <summary>Décor visible, puis volumes d'ombre.</summary>
        public IReadOnlyList<BlockGeometry> Blocks { get; }

        public string ObjectsJson { get; }

        /// <summary>Hauteur du sol, au format de GroundReliefFile.</summary>
        public byte[] Ground { get; }

        public MapImportReport Report { get; }

        /// <param name="loadImage">Décode l'image d'un tileset ; appelée une fois par tileset utilisé.</param>
        public static MapImport Build(TiledMap map, MapSurveys surveys, Func<string, TileImage> loadImage)
        {
            // Une seule image décodée à la fois : ensemble, elles pèsent des centaines de Mo.
            Tileset? current = null;
            TileImage? image = null;
            return Build(map, surveys, ReadTile);

            byte[] ReadTile(Tileset tileset, int localId)
            {
                if (image == null || tileset != current)
                {
                    image = null;
                    image = loadImage(tileset.ImagePath);
                    current = tileset;
                }

                return image.ReadTile(tileset, localId);
            }
        }

        /// <param name="readTile">Pixels RGBA d'une tuile ; appelée tileset par tileset.</param>
        public static MapImport Build(TiledMap map, MapSurveys surveys, Func<Tileset, int, byte[]> readTile)
        {
            TileAtlas atlas = TileAtlas.Build(map, surveys, readTile);
            ReliefPlan relief = ReliefPlan.Create(map, atlas, surveys);
            FittedAtlas fitted = FittedAtlas.Build(atlas, relief);
            BlockGeometry[] blocks = DecorBlocks.Create(relief, fitted)
                .Concat(ShadowCasters.Create(map, atlas, surveys, relief))
                .ToArray();
            return new MapImport(
                atlas, fitted, blocks, MapObjectsJson.Write(map), Write(relief.Ground),
                MapImportReport.Create(map, atlas, fitted, relief, blocks));
        }

        private static byte[] Write(GroundRelief ground)
        {
            using (var stream = new MemoryStream())
            {
                GroundReliefFile.Write(ground, stream);
                return stream.ToArray();
            }
        }
    }
}
