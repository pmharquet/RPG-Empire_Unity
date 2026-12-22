using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using RpgEmpire.Domain.Relief;

namespace RpgEmpire.Tools.Occlusion
{
    /// <summary>
    /// Fait tourner le vrai code du relief et écrit ce que la carte graphique recevrait.
    /// Usage : extraire entree.json maillage.bin sol.bin
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] arguments)
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(arguments[0]));
            JsonElement root = document.RootElement;
            string[] tilesets = root.GetProperty("tilesets").EnumerateArray().Select(t => t.GetString()).ToArray();
            TileDefinition[] definitions = root.GetProperty("definitions").EnumerateArray()
                .Select(item => Definition(item, tilesets)).ToArray();
            int size = root.GetProperty("taille").GetInt32();
            var map = new ReliefMap(root.GetProperty("calques").EnumerateArray()
                .Select(item => Layer(item, definitions, size)).ToArray());
            var survey = new ReliefSurvey(
                root.GetProperty("niveaux").EnumerateArray().Select(line => line.GetString()).ToArray());
            PaintedObject[] objects = root.GetProperty("objets").EnumerateArray().Select(Painted).ToArray();

            GroundRelief ground = GroundSolver.Solve(map, survey);
            ReliefSurfaces surfaces = ReliefSurfaces.Build(map, ground, objects);
            List<ReliefMeshBlock> blocks = ReliefMeshBuilder.Build(map, surfaces);

            using var writer = new BinaryWriter(File.Create(arguments[1]));
            WriteOrder(writer);
            for (int line = 0; line <= size * 2; line++)
            {
                for (int x = 0; x <= size * 2; x++)
                {
                    float height = ground.HeightAt(x / 2.0, line / 2.0);
                    writer.Write(height);
                    writer.Write(DepthOrder.CharacterOffset(height));
                }
            }

            int count = 0;
            foreach (ReliefMeshPart part in blocks.SelectMany(block => block.Parts))
            {
                for (int i = 0; i < part.Tiles.Count; i++, count++)
                {
                    WriteQuad(writer, part, i);
                }
            }

            WriteGround(ground, size, arguments[2]);
            Console.WriteLine($"{count} quads, {ground.Conflicts.Count} conflits du solveur, {objects.Length} objets");
            return 0;
        }

        /// <summary>Hauteur du sol au pixel près en L, à la demi-tuile en x.</summary>
        private static void WriteGround(GroundRelief ground, int size, string path)
        {
            using var writer = new BinaryWriter(File.Create(path));
            for (int line = 0; line <= size * 48; line++)
            {
                for (int x = 0; x <= size * 2; x++)
                {
                    writer.Write(ground.HeightAt(x / 2.0, line / 48.0));
                }
            }
        }

        private static void WriteOrder(BinaryWriter writer)
        {
            writer.Write(DepthOrder.LayerStep);
            writer.Write(DepthOrder.CharacterLevel);
            writer.Write(DepthOrder.AboveCharactersLevel);
            writer.Write(DepthOrder.MaxBelowFeet);
            writer.Write(DepthOrder.MaxAboveFeet);
        }

        /// <summary>Six entiers, puis pour chaque coin : position, avance de profondeur, position dans l'image.</summary>
        private static void WriteQuad(BinaryWriter writer, ReliefMeshPart part, int quad)
        {
            int first = quad * 4;
            if (!part.Indices.Skip(quad * 6).Take(6).SequenceEqual(new[] { 0, 1, 2, 0, 2, 3 }.Select(i => first + i)))
            {
                throw new InvalidDataException("Découpage en triangles inattendu.");
            }

            Point3 corner = part.Positions[first];
            writer.Write((int)Math.Round(corner.X));
            writer.Write((int)Math.Round(corner.Y + corner.Z));
            writer.Write(part.Tileset);
            writer.Write(part.Tiles[quad].LocalId);
            writer.Write(part.Blended ? 1 : 0);
            writer.Write(part.Layer);
            for (int i = first; i < first + 4; i++)
            {
                writer.Write(part.Positions[i].X);
                writer.Write(part.Positions[i].Y);
                writer.Write(part.Positions[i].Z);
                writer.Write(part.DepthOffsets[i]);
                writer.Write(part.TilePositions[i].X);
                writer.Write(part.TilePositions[i].Y);
            }
        }

        private static TileDefinition Definition(JsonElement item, string[] tilesets)
        {
            int tileset = item.GetProperty("tileset").GetInt32();
            int id = item.GetProperty("id").GetInt32();
            var kind = Enum.Parse<TileKind>(item.GetProperty("kind").GetString(), true);
            return new TileDefinition(
                tileset, id, kind, Enum.Parse<TileOpacity>(item.GetProperty("opacite").GetString()),
                kind == TileKind.Top ? LedgeTiles.LowSidesOf(tilesets[tileset], id) : Sides.None);
        }

        private static ReliefLayer Layer(JsonElement item, TileDefinition[] definitions, int size)
        {
            var layer = new ReliefLayer(
                item.GetProperty("nom").GetString(), item.GetProperty("dessus").GetBoolean(), size, size);
            int cell = 0;
            foreach (JsonElement tile in item.GetProperty("cases").EnumerateArray())
            {
                // Case vide : -1. Sinon numéro de définition × 8 + retournements.
                int value = tile.GetInt32();
                if (value >= 0)
                {
                    layer[cell % size, cell / size] = new MapTile(definitions[value >> 3], (TileFlips)(value & 7));
                }

                cell++;
            }

            return layer;
        }

        private static PaintedObject Painted(JsonElement item) => new PaintedObject(
            item.GetProperty("ligne").GetInt32(), item.GetProperty("couche").GetBoolean(),
            item.GetProperty("tuiles").EnumerateArray().Select(tile => new PaintedObjectTile(
                tile[0].GetInt32(), tile[1].GetInt32(), tile[2].GetInt32(), tile[3].GetInt32())).ToArray());
    }
}
