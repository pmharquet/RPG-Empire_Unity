using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>
    /// Texture de tuiles et son masque d'émission, sans doublon, au format de docs/rendu.md : tuiles jointives,
    /// numérotées de gauche à droite puis de haut en bas.
    /// </summary>
    public class TileSheet
    {
        public const int Columns = 64;

        /// <summary>Un numéro de tuile tient sur 12 bits dans le format de vertex.</summary>
        public const int MaxTiles = 4096;

        protected const int BytesPerPixel = 4;

        private readonly List<byte[]> _pixels = new List<byte[]>();
        private readonly List<byte[]?> _emission = new List<byte[]?>();
        private readonly Dictionary<string, int> _numbers = new Dictionary<string, int>();

        protected TileSheet(int tileWidth, int tileHeight)
        {
            TileWidth = tileWidth;
            TileHeight = tileHeight;
        }

        public int TileWidth { get; }

        public int TileHeight { get; }

        public int Width => Columns * TileWidth;

        public int Height => (Count + Columns - 1) / Columns * TileHeight;

        /// <summary>Nombre d'images.</summary>
        public int Count => _pixels.Count;

        /// <summary>Nombre d'images qui éclairent.</summary>
        public int EmissiveCount => _emission.Count(mask => mask != null);

        /// <summary>Image RGBA de l'atlas, ligne du bas en premier.</summary>
        public byte[] ToImage() => Compose(BytesPerPixel, number => _pixels[number]);

        /// <summary>Masque d'émission à la disposition de l'atlas (voir EmissiveMasks).</summary>
        public byte[] ToEmission() => Compose(EmissiveMasks.Channels, number => _emission[number]);

        /// <summary>Pixels RGBA d'une image, ligne du bas en premier.</summary>
        internal byte[] PixelsOf(int number) => _pixels[number];

        internal byte[]? EmissionOf(int number) => _emission[number];

        /// <summary>Deux tuiles de mêmes pixels restent distinctes si elles n'éclairent pas pareil.</summary>
        internal int Add(byte[] tile, byte[]? emission)
        {
            string hash = Hash(tile) + (emission == null ? "" : Hash(emission));
            if (!_numbers.TryGetValue(hash, out int number))
            {
                number = Count;
                if (number == MaxTiles)
                {
                    throw new InvalidDataException($"Plus de {MaxTiles} images de tuile, limite du format de vertex.");
                }

                _numbers.Add(hash, number);
                _pixels.Add(tile);
                _emission.Add(emission);
            }

            return number;
        }

        private byte[] Compose(int bytesPerPixel, Func<int, byte[]?> read)
        {
            int imageRowBytes = Width * bytesPerPixel;
            int tileRowBytes = TileWidth * bytesPerPixel;
            var image = new byte[imageRowBytes * Height];
            for (int number = 0; number < Count; number++)
            {
                if (!(read(number) is byte[] tile))
                {
                    continue;
                }

                int bottom = Height - (number / Columns + 1) * TileHeight;
                int left = number % Columns * tileRowBytes;
                for (int row = 0; row < TileHeight; row++)
                {
                    int target = (bottom + row) * imageRowBytes + left;
                    Buffer.BlockCopy(tile, row * tileRowBytes, image, target, tileRowBytes);
                }
            }

            return image;
        }

        private static string Hash(byte[] tile)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return Convert.ToBase64String(sha.ComputeHash(tile));
            }
        }
    }
}
