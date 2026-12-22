using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Newtonsoft.Json.Linq;
using RpgEmpire.Domain.Shadows;

namespace RpgEmpire.Tests.EditMode.Shadows
{
    /// <summary>
    /// Lit les relevés du dépôt. Sert de référence à l'import : correspondance des clés JSON, et couverture du sol
    /// déduite des tuiles posées.
    /// </summary>
    internal static class SurveyReader
    {
        public const string ObjectsPath = "Data/tiles/toits-decors/objets.json";

        private const string DataRoot = "unity/Assets/RpgEmpire/Data/";
        private const uint GidMask = 0x0FFFFFFF;
        private const string MillWheel = "Waterwheel";

        /// <summary>Volumes livrés, à côté des relevés dont ils viennent.</summary>
        public static string VolumesPath => Path.Combine(
            Path.GetDirectoryName(Find(DataRoot + "relief/constructions.json")!)!, "..", "ombres", "volumes.txt");

        /// <param name="hasObjects">Faux si objets.json n'est pas encore dans la branche.</param>
        public static ShadowSources ReadMap(out bool hasObjects)
        {
            JObject relief = Parse(Find(DataRoot + "relief/relief.json")!);
            JObject constructions = Parse(Find(DataRoot + "relief/constructions.json")!);
            string[] levels = relief["niveaux"]!.Select(line => (string)line!).ToArray();
            string? objects = Find(DataRoot + ObjectsPath.Substring("Data/".Length)) ?? Find(ObjectsPath);
            hasObjects = objects != null;
            Dictionary<string, (string Set, int Id)?[]> layers = ReadLayers();
            ObjectPlacement[] placed = objects == null ? Array.Empty<ObjectPlacement>() : ReadObjects(Parse(objects));
            return new ShadowSources
            {
                Levels = levels,
                Cover = ReadCover(levels, layers),
                WaterDepth = (float)relief["enfoncementEaux"]!["riviere"]!,
                Slopes = ReadSlopes(relief),
                Bridges = relief["ponts"]!.Select(ReadBridge).ToArray(),
                Buildings = constructions["batiments"]!.Select(ReadBuilding).ToArray(),
                Towers = constructions["tours"]!.Select(ReadTower).ToArray(),
                Walls = constructions["remparts"]!.Select(ReadWall).ToArray(),
                Awnings = constructions["auvents"]!.Select(ReadAwning).ToArray(),
                Objects = placed.Concat(ReadSingleTiles(layers, levels[0].Length, levels.Length)).ToArray(),
            };
        }

        private static SlopeSurvey[] ReadSlopes(JObject relief)
        {
            IEnumerable<SlopeSurvey> stairs = relief["escaliers"]!.Select(item => new SlopeSurvey
            {
                X0 = Int(item, "x0"),
                X1 = Int(item, "x1"),
                Row0 = Int(item, "l0"),
                Row1 = Int(item, "l1"),
                SouthLevel = Int(item, "niveauBas"),
                NorthLevel = Int(item, "niveauHaut"),
            });
            IEnumerable<SlopeSurvey> ramps = relief["raccords"]!
                .Where(item => (string)item["type"]! == "pente")
                .Select(item =>
                {
                    bool descends = (string)item["descendVers"]! == "nord";
                    JToken cells = item["cases"]!;
                    return new SlopeSurvey
                    {
                        X0 = cells.Min(cell => (int)cell[0]!),
                        X1 = cells.Max(cell => (int)cell[1]!),
                        Row0 = cells.Min(cell => (int)cell[2]!),
                        Row1 = cells.Max(cell => (int)cell[2]!),
                        SouthLevel = Int(item, descends ? "niveauHaut" : "niveauBas"),
                        NorthLevel = Int(item, descends ? "niveauBas" : "niveauHaut"),
                    };
                });
            return stairs.Concat(ramps).ToArray();
        }

