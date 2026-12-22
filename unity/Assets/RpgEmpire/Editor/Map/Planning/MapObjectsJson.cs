using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using RpgEmpire.Tiled;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>
    /// Écrit les calques d'objets en JSON compact, en coordonnées logiques, un objet par ligne. Les formes
    /// sont celles du fichier TMX : leur interprétation revient au domaine.
    /// </summary>
    public static class MapObjectsJson
    {
        public const int Version = 1;

        private static readonly HashSet<string> MonsterTypes =
            new HashSet<string> { "goblin", "ogre", "orc", "lucas", "rabbit", "rabbit-horned" };

        public static string Write(TiledMap map)
        {
            var text = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
            using (var json = new JsonTextWriter(text))
            {
                json.WriteStartObject();
                WriteNumber(json, "version", Version);
                WriteNumber(json, "width", map.Width);
                WriteNumber(json, "height", map.Height);
                WriteLayer(json, map, "collisions", "collision", WriteCollision);
                WriteLayer(json, map, "monsters", "mob", WriteMonster);
                WriteLayer(json, map, "zones", "zone", WriteZone);
                json.WriteWhitespace("\n");
                json.WriteEndObject();
            }

            return text + "\n";
        }

        private static void WriteLayer(
            JsonTextWriter json, TiledMap map, string property, string layer, Action<JsonTextWriter, TiledObject> write)
        {
            json.WritePropertyName(property);
            json.WriteStartArray();
            foreach (TiledObject item in map.GetObjectLayer(layer).Objects)
            {
                json.WriteWhitespace("\n");
                json.WriteStartObject();
                WriteNumber(json, "id", item.Id);
                try
                {
                    write(json, item);
                }
                catch (InvalidDataException e)
                {
                    throw new InvalidDataException($"{map.Path} : calque {layer}, objet {item.Id} : {e.Message}", e);
                }

                json.WriteEndObject();
            }

            json.WriteEndArray();
        }

        private static void WriteCollision(JsonTextWriter json, TiledObject item)
        {
            if (item.Shape == TiledShape.Point)
            {
                throw new InvalidDataException("un point ne peut pas être une collision.");
            }

            json.WritePropertyName("shape");
            json.WriteValue(item.Shape.ToString().ToLowerInvariant());
            if (item.Shape == TiledShape.Polygon)
            {
                WritePoints(json, item);
                return;
            }

            // Des bords plutôt qu'une taille : deux formes mitoyennes le restent exactement après l'arrondi.
            WriteNumber(json, "minX", item.Bounds.X);
            WriteNumber(json, "minY", item.Bounds.Y);
            WriteNumber(json, "maxX", item.Bounds.X + item.Bounds.Width);
            WriteNumber(json, "maxY", item.Bounds.Y + item.Bounds.Height);
        }

        private static void WriteMonster(JsonTextWriter json, TiledObject item)
        {
            if (item.Shape != TiledShape.Point || !MonsterTypes.Contains(item.Name))
            {
                throw new InvalidDataException($"point nommé d'après un monstre attendu, « {item.Name} » trouvé.");
            }

            json.WritePropertyName("type");
            json.WriteValue(item.Name);
            WriteNumber(json, "x", item.Bounds.X);
            WriteNumber(json, "y", item.Bounds.Y);
        }

        private static void WriteZone(JsonTextWriter json, TiledObject item)
        {
            if (item.Shape != TiledShape.Polygon || item.Name.Length == 0)
            {
                throw new InvalidDataException("polygone nommé attendu.");
            }

            json.WritePropertyName("name");
            json.WriteValue(item.Name);
            WritePoints(json, item);
        }

        private static void WritePoints(JsonTextWriter json, TiledObject item)
        {
            json.WritePropertyName("points");
            json.WriteStartArray();
            foreach (TiledVector vertex in item.Vertices)
            {
                json.WriteStartArray();
                json.WriteRawValue(Format(vertex.X));
                json.WriteRawValue(Format(vertex.Y));
                json.WriteEndArray();
            }

            json.WriteEndArray();
        }

        private static void WriteNumber(JsonTextWriter json, string property, double value)
        {
            json.WritePropertyName(property);
            json.WriteRawValue(Format(value));
        }

        // Six décimales (moins d'un millième de pixel) : texte identique sous Mono et .NET. « + 0.0 » efface -0.
        private static string Format(double value) =>
            (Math.Round(value, 6) + 0.0).ToString("0.######", CultureInfo.InvariantCulture);
    }
}
