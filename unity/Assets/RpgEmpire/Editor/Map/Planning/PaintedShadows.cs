using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>
    /// Ombres dessinées dans la carte, à effacer puisque le soleil les recalcule : tuiles d'arbres et de corde à linge
    /// (ombres-peintes.json) et tuiles d'ombre (ombres-ambiantes.json). Le voile de forêt et quelques poses restent.
    /// </summary>
    public sealed class PaintedShadows
    {
        private const int BytesPerPixel = 4;

        private static readonly byte[] HaloColor = { 255, 144, 0 };

        private readonly Dictionary<(string Tileset, int LocalId), (int[] Pixels, int[] Halo, bool Remains)> _tiles =
            new Dictionary<(string, int), (int[], int[], bool)>();

        private readonly HashSet<(string Layer, int X, int Line, string Tileset, int LocalId)> _kept;

        private readonly HashSet<(string Layer, int X, int Line)> _veil = new HashSet<(string, int, int)>();

        /// <param name="source">ombres-peintes.json.</param>
        /// <param name="ambient">ombres-ambiantes.json.</param>
        public PaintedShadows(JObject source, JObject ambient)
        {
            const string file = "ombres-peintes.json";
            SurveyFields.Check(source, file, "conventions tuiles exceptions");
            foreach (JProperty tileset in ((JObject)source["tuiles"]!).Properties())
            {
                foreach (JProperty tile in ((JObject)tileset.Value).Properties())
                {
                    string name = $"{file}, {tileset.Name}, {tile.Name}";
                    SurveyFields.Check(tile.Value, name, "poses reste pixels halo");
                    string? rest = (string?)tile.Value["reste"];
                    bool remains = rest switch
                    {
                        "rien" => false,
                        "decoupe" => true,
                        "translucide" => true,
                        _ => throw new InvalidDataException($"{name} : reste « {rest} » inconnu de l'import."),
                    };
                    _tiles.Add(
                        (tileset.Name, int.Parse(tile.Name)),
                        (ReadNumbers(tile.Value["pixels"]), ReadNumbers(tile.Value["halo"]), remains));
                }
            }

            _kept = new HashSet<(string, int, int, string, int)>(
                ((JObject)source["exceptions"]!).Properties().SelectMany(layer => layer.Value.Select(place =>
                    (layer.Name, (int)place[0]!, (int)place[1]!, (string)place[2]!, (int)place[3]!))));

            // Seul le voile de forêt reste peint : le soleil recalcule les autres ombres.
            SurveyFields.Check(
                ambient, "ombres-ambiantes.json", "largeur hauteur conventions opacites voile ombresPortees");
            foreach (JProperty layer in ((JObject)ambient["voile"]!).Properties())
            {
                foreach (JToken run in layer.Value)
                {
                    for (int i = 0; i < (int)run[2]!; i++)
                    {
                        _veil.Add((layer.Name, (int)run[0]! + i, (int)run[1]!));
                    }
                }
            }
        }

        /// <summary>
        /// Vrai si une tuile classée ombre reste dessinée ici : voile de forêt, pose qui garde son dessin, ou halo qui
        /// reste une fois l'ombre effacée.
        /// </summary>
        public bool IsDrawn(string layer, int x, int line, string tileset, int localId) =>
            IsVeil(layer, x, line) || IsKept(layer, x, line, tileset, localId) || Remains(tileset, localId);

        /// <summary>Vrai si l'ombre peinte ici est le voile de forêt.</summary>
        public bool IsVeil(string layer, int x, int line) => _veil.Contains((layer, x, line));

        /// <summary>Vrai si la tuile montre autre chose que l'ombre à effacer.</summary>
        public bool Remains(string tileset, int localId) =>
            _tiles.TryGetValue((tileset, localId), out (int[] Pixels, int[] Halo, bool Remains) shadow)
            && shadow.Remains;

        /// <summary>Vrai si la tuile posée ici garde son dessin d'origine.</summary>
        public bool IsKept(string layer, int x, int line, string tileset, int localId) =>
            _kept.Contains((layer, x, line, tileset, localId));

        /// <summary>Copie des pixels RGBA de la tuile, sans son ombre ; ligne du bas en premier.</summary>
        public byte[] Erase(string tileset, int localId, byte[] pixels, int tileWidth)
        {
            if (!_tiles.TryGetValue((tileset, localId), out (int[] Pixels, int[] Halo, bool Remains) shadow))
            {
                return pixels;
            }

            var result = (byte[])pixels.Clone();
            for (int i = 0; i < shadow.Pixels.Length; i += 2)
            {
                for (int pixel = shadow.Pixels[i]; pixel < shadow.Pixels[i] + shadow.Pixels[i + 1]; pixel++)
                {
                    Set(pixel, 0, 0, 0, 0);
                }
            }

            for (int i = 0; i < shadow.Halo.Length; i += 3)
            {
                for (int pixel = shadow.Halo[i]; pixel < shadow.Halo[i] + shadow.Halo[i + 1]; pixel++)
                {
                    Set(pixel, HaloColor[0], HaloColor[1], HaloColor[2], (byte)shadow.Halo[i + 2]);
                }
            }

            return result;

            // Le relevé numérote les pixels ligne par ligne depuis le haut.
            void Set(int pixel, byte red, byte green, byte blue, byte alpha)
            {
                int row = (result.Length / BytesPerPixel / tileWidth) - 1 - (pixel / tileWidth);
                int target = ((row * tileWidth) + (pixel % tileWidth)) * BytesPerPixel;
                result[target] = red;
                result[target + 1] = green;
                result[target + 2] = blue;
                result[target + 3] = alpha;
            }
        }

        private static int[] ReadNumbers(JToken? values) =>
            values?.Select(value => (int)value).ToArray() ?? new int[0];
    }
}