        private static BridgeSurvey ReadBridge(JToken item) => new BridgeSurvey
        {
            Id = (string)item["id"]!,
            X0 = Int(item, "x0"),
            X1 = Int(item, "x1"),
            Row0 = Int(item, "l0"),
            Row1 = Int(item, "l1"),
            DeckLevel = Int(item, "niveauTablier"),
            UnderLevel = Int(item, "niveauDessous"),
            OverWater = (string)item["dessous"]! == "eau",
        };

        private static BuildingSurvey ReadBuilding(JToken item) => new BuildingSurvey
        {
            Id = (string)item["id"]!,
            X0 = Int(item, "x0"),
            X1 = Int(item, "x1"),
            FootRow = Int(item, "pied"),
            FootLevel = Int(item, "niveauPied"),
            FacadeHeight = (int?)item["hauteurFacade"],
            Roof = (string)item["toit"]! switch
            {
                "deux-pans-faitage-est-ouest" => RoofKind.EastWestRidge,
                "deux-pans-faitage-nord-sud" => RoofKind.NorthSouthRidge,
                "terrasse" => RoofKind.Terrace,
                "crenele" => RoofKind.Crenellated,
                "aucun" => RoofKind.None,
                string other => throw new InvalidDataException("Toit inconnu : " + other),
            },
            RoofTopRow = (int?)item["toitL1"],
            RoofRows = (int?)item["lignesToit"] ?? 0,
            GableHeight = (int?)item["hauteurPignon"] ?? 0,
            Depth = (int?)item["profondeurEstimee"],
        };

        private static TowerSurvey ReadTower(JToken item) => new TowerSurvey
        {
            Id = (string)item["id"]!,
            X0 = Int(item, "x0"),
            X1 = Int(item, "x1"),
            FootRow = Int(item, "pied"),
            FootLevel = Int(item, "niveauPied"),
            ShaftHeight = Int(item, "hauteurFut"),
            HasCone = (string)item["sommet"]! == "cone",
        };

        private static WallSurvey ReadWall(JToken item) => new WallSurvey
        {
            Id = (string)item["id"]!,
            X0 = Int(item, "x0"),
            X1 = Int(item, "x1"),
            Row0 = Int(item, "l0"),
            Row1 = Int(item, "l1"),
            FootLevel = Int(item, "niveauPied"),
            Height = Int(item, "hauteur"),
        };

        private static AwningSurvey ReadAwning(JToken item) => new AwningSurvey
        {
            Id = (string)item["id"]!,
            X0 = Int(item, "x0"),
            X1 = Int(item, "x1"),
            FootRow = Int(item, "pied"),
            FootLevel = Int(item, "niveauPied"),
            Height = Int(item, "hauteur"),
            IsSloped = (string)item["toit"]! == "pan",
            RoofTopRow = Int(item, "toitL1"),
        };

        private static ObjectPlacement[] ReadObjects(JObject file) => file["objets"]!
            .Where(item => (string)item["pose"]! == "debout" || (string)item["pose"]! == "falaise")
            .SelectMany(item => item["occurrences"]!.Select(place => new ObjectPlacement
            {
                Id = (string)item["id"]!,
                X = Int(place, "x"),
                FootRow = Int(place, "ligne"),
                FootPixels = Int(item, "piedsPx"),
                Width = Int(item, "largeur"),
                Height = Int(item, "hauteur"),
                Mirrored = (bool?)place["miroir"] ?? false,
            }))
            .ToArray();

        /// <summary>Tuiles seules, absentes d'objets.json : linge pendu entre deux maisons, roue du moulin.</summary>
        private static IEnumerable<ObjectPlacement> ReadSingleTiles(
            IReadOnlyDictionary<string, (string Set, int Id)?[]> layers, int width, int height)
        {
            foreach (var layer in layers.Values)
            {
                for (int cell = 0; cell < layer.Length; cell++)
                {
                    if (layer[cell] is (string set, int tile) && ObjectShadowCatalog.CastsShadow($"{set}:{tile}"))
                    {
                        yield return new ObjectPlacement
                        {
                            Id = $"{set}:{tile}",
                            X = cell % width,
                            FootRow = height - 1 - (cell / width),
                            FootPixels = set == MillWheel ? MillWheelFoot(tile) : 0,
                            Width = 1,
                            Height = 1,
                        };
                    }
                }
            }
        }

