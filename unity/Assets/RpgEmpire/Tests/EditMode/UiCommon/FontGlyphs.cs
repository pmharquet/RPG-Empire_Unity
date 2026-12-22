using System.Collections.Generic;
using System.IO;
using System.Text;

namespace RpgEmpire.Tests.EditMode.UiCommon
{
    /// <summary>Lit les caractères d'une police TrueType : table cmap, format 4.</summary>
    internal static class FontGlyphs
    {
        private const int UnicodeFormat = 4;

        public static HashSet<int> Read(string path)
        {
            byte[] font = File.ReadAllBytes(path);
            int cmap = FindTable(font, "cmap");
            for (int i = 0; i < UShort(font, cmap + 2); i++)
            {
                int table = cmap + (int)UInt(font, cmap + 4 + 8 * i + 4);
                if (UShort(font, table) == UnicodeFormat)
                {
                    return ReadSegments(font, table);
                }
            }

            throw new InvalidDataException($"Aucune table cmap de format {UnicodeFormat} dans {path}.");
        }

        private static HashSet<int> ReadSegments(byte[] font, int table)
        {
            var characters = new HashSet<int>();
            int size = UShort(font, table + 6);
            int ends = table + 14;
            int starts = ends + size + 2;
            int deltas = starts + size;
            int offsets = deltas + size;
            for (int segment = 0; segment < size; segment += 2)
            {
                int start = UShort(font, starts + segment);
                int offset = UShort(font, offsets + segment);
                for (int character = start; character <= UShort(font, ends + segment); character++)
                {
                    int glyph = offset == 0
                        ? character
                        : UShort(font, offsets + segment + offset + 2 * (character - start));
                    bool isMissing = offset == 0
                        ? ((glyph + UShort(font, deltas + segment)) & 0xFFFF) == 0
                        : glyph == 0;
                    if (!isMissing && character != 0xFFFF)
                    {
                        characters.Add(character);
                    }
                }
            }

            return characters;
        }

        private static int FindTable(byte[] font, string tag)
        {
            for (int record = 12; record < 12 + 16 * UShort(font, 4); record += 16)
            {
                if (Encoding.ASCII.GetString(font, record, 4) == tag)
                {
                    return (int)UInt(font, record + 8);
                }
            }

            throw new InvalidDataException($"Table {tag} absente.");
        }

        private static int UShort(byte[] font, int index) => (font[index] << 8) | font[index + 1];

        private static uint UInt(byte[] font, int index) =>
            ((uint)UShort(font, index) << 16) | (uint)UShort(font, index + 2);
    }
}
