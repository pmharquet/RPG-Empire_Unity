using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Domain.Shadows;
using RpgEmpire.Tiled;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>
    /// Maillages invisibles qui projettent les ombres (docs/volumes-ombre.md) : volumes, plaques découpées et
    /// objets posés sur les toits. Sans normale, car le biais de normale d'URP ouvrirait des fentes.
    /// </summary>
    internal static class ShadowCasters
    {
        private const string RoofPose = "toit";

        /// <summary>En dessous, le recul bougerait l'ombre de moins d'un pixel : cas des cheminées.</summary>
        private const int MinFootPixels = 4;

        /// <summary>Hauteur gagnée par ligne d'écran sur un versant à 45° vu de face.</summary>
        private const float FrontSlope = 0.5f;

        private const float SlopeTolerance = 0.001f;

        private static readonly Point3 NoNormal = new Point3(0f, 0f, 0f);

        private static readonly Point3 Setback = new Point3(
            SunGeometry.DefaultSetback * SunGeometry.DirectionX,
            SunGeometry.DefaultSetback * SunGeometry.DirectionY,
            SunGeometry.DefaultSetback * SunGeometry.DirectionZ);

        public static IEnumerable<BlockGeometry> Create(
            TiledMap map, TileAtlas atlas, MapSurveys surveys, ReliefPlan relief)
        {
            var blocks = new SortedDictionary<(int Line, int Column), BlockGeometry>();
            Dictionary<string, PlateTile[]> patterns = surveys.Objects
                .ToDictionary(pattern => pattern.Id, pattern => pattern.Tiles.ToArray());
            var placed = new HashSet<(int Column, int Line, string Tileset, int LocalId)>(
                map.TileLayers.SelectMany(layer => layer.EnumerateTiles()).Select(item => (
                    item.Column, item.Line, map.Tilesets[item.Tile.TilesetIndex].Tileset.Name, item.Tile.LocalId)));
            foreach (ShadowBlock source in surveys.ShadowVolumes)
            {
                BlockGeometry block = Get(source.Column, source.Row);
                AddVolumes(block, source.Mesh, atlas);
                foreach (PlateMesh plates in PlateMeshBuilder.Build(source.Plates, patterns, IsOnMap))
                {
                    AddPlates(block, plates, ReliefPlan.FindTileset(map, plates.Tileset), atlas);
                }
            }

            AddRoofObjects();
            return blocks.Values.Where(block => block.Vertices.Count > 0);

            bool IsOnMap(int column, int line, PlateTile tile) =>
                placed.Contains((column, line, tile.Tileset, tile.LocalId));

            BlockGeometry Get(int column, int line)
            {
                if (!blocks.TryGetValue((line, column), out BlockGeometry block))
                {
                    block = new BlockGeometry(column, line, DecorSurface.ShadowCaster);
                    blocks.Add((line, column), block);
                }

                return block;
            }

            // Leur hauteur dépend du toit construit : leur propre dessin projette, reculé comme les volumes.
            void AddRoofObjects()
            {
                var shifts = new Dictionary<PaintedObjectTile, Point3>();
                foreach ((ObjectPattern pattern, PaintedObject item) in relief.Objects
                    .Where(item => item.Pattern.Pose == RoofPose))
                {
                    float back = FootShift(pattern, item, relief, map.TileHeight);
                    var shift = new Point3(Setback.X, Setback.Y - back, Setback.Z + back);
                    foreach (PaintedObjectTile tile in item.Tiles)
                    {
                        shifts[tile] = shift;
                    }
                }

                foreach (ReliefMeshBlock source in relief.Blocks)
                {
                    // Sans les parties mélangées : la fumée, sans pixel opaque, ne projette rien, et une tuile à la
                    // fois découpée et mélangée figure déjà dans une partie découpée.
                    foreach (ReliefMeshPart part in source.Parts.Where(part => !part.Blended))
                    {
                        for (int quad = 0; quad < part.Tiles.Count; quad++)
                        {
                            (int x, int line) = DecorBlocks.CellOf(part, quad);
                            TileDefinition definition = part.Tiles[quad];
                            if (shifts.TryGetValue(
                                new PaintedObjectTile(x, line, part.Tileset, definition.LocalId), out Point3 shift))
                            {
                                Get(source.X / ReliefMeshBuilder.BlockSize, source.Line / ReliefMeshBuilder.BlockSize)
                                    .AddQuad(part, quad, relief.TileOf(definition), shift, NoNormal);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Recul, vers le bas et vers le nord, du dessin qui projette l'ombre d'une lucarne de face. Le relief la
        /// dresse au bas de sa case, alors que ses pieds sont dessinés plus haut sur le versant : l'ombre partirait
        /// trop à droite et la lumière passerait dessous. Sa place à l'écran ne change pas.
        /// </summary>
        private static float FootShift(ObjectPattern pattern, PaintedObject item, ReliefPlan relief, int tileHeight)
        {
            ReliefMap map = relief.Map;
            if (pattern.FootPixels < MinFootPixels)
            {
                return 0f;
            }

            PaintedObjectTile[] tiles = item.Tiles
                .Where(tile => tile.X >= 0 && tile.X < map.Width && tile.Line >= 0 && tile.Line < map.Height).ToArray();
            int first = Enumerable.Range(0, map.Layers.Count).FirstOrDefault(layer => tiles.Any(tile =>
                map.Layers[layer][tile.X, tile.Line].Definition is TileDefinition placed
                && placed.Tileset == tile.Tileset && placed.LocalId == tile.LocalId));
            PaintedObjectTile[] feet = tiles.Where(tile => tile.Line == item.FootLine).ToArray();
            return first > 0 && feet.Length > 0
                && feet.All(tile => IsFrontSlope(relief.Surfaces[first - 1, tile.X, tile.Line]))
                ? pattern.FootPixels * (1f - FrontSlope) / tileHeight : 0f;
        }

        private static bool IsFrontSlope(TileSurface surface) =>
            Math.Abs(surface.TopLeft - surface.BottomLeft - FrontSlope) < SlopeTolerance
            && Math.Abs(surface.TopRight - surface.BottomRight - FrontSlope) < SlopeTolerance;

        private static void AddVolumes(BlockGeometry block, ShadowMesh mesh, TileAtlas atlas)
        {
            if (mesh.Vertices.Count == 0)
            {
                return;
            }

            // Le shader découpe d'après l'atlas : les volumes y visent le milieu d'une tuile pleine.
            AtlasTile solid = atlas.SolidTile
                ?? throw new InvalidDataException("Aucune tuile opaque dans l'atlas pour les volumes d'ombre.");
            int first = block.Vertices.Count;
            foreach (ShadowVertex vertex in mesh.Vertices)
            {
                block.AddVertex(new DecorVertex(
                    new Point3(vertex.X, vertex.Y, vertex.Z), NoNormal, new Point2(0.5f, 0.5f), solid, 0f));
            }

            for (int i = 0; i < mesh.Triangles.Count; i += 3)
            {
                block.AddTriangle(
                    first + mesh.Triangles[i], first + mesh.Triangles[i + 1], first + mesh.Triangles[i + 2]);
            }
        }

        private static void AddPlates(BlockGeometry block, PlateMesh plates, int tileset, TileAtlas atlas)
        {
            int first = block.Vertices.Count;
            for (int vertex = 0; vertex < plates.Texels.Count; vertex++)
            {
                PlateTexel texel = plates.Texels[vertex];
                if (!atlas.TryGetTile(tileset, texel.LocalId, out AtlasTile? tile))
                {
                    throw new InvalidDataException(
                        $"Plaque d'ombre : tuile {plates.Tileset}:{texel.LocalId} vide ou absente de la carte.");
                }

                ShadowVertex position = plates.Mesh.Vertices[vertex];
                block.AddVertex(new DecorVertex(
                    new Point3(position.X, position.Y, position.Z), NoNormal, new Point2(texel.U, texel.V), tile, 0f));
            }

            IReadOnlyList<int> triangles = plates.Mesh.Triangles;
            for (int i = 0; i < triangles.Count; i += 3)
            {
                block.AddTriangle(first + triangles[i], first + triangles[i + 1], first + triangles[i + 2]);
            }
        }
    }
}
