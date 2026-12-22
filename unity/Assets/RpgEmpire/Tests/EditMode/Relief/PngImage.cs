using System;
using System.IO;
using System.IO.Compression;

namespace RpgEmpire.Tests.EditMode.Relief
{
    /// <summary>Lecture et écriture de PNG 8 bits RGB, RGBA ou à palette, non entrelacés, le format des images du jeu.</summary>
    internal sealed class PngImage
    {
        private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

        public PngImage(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new byte[width * height * 4];
        }

        public int Width { get; }

        public int Height { get; }

        /// <summary>RGBA, première ligne en haut.</summary>
        public byte[] Pixels { get; }

        public static PngImage Read(string path)
        {
            byte[] file = File.ReadAllBytes(path);
            PngImage image = null;
            int channels = 0;
            byte[] palette = null;
            var compressed = new MemoryStream();
            for (int at = Signature.Length; at < file.Length;)
            {
                int length = ReadInt(file, at);
                string type = System.Text.Encoding.ASCII.GetString(file, at + 4, 4);
                int data = at + 8;
                if (type == "IHDR")
                {
                    channels = file[data + 9] == 6 ? 4 : file[data + 9] == 2 ? 3 : file[data + 9] == 3 ? 1 : 0;
                    if (file[data + 8] != 8 || channels == 0 || file[data + 12] != 0)
                    {
                        throw new InvalidDataException($"{path} : format PNG non géré.");
                    }

                    image = new PngImage(ReadInt(file, data), ReadInt(file, data + 4));
                }
                else if (type == "PLTE")
                {
                    palette = new byte[1024];
                    for (int i = 0; i < length; i++)
                    {
                        palette[i / 3 * 4 + i % 3] = file[data + i];
                        palette[i / 3 * 4 + 3] = 255;
                    }
                }
                else if (type == "tRNS")
                {
                    for (int i = 0; i < length; i++)
                    {
                        palette[i * 4 + 3] = file[data + i];
                    }
                }
                else if (type == "IDAT")
                {
                    compressed.Write(file, data, length);
                }

                at = data + length + 4;
            }

            image.Decode(compressed, channels, palette);
            return image;
        }

        public void Write(string path)
        {
            using (var output = new FileStream(path, FileMode.Create))
            {
                output.Write(Signature, 0, Signature.Length);
                var header = new byte[13];
                WriteInt(header, 0, Width);
                WriteInt(header, 4, Height);
                header[8] = 8;
                header[9] = 6;
                WriteChunk(output, "IHDR", header);

                var body = new MemoryStream();
                body.WriteByte(0x78);
                body.WriteByte(0x01);
                uint a = 1;
                uint b = 0;
                using (var deflate = new DeflateStream(body, CompressionLevel.Fastest, true))
                {
                    var row = new byte[Width * 4 + 1];
                    for (int y = 0; y < Height; y++)
                    {
                        Buffer.BlockCopy(Pixels, y * Width * 4, row, 1, Width * 4);
                        deflate.Write(row, 0, row.Length);
                        foreach (byte value in row)
                        {
                            a = (a + value) % 65521;
                            b = (b + a) % 65521;
                        }
                    }
                }

                var adler = new byte[4];
                WriteInt(adler, 0, (int)(b << 16 | a));
                body.Write(adler, 0, 4);
                WriteChunk(output, "IDAT", body.ToArray());
                WriteChunk(output, "IEND", new byte[0]);
            }
        }

        private void Decode(MemoryStream compressed, int channels, byte[] palette)
        {
            compressed.Position = 2;
            int stride = Width * channels;
            var row = new byte[stride];
            var previous = new byte[stride];
            using (var inflate = new DeflateStream(compressed, CompressionMode.Decompress))
            {
                for (int y = 0; y < Height; y++)
                {
                    int filter = inflate.ReadByte();
                    for (int read = 0; read < stride;)
                    {
                        int count = inflate.Read(row, read, stride - read);
                        read += count > 0 ? count : throw new EndOfStreamException();
                    }

                    for (int i = 0; i < stride; i++)
                    {
                        int left = i >= channels ? row[i - channels] : 0;
                        int corner = i >= channels ? previous[i - channels] : 0;
                        row[i] += (byte)Predict(filter, left, previous[i], corner);
                    }

                    for (int x = 0; x < Width; x++)
                    {
                        int target = (y * Width + x) * 4;
                        for (int c = 0; c < 4; c++)
                        {
                            Pixels[target + c] = channels == 1 ? palette[row[x] * 4 + c]
                                : c < channels ? row[x * channels + c] : (byte)255;
                        }
                    }

                    byte[] swap = previous;
                    previous = row;
                    row = swap;
                }
            }
        }

        private static int Predict(int filter, int left, int up, int corner)
        {
            switch (filter)
            {
                case 0: return 0;
                case 1: return left;
                case 2: return up;
                case 3: return (left + up) / 2;
                default:
                    int estimate = left + up - corner;
                    int toLeft = Math.Abs(estimate - left);
                    int toUp = Math.Abs(estimate - up);
                    int toCorner = Math.Abs(estimate - corner);
                    return toLeft <= toUp && toLeft <= toCorner ? left : toUp <= toCorner ? up : corner;
            }
        }

        private static int ReadInt(byte[] data, int at) =>
            data[at] << 24 | data[at + 1] << 16 | data[at + 2] << 8 | data[at + 3];

        private static void WriteInt(byte[] data, int at, int value)
        {
            for (int i = 0; i < 4; i++)
            {
                data[at + i] = (byte)(value >> (24 - 8 * i));
            }
        }

        private static void WriteChunk(Stream output, string type, byte[] data)
        {
            var bytes = new byte[data.Length + 12];
            WriteInt(bytes, 0, data.Length);
            System.Text.Encoding.ASCII.GetBytes(type, 0, 4, bytes, 4);
            Buffer.BlockCopy(data, 0, bytes, 8, data.Length);
            uint crc = uint.MaxValue;
            for (int i = 4; i < data.Length + 8; i++)
            {
                crc ^= bytes[i];
                for (int bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1;
                }
            }

            WriteInt(bytes, data.Length + 8, (int)~crc);
            output.Write(bytes, 0, bytes.Length);
        }
    }
}
