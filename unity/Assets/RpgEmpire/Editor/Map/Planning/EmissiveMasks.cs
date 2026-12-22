using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>Texels lumineux des lampes, feux, vitres et lave (Data/tiles/emissif).</summary>
    public sealed class EmissiveMasks
    {
        public const int Channels = 2;

        private const int BytesPerPixel = 4;

        private readonly Dictionary<(string Tileset, int LocalId), (int Cell, int Channel)> _tiles =
            new Dictionary<(string, int), (int, int)>();

        private readonly TileImage _image;
        private readonly int _tileSize;
        private readonly int _columns;

        public EmissiveMasks(JObject source, TileImage image)
        {
            _image = image;
            _tileSize = (int)source["tileSize"]!;
            _columns = (int)source["columns"]!;
            const string file = "emissif.json";
            SurveyFields.Check(source, file, "version image tileSize columns count alwaysCount tiles");
            foreach (JToken tile in SurveyFields.CheckAll(source, file, "tiles", "tileset id cell activation kind"))
            {
                string activation = (string)tile["activation"]!;
                int channel = activation switch
                {
                    "always" => 0,
                    "night" => 1,
                    _ => throw new InvalidDataException($"Masque d'émission : activation « {activation} » inconnue."),
                };
                _tiles.Add(((string)tile["tileset"]!, (int)tile["id"]!), ((int)tile["cell"]!, channel));
            }
        }

        /// <summary>
        /// Deux octets par pixel, ligne du bas en premier : lumière permanente en rouge, lumière de nuit en vert.
        /// Null si la tuile n'éclaire pas.
        /// </summary>
        public byte[]? Read(string tileset, int localId)
        {
            if (!_tiles.TryGetValue((tileset, localId), out (int Cell, int Channel) tile))
            {
                return null;
            }

            int left = tile.Cell % _columns * _tileSize;
            int bottom = _image.Height - (((tile.Cell / _columns) + 1) * _tileSize);
            if (bottom < 0 || left + _tileSize > _image.Width)
            {
                throw new InvalidDataException($"Masque d'émission : case {tile.Cell} hors de l'image.");
            }

            var mask = new byte[_tileSize * _tileSize * Channels];
            for (int i = 0; i < _tileSize * _tileSize; i++)
            {
                int source = ((bottom + (i / _tileSize)) * _image.Width) + left + (i % _tileSize);
                mask[(i * Channels) + tile.Channel] = _image.Pixels[source * BytesPerPixel];
            }

            return mask;
        }
    }
}
