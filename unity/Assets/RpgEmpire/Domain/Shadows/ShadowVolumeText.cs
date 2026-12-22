using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace RpgEmpire.Domain.Shadows
{
    /// <summary>
    /// Volumes d'ombre en texte, un élément par ligne (format décrit dans docs/volumes-ombre.md). Quatre décimales :
    /// deux sommets confondus le restent, les volumes relus sont donc toujours fermés.
    /// </summary>
    public static class ShadowVolumeText
    {
        private const string Header = "ombres";
        private const int Version = 1;

        /// <param name="blockSize">Celui donné au générateur.</param>
        public static void Write(
            TextWriter writer, IReadOnlyList<ShadowBlock> blocks,
            int blockSize = ShadowVolumeGenerator.DefaultBlockSize)
        {
            WriteLine(writer, $"{Header} {Version} {blockSize}");
            foreach (ShadowBlock block in blocks)
            {
                WriteLine(writer, $"b {block.Column} {block.Row}");
                foreach (ShadowVertex vertex in block.Mesh.Vertices)
                {
                    WriteLine(writer, $"s {vertex.X:0.####} {vertex.Y:0.####} {vertex.Z:0.####}");
                }

                IReadOnlyList<int> triangles = block.Mesh.Triangles;
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    WriteLine(writer, $"t {triangles[i]} {triangles[i + 1]} {triangles[i + 2]}");
                }

                foreach (CutoutPlate plate in block.Plates)
                {
                    int mirrored = plate.Mirrored ? 1 : 0;
                    FormattableString place = $"{plate.X:0.####} {plate.Bottom:0.####} {plate.Z:0.####}";
                    string position = place.ToString(CultureInfo.InvariantCulture);
                    WriteLine(writer, $"p {plate.ObjectId} {position} {plate.Width} {plate.Height} {mirrored}");
                }
            }
        }

        /// <exception cref="FormatException">Ligne illisible ; son numéro est dans le message.</exception>
        public static IReadOnlyList<ShadowBlock> Read(TextReader reader)
        {
            var blocks = new List<ShadowBlock>();
            var vertices = new List<ShadowVertex>();
            var triangles = new List<int>();
            var plates = new List<CutoutPlate>();
            int number = 0;
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                number++;
                string[] words = line.Split(' ');
                try
                {
                    if (number == 1)
                    {
                        CheckHeader(words);
                        continue;
                    }

                    switch (words[0])
                    {
                        case "b":
                            CheckCount(words, 3);
                            vertices = new List<ShadowVertex>();
                            triangles = new List<int>();
                            plates = new List<CutoutPlate>();
                            blocks.Add(new ShadowBlock(
                                Integer(words[1]), Integer(words[2]), new ShadowMesh(vertices, triangles), plates));
                            break;
                        case "s":
                            CheckCount(words, 4);
                            vertices.Add(new ShadowVertex(Number(words[1]), Number(words[2]), Number(words[3])));
                            break;
                        case "t":
                            CheckCount(words, 4);
                            for (int i = 1; i <= 3; i++)
                            {
                                triangles.Add(VertexIndex(words[i], vertices.Count));
                            }

                            break;
                        case "p":
                            CheckCount(words, 8);
                            plates.Add(new CutoutPlate(
                                words[1], Number(words[2]), Number(words[3]), Number(words[4]), Integer(words[5]),
                                Integer(words[6]), Flag(words[7])));
                            break;
                        case "":
                            CheckCount(words, 1);
                            break;
                        default:
                            throw new FormatException($"élément « {words[0]} » inconnu");
                    }
                }
                catch (FormatException error)
                {
                    throw new FormatException($"Volumes d'ombre, ligne {number} : {error.Message}", error);
                }
            }

            if (number == 0)
            {
                throw new FormatException("Volumes d'ombre : fichier vide.");
            }

            return blocks;
        }

        private static void CheckHeader(string[] words)
        {
            if (words.Length != 3 || words[0] != Header || Integer(words[1]) != Version)
            {
                throw new FormatException($"en-tête « {Header} {Version} » attendu");
            }
        }

        /// <summary>
        /// Un mot de trop vient d'une version plus récente : l'ignorer perdrait des données sans rien dire.
        /// </summary>
        private static void CheckCount(string[] words, int count)
        {
            if (words.Length != count)
            {
                throw new FormatException($"{words.Length} mots au lieu de {count}");
            }
        }

        private static bool Flag(string word) => word switch
        {
            "0" => false,
            "1" => true,
            _ => throw new FormatException($"« {word} » au lieu de 0 ou 1"),
        };

        private static int VertexIndex(string word, int count)
        {
            int index = Integer(word);
            return index >= 0 && index < count ? index : throw new FormatException($"sommet {index} absent du bloc");
        }

        private static int Integer(string word) => int.Parse(word, NumberStyles.Integer, CultureInfo.InvariantCulture);

        private static float Number(string word) => float.Parse(word, NumberStyles.Float, CultureInfo.InvariantCulture);

        private static void WriteLine(TextWriter writer, FormattableString line)
        {
            writer.Write(line.ToString(CultureInfo.InvariantCulture));
            writer.Write('\n');
        }
    }
}