        /// <summary>
        /// Les trois rangées de la roue se dressent au même plan, un quart de tuile derrière le bas de la première. La
        /// planche a neuf colonnes, rangée du haut d'abord.
        /// </summary>
        private static int MillWheelFoot(int tile) => 12 - (48 * (2 - (tile / 9)));

        private static Dictionary<string, (string Set, int Id)?[]> ReadLayers()
        {
            XElement root = XDocument.Load(Find("assets/rpg-map.tmx")!).Root!;
            (int First, string Name)[] sets = root.Elements("tileset")
                .Select(set => (
                    First: (int)set.Attribute("firstgid")!,
                    Name: Path.GetFileNameWithoutExtension((string)set.Attribute("source")!)))
                .OrderBy(set => set.First)
                .ToArray();
            return root.Elements("layer").ToDictionary(
                layer => (string)layer.Attribute("name")!,
                layer => layer.Element("data")!.Value.Split(',')
                    .Select(text => Resolve(uint.Parse(text, CultureInfo.InvariantCulture) & GidMask, sets))
                    .ToArray());
        }

        private static string[] ReadCover(
            string[] levels, IReadOnlyDictionary<string, (string Set, int Id)?[]> layers)
        {
            int width = levels[0].Length;
            int height = levels.Length;
            var kinds = new Dictionary<string, JObject>(StringComparer.Ordinal);
            var cover = new char[height][];
            for (int row = 0; row < height; row++)
            {
                cover[row] = new string(GroundCover.None, width).ToCharArray();
                for (int x = 0; x < width; x++)
                {
                    int cell = ((height - 1 - row) * width) + x;
                    if (char.IsDigit(levels[row][x]) && IsWater(layers, cell, kinds))
                    {
                        cover[row][x] = GroundCover.SunkenWater;
                    }
                }
            }

            return cover.Select(line => new string(line)).ToArray();
        }

        /// <summary>Dernière tuile de sol classée : l'eau ne compte que si rien de plein ne la recouvre.</summary>
        private static bool IsWater(
            IReadOnlyDictionary<string, (string Set, int Id)?[]> layers, int cell, IDictionary<string, JObject> kinds)
        {
            foreach (string layer in new[] { "sol-3", "sol-2", "sol-1" })
            {
                if (!(layers[layer][cell] is (string set, int id)))
                {
                    continue;
                }

                if (!kinds.TryGetValue(set, out JObject? tiles))
                {
                    tiles = (JObject)Parse(Find(DataRoot + "tiles/sols-murs/" + set + ".json")!)["tiles"]!;
                    kinds.Add(set, tiles);
                }

                string kind = (string)tiles[id.ToString(CultureInfo.InvariantCulture)]!["kind"]!;
                if (kind != "overlay" && kind != "shadow" && kind != "prop")
                {
                    return kind == "water";
                }
            }

            return false;
        }

        private static (string Set, int Id)? Resolve(uint gid, (int First, string Name)[] sets)
        {
            if (gid == 0)
            {
                return null;
            }

            (int first, string name) = sets.Last(set => set.First <= gid);
            return (name, (int)gid - first);
        }

        private static int Int(JToken item, string key) => (int)item[key]!;

        private static JObject Parse(string path) => JObject.Parse(File.ReadAllText(path));

        /// <summary>Remonte depuis ce source, puis depuis le dossier courant.</summary>
        private static string? Find(string relativePath, [CallerFilePath] string source = "")
        {
            foreach (string? start in new[] { Path.GetDirectoryName(source), Directory.GetCurrentDirectory() })
            {
                if (string.IsNullOrEmpty(start))
                {
                    continue;
                }

                for (DirectoryInfo? folder = new DirectoryInfo(start); folder != null; folder = folder.Parent)
                {
                    string candidate = Path.Combine(folder.FullName, relativePath);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }
    }
}
