using System;
using System.Collections.Generic;
using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Tests.EditMode.Relief
{
    /// <summary>
    /// Compare le rendu avec un sprite à l'original : calques du bas, sprite, calques du haut. Le contour du
    /// sprite, arrondi au 1/256 de pixel, est ignoré sur un pixel.
    /// </summary>
    internal readonly struct CharacterCheck
    {
        private CharacterCheck(int visiblePixels, int wrongPixels)
        {
            VisiblePixels = visiblePixels;
            WrongPixels = wrongPixels;
        }

        /// <summary>Pixels du sprite non recouverts dans l'original.</summary>
        public int VisiblePixels { get; }

        public int WrongPixels { get; }

        public static CharacterCheck Run(
            ReliefMap map, GroundRelief ground, IEnumerable<ReliefMeshBlock> blocks, View view, TexelReader texels,
            DepthMode mode, Sprite sprite)
        {
            uint[] expected = LayerComposer.Compose(map, view, texels, sprite: sprite);
            uint[] actual = SoftwareRasterizer.Render(
                blocks, view, texels, mode, sprite: sprite, ground: ground.HeightAt(sprite.X, sprite.Line));
            int visible = 0;
            int wrong = 0;
            int width = view.Width * Pixels.TileSize;
            for (int i = 0; i < expected.Length; i++)
            {
                visible += expected[i] == Pixels.SpriteColor ? 1 : 0;
                if (expected[i] == actual[i])
                {
                    continue;
                }

                double x = view.X + (i % width + 0.5) / Pixels.TileSize;
                double line = view.Line + view.Height - (i / width + 0.5) / Pixels.TileSize;
                double toSide = Math.Abs(Math.Abs(x - sprite.X) - sprite.Width / 2);
                double toEnd = Math.Min(
                    Math.Abs(line - sprite.Line + sprite.Below), Math.Abs(line - sprite.Line - sprite.Height));
                wrong += Math.Min(toSide, toEnd) > 1.0 / Pixels.TileSize ? 1 : 0;
            }

            return new CharacterCheck(visible, wrong);
        }
    }
}
