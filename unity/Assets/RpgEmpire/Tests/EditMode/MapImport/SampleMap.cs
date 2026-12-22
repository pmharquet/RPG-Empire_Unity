using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using RpgEmpire.Editor.Map.Planning;
using RpgEmpire.Tiled;

namespace RpgEmpire.Tests.EditMode.MapImport
{
    /// <summary>Carte de 2x2 tuiles de 2x2 px, un tileset A de quatre tuiles, et ses relevés.</summary>
    internal static class SampleMap
    {
        public const string NoObjects =
            "<objectgroup id='2' name='collision'/><objectgroup id='3' name='mob'/><objectgroup id='4' name='zone'/>";

        /// <summary>Deux cases de 2x2 px, de valeurs 10 à 13 puis 20 à 23, ligne du bas en premier.</summary>
        private static readonly byte[] EmissivePixels = new byte[] { 10, 11, 20, 21, 12, 13, 22, 23 }
            .SelectMany(value => new byte[] { value, value, value, 255 }).ToArray();

        public static TiledMap Create(
            string csv, string tiles = "", string layer = "sol", string objects = NoObjects) =>
            Create(tiles, objects, (layer, csv));

        public static TiledMap Create(string tiles, string objects, params (string Name, string Csv)[] layers)
        {
            var files = new Dictionary<string, string>
            {
                ["m.tmx"] = "<map orientation='orthogonal' renderorder='right-down' width='2' height='2' tilewidth='2' "
                    + "tileheight='2' infinite='0'><tileset firstgid='1' source='a.tsx'/>"
                    + string.Concat(layers.Select((layer, i) => $"<layer id='{i + 10}' name='{layer.Name}' width='2' "
                        + $"height='2'><data encoding='csv'>{layer.Csv}</data></layer>"))
                    + objects + "</map>",
                ["a.tsx"] = "<tileset name='A' tilewidth='2' tileheight='2' tilecount='4' columns='2'>"
                    + $"<image source='a.png' width='4' height='4'/>{tiles}</tileset>",
            };
            return new TiledReader(path => new MemoryStream(Encoding.UTF8.GetBytes(files[path]))).ReadMap("m.tmx");
        }

        /// <param name="kinds">Nature des tuiles 0, 1, 2… ; une tuile sans nature n'est pas classée.</param>
        /// <param name="levels">Niveaux relevés, ligne du bas en premier.</param>
        /// <param name="objects">Contenu du tableau « objets ».</param>
        /// <param name="veil">Contenu de l'objet « voile ».</param>
        /// <param name="painted">Contenu du relevé des ombres peintes.</param>
        /// <param name="constructions">Contenu du relevé des constructions.</param>
        /// <param name="emissive">Tuiles lumineuses, dans une image de deux cases.</param>
        public static MapSurveys Surveys(
            string[] kinds, string levels = "'00','00'", string objects = "", string veil = "",
            string volumes = "ombres 1 20\n", string painted = "'tuiles':{},'exceptions':{}",
            string emissive = "", string constructions = "'auvents':[],'batiments':[],'tours':[],'remparts':[]")
        {
            string tiles = string.Join(",", kinds.Select((kind, id) => $"'{id}':{{'kind':'{kind}'}}"));
            JObject file = JObject.Parse($"{{'tileset':'A','tiles':{{{tiles}}}}}");
            return new MapSurveys(
                new[] { file }, new JObject[0],
                JObject.Parse($"{{'niveaux':[{levels}],'enfoncementEaux':{{'riviere':0.25}}}}"),
                JObject.Parse($"{{{constructions}}}"),
                JObject.Parse($"{{'objets':[{objects}]}}"), JObject.Parse($"{{'voile':{{{veil}}}}}"),
                JObject.Parse($"{{{painted}}}"),
                new EmissiveMasks(
                    JObject.Parse($"{{'tileSize':2,'columns':2,'tiles':[{emissive}]}}"),
                    new TileImage(4, 2, EmissivePixels)),
                new StringReader(volumes));
        }

        public static TileAtlas BuildAtlas(TiledMap map, Func<Tileset, int, byte[]> readTile) =>
            TileAtlas.Build(map, Surveys(new string[0]), readTile);

        /// <summary>Quatre pixels de la même couleur, aux alphas donnés (le dernier se répète).</summary>
        public static byte[] Pixels(int red, params byte[] alphas) => Enumerable.Range(0, 4)
            .SelectMany(i => new byte[] { (byte)red, 0, 0, i < alphas.Length ? alphas[i] : alphas[alphas.Length - 1] })
            .ToArray();
    }
}
