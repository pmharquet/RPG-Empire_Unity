using System;
using System.IO;
using RpgEmpire.Tiled;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>Image RGBA 8 bits décodée, ligne du bas en premier (ordre d'Unity).</summary>
    public sealed class TileImage
    {
        private const int BytesPerPixel = 4;

        private readonly byte[] _pixels;

        public TileImage(int width, int height, byte[] pixels)
        {
            if (pixels.Length != width * height * BytesPerPixel)
            {
                throw new ArgumentException($"{pixels.Length} octets pour une image de {width}x{height}.");
            }

            Width = width;
            Height = height;
            _pixels = pixels;
        }

        public int Width { get; }

        public int Height { get; }

        /// <summary>RGBA, ligne du bas en premier.</summary>
        internal byte[] Pixels => _pixels;

        /// <summary>Copie les pixels d'une tuile ; la couleur des pixels invisibles est mise à zéro.</summary>
        public byte[] ReadTile(Tileset tileset, int localId)
        {
            if (Width != tileset.ImageWidth || Height != tileset.ImageHeight)
            {
                throw new InvalidDataException(
                    $"{tileset.ImagePath} : image de {Width}x{Height} px, "
                    + $"{tileset.Path} annonce {tileset.ImageWidth}x{tileset.ImageHeight}.");
            }

            TiledRect rect = tileset.GetPixelRect(localId);
            int rowBytes = tileset.TileWidth * BytesPerPixel;
            var tile = new byte[rowBytes * tileset.TileHeight];
            for (int row = 0; row < tileset.TileHeight; row++)
            {
                int source = (((int)rect.Y + row) * Width + (int)rect.X) * BytesPerPixel;
                Buffer.BlockCopy(_pixels, source, tile, row * rowBytes, rowBytes);
            }

            for (int i = 0; i < tile.Length; i += BytesPerPixel)
            {
                if (tile[i + 3] == 0)
                {
                    tile[i] = tile[i + 1] = tile[i + 2] = 0;
                }
            }

            return tile;
        }
    }
}
