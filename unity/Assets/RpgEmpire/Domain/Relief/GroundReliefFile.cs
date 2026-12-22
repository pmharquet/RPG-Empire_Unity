using System;
using System.IO;
using System.Text;

namespace RpgEmpire.Domain.Relief
{
    /// <summary>
    /// Terrain résolu, en binaire : le jeu le relit sans relancer GroundSolver. Petit boutiste : « GRND », version,
    /// largeur, hauteur (entiers de 32 bits), puis par case, ligne du bas en premier, les flottants de 32 bits
    /// bas gauche, haut gauche, haut droit et bas droit. Les hauteurs relues sont exactement celles écrites. Les
    /// conflits, qui ne servent qu'au contrôle, ne sont pas gardés.
    /// </summary>
    public static class GroundReliefFile
    {
        private const int Magic = 0x444E5247;
        private const int Version = 1;

        public static void Write(GroundRelief ground, Stream output)
        {
            using (var writer = new BinaryWriter(output, Encoding.UTF8, true))
            {
                writer.Write(Magic);
                writer.Write(Version);
                writer.Write(ground.Width);
                writer.Write(ground.Height);
                for (int cell = 0; cell < ground.Width * ground.Height; cell++)
                {
                    TileSurface surface = ground[cell % ground.Width, cell / ground.Width];
                    writer.Write(surface.BottomLeft);
                    writer.Write(surface.TopLeft);
                    writer.Write(surface.TopRight);
                    writer.Write(surface.BottomRight);
                }
            }
        }

        /// <exception cref="InvalidDataException">Autre format, autre version ou taille impossible.</exception>
        /// <exception cref="EndOfStreamException">Fichier tronqué.</exception>
        public static GroundRelief Read(Stream input)
        {
            using (var reader = new BinaryReader(input, Encoding.UTF8, true))
            {
                if (reader.ReadInt32() != Magic || reader.ReadInt32() != Version)
                {
                    throw new InvalidDataException("Relief : format ou version inconnus.");
                }

                int width = reader.ReadInt32();
                int height = reader.ReadInt32();
                if (width <= 0 || height <= 0 || (long)width * height > int.MaxValue / 16)
                {
                    throw new InvalidDataException($"Relief : taille {width} × {height} impossible.");
                }

                var surfaces = new TileSurface[width * height];
                for (int cell = 0; cell < surfaces.Length; cell++)
                {
                    float bottomLeft = reader.ReadSingle();
                    float topLeft = reader.ReadSingle();
                    float topRight = reader.ReadSingle();
                    surfaces[cell] = new TileSurface(bottomLeft, topLeft, topRight, reader.ReadSingle());
                }

                return new GroundRelief(width, height, surfaces, Array.Empty<ReliefConflict>());
            }
        }
    }
}
