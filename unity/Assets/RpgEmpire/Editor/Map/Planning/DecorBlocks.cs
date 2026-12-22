using System;
using System.Collections.Generic;
using System.Linq;
using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>Range le maillage du relief par matériau, dans les textures communes à tous les tilesets.</summary>
    internal static class DecorBlocks
    {
        public static IEnumerable<BlockGeometry> Create(ReliefPlan relief, FittedAtlas fitted) =>
            relief.Blocks.SelectMany(block => Create(block, relief, fitted));

        private static IEnumerable<BlockGeometry> Create(
            ReliefMeshBlock source, ReliefPlan relief, FittedAtlas fitted)
        {
            var surfaces = new SortedDictionary<DecorSurface, BlockGeometry>();

            // Les parties mélangées suivent les autres, dans leur ordre de dessin : un même maillage peut les réunir.
            foreach (ReliefMeshPart part in source.Parts)
            {
                for (int quad = 0; quad < part.Tiles.Count; quad++)
                {
                    if (!part.Blended)
                    {
                        Get(DecorSurface.Decor).AddQuad(part, quad, relief.TileOf(part.Tiles[quad]));
                        continue;
                    }

                    (int x, int line) = CellOf(part, quad);
                    Get(part.AboveCharacters ? DecorSurface.BlendedAbove : DecorSurface.BlendedBelow)
                        .AddQuad(part, quad, fitted.TileAt(LayerOf(part, quad), x, line));
                }
            }

            return surfaces.Values;

            BlockGeometry Get(DecorSurface surface)
            {
                if (!surfaces.TryGetValue(surface, out BlockGeometry geometry))
                {
                    geometry = new BlockGeometry(
                        source.X / ReliefMeshBuilder.BlockSize, source.Line / ReliefMeshBuilder.BlockSize, surface);
                    surfaces.Add(surface, geometry);
                }

                return geometry;
            }
        }

        /// <summary>Case où la tuile s'affiche : la hauteur ne la déplace pas à l'écran.</summary>
        internal static (int X, int Line) CellOf(ReliefMeshPart part, int quad)
        {
            Point3 bottomLeft = part.Positions[quad * 4];
            return ((int)Math.Round(bottomLeft.X), (int)Math.Round(bottomLeft.Y + bottomLeft.Z));
        }

        /// <summary>Calque de la carte, lu dans le niveau de tri (DepthOrder.TileLevel).</summary>
        private static int LayerOf(ReliefMeshPart part, int quad)
        {
            float level = part.Positions[quad * 4].Y + part.DepthOffsets[quad * 4];
            float lift = level < DepthOrder.AboveCharactersLevel ? level : level - DepthOrder.AboveCharactersLevel;
            return (int)Math.Round(lift / DepthOrder.LayerStep);
        }
    }
}
