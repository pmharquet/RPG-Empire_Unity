using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json.Linq;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Editor.Map.Planning;
using RpgEmpire.Tiled;

namespace RpgEmpire.Tests.EditMode.Relief
{
    /// <summary>assets/rpg-map.tmx, classement de Data/tiles et relevé de Data/relief, convertis pour le relief.</summary>
    internal sealed class GameMap
    {
        private const string DataFolder = "unity/Assets/RpgEmpire/Data";
        private const string UnderFolder = "sols-murs";

        private static readonly Lazy<GameMap> Shared = new Lazy<GameMap>(() => new GameMap());

        private readonly TiledMap _tiled;
        private readonly PngImage[] _images;
        private readonly Dictionary<(int, int, bool, bool), TileDefinition> _definitions =
            new Dictionary<(int, int, bool, bool), TileDefinition>();

        /// <summary>Règle de l'import : les mêmes ombres peintes restent dessinées ici et en jeu.</summary>
        private readonly PaintedShadows _shadows;

        /// <summary>Clé « tuiles » d'ombres-peintes.json : pixels d'ombre à effacer, par tileset et par tuile.</summary>
        private readonly JObject _paintedShadows;

        private readonly Dictionary<string, Dictionary<int, TileKind>> _under;
        private readonly Dictionary<string, Dictionary<int, TileKind>> _above;

        private GameMap()
        {
            List<string> files = Directory
                .GetFiles(Path.Combine(DataPath, "tiles"), "*.json", SearchOption.AllDirectories)
                .OrderBy(file => file, StringComparer.Ordinal).ToList();
            _under = ReadKinds(files.Where(file => file.Contains(UnderFolder)));
            _above = ReadKinds(files.Where(file => !file.Contains(UnderFolder)));

            _tiled = new TiledReader().ReadMap(FindInRepository("assets/rpg-map.tmx"));
            _images = new PngImage[_tiled.Tilesets.Count];
            JObject painted = JObject.Parse(File.ReadAllText(Path.Combine(DataPath, "tiles/ombres-peintes.json")));
            _paintedShadows = (JObject)painted["tuiles"];
            _shadows = new PaintedShadows(
                painted, JObject.Parse(File.ReadAllText(Path.Combine(DataPath, "tiles/ombres-ambiantes.json"))));

            Map = new ReliefMap(_tiled.TileLayers.Select(Convert).ToList());
            Data = JObject.Parse(File.ReadAllText(Path.Combine(DataPath, "relief/relief.json")));
            Survey = new ReliefSurvey(Data["niveaux"].ToObject<List<string>>());
            Objects = ReadObjects(
                JObject.Parse(File.ReadAllText(files.Single(file => Path.GetFileName(file) == "objets.json"))));
            Ground = GroundSolver.Solve(Map, Survey);
            ConstructionData = JObject.Parse(File.ReadAllText(Path.Combine(DataPath, "relief/constructions.json")));
            Constructions = ReadConstructions(ConstructionData);
            Surfaces = ReliefSurfaces.Build(Map, Ground, Objects, Constructions);
            Blocks = ReliefMeshBuilder.Build(Map, Surfaces);
        }

        public static GameMap Instance => Shared.Value;

        /// <summary>Faux tant que le relevé et les fichiers de Data/tiles ne sont pas tous dans le dépôt.</summary>
        public static bool IsAvailable => DataPath != null && new[]
        {
            "relief/relief.json", "relief/constructions.json", "tiles/toits-decors/objets.json", "tiles/ombres-ambiantes.json",
            "tiles/ombres-peintes.json",
        }.All(file => File.Exists(Path.Combine(DataPath, file)));

        /// <summary>relief.json complet, pour les contrôles.</summary>
        public JObject Data { get; }

        public ReliefSurvey Survey { get; }

        public List<PaintedObject> Objects { get; }

        /// <summary>constructions.json complet, pour les contrôles.</summary>
        public JObject ConstructionData { get; }

        public List<SurveyedConstruction> Constructions { get; }

        /// <summary>Dossier Data, remplaçable par la variable RELIEF_DATA.</summary>
        private static string DataPath =>
            Environment.GetEnvironmentVariable("RELIEF_DATA") ?? FindInRepository(DataFolder);

        public ReliefMap Map { get; }

        public GroundRelief Ground { get; }

        public ReliefSurfaces Surfaces { get; }

        public List<ReliefMeshBlock> Blocks { get; }

        public SortedDictionary<string, int> Unclassified { get; } = new SortedDictionary<string, int>();

        public uint Texel(TileDefinition tile, int frame, int x, int y)
        {
            PngImage image = Image(tile.Tileset);
            int id = tile.Frames[frame % tile.Frames.Count];
            int columns = _tiled.Tilesets[tile.Tileset].Tileset.Columns;
            int at = ((id / columns * Pixels.TileSize + y) * image.Width + id % columns * Pixels.TileSize + x) * 4;
            return Pixels.Pack(image.Pixels[at], image.Pixels[at + 1], image.Pixels[at + 2], image.Pixels[at + 3]);
        }

        /// <summary>
        /// Points où les pieds du joueur peuvent se trouver, tirés dans la zone. Les formes de collision sont
        /// réduites à leur boîte : quelques endroits libres sont écartés, aucun endroit bloqué n'est gardé.
        /// </summary>
        public List<TiledVector> WalkablePoints(View view, int count, int seed)
        {
            const double halfWidth = 15.0 / 48;
            const double depth = 20.0 / 48;
            List<TiledRect> obstacles = _tiled.GetObjectLayer("collision").Objects
                .Select(item => item.Bounds)
                .Where(box => box.X < view.X + view.Width + 1 && box.X + box.Width > view.X - 1
                    && box.Y < view.Line + view.Height + 1 && box.Y + box.Height > view.Line - 1)
                .ToList();
            var random = new Random(seed);
            var points = new List<TiledVector>();
            for (int attempt = 0; attempt < count * 200 && points.Count < count; attempt++)
            {
                double x = view.X + random.NextDouble() * view.Width;
                double line = view.Line + random.NextDouble() * view.Height;
                if (!obstacles.Any(box => box.X < x + halfWidth && box.X + box.Width > x - halfWidth
                    && box.Y < line + depth && box.Y + box.Height > line))
                {
                    points.Add(new TiledVector(x, line));
                }
            }

            return points;
        }

        /// <summary>Fichier ou dossier du dépôt, cherché en remontant depuis ce source ; null s'il n'existe pas.</summary>
        public static string FindInRepository(string relativePath, [CallerFilePath] string source = "")
        {
            foreach (string start in new[] { Path.GetDirectoryName(source), Directory.GetCurrentDirectory() })
            {
                for (DirectoryInfo folder = new DirectoryInfo(start); folder != null; folder = folder.Parent)
                {
                    string candidate = Path.Combine(folder.FullName, relativePath);
                    if (File.Exists(candidate) || Directory.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }

        private static Dictionary<string, Dictionary<int, TileKind>> ReadKinds(IEnumerable<string> files)
        {
            var kinds = new Dictionary<string, Dictionary<int, TileKind>>();
            foreach (string file in files)
            {
                var root = JToken.Parse(File.ReadAllText(file)) as JObject;
                if (!(root?["tiles"] is JObject tiles))
                {
                    continue;
                }

                string tileset = (string)root["tileset"] ?? Path.GetFileNameWithoutExtension(file);
                if (!kinds.TryGetValue(tileset, out Dictionary<int, TileKind> byId))
                {
                    kinds[tileset] = byId = new Dictionary<int, TileKind>();
                }

                foreach (JProperty tile in tiles.Properties())
                {
                    byId[int.Parse(tile.Name)] = (TileKind)Enum.Parse(typeof(TileKind), (string)tile.Value["kind"], true);
                }
            }

            return kinds;
        }

        private List<PaintedObject> ReadObjects(JObject root)
        {
            var tilesets = new Dictionary<string, int>();
            for (int i = 0; i < _tiled.Tilesets.Count; i++)
            {
                tilesets[Path.GetFileNameWithoutExtension(_tiled.Tilesets[i].Tileset.Path)] = i;
            }

            var objects = new List<PaintedObject>();
            foreach (JToken item in root["objets"])
            {
                int width = (int)item["largeur"];
                foreach (JToken place in item["occurrences"])
                {
                    bool mirrored = (bool?)place["miroir"] ?? false;
                    var tiles = new List<PaintedObjectTile>();
                    foreach (JToken cell in item["tuiles"])
                    {
                        int dx = (int)cell["dx"];
                        int x = (int)place["x"] + (mirrored ? width - 1 - dx : dx);
                        int line = _tiled.Height - 1 - (int)place["y"] - (int)cell["dy"];
                        foreach (string tile in cell["tuiles"].Values<string>())
                        {
                            string[] parts = tile.Split(':');
                            tiles.Add(new PaintedObjectTile(x, line, tilesets[parts[0]], int.Parse(parts[1])));
                        }
                    }

                    objects.Add(new PaintedObject((int)place["ligne"], (string)item["pose"] == "couche", tiles));
                }
            }

            return objects;
        }

        private static List<SurveyedConstruction> ReadConstructions(JObject root)
        {
            var tops = new Dictionary<string, ConstructionTop>
            {
                ["deux-pans-faitage-est-ouest"] = ConstructionTop.EastWestRidge,
                ["deux-pans-faitage-nord-sud"] = ConstructionTop.NorthSouthRidge,
                ["terrasse"] = ConstructionTop.Terrace,
                ["crenele"] = ConstructionTop.Crown,
                ["aucun"] = ConstructionTop.None,
            };
            IEnumerable<SurveyedConstruction> buildings = root["batiments"].Select(item => SurveyedConstruction.Building(
                tops[(string)item["toit"]], (int)item["x0"], (int)item["x1"], (int)item["pied"],
                (int)item["niveauPied"], (int?)item["hauteurFacade"], (int?)item["toitL1"], (int?)item["lignesToit"],
                (int?)item["hauteurPignon"]));
            IEnumerable<SurveyedConstruction> towers = root["tours"].Select(item => SurveyedConstruction.Tower(
                (int)item["x0"], (int)item["x1"], (int)item["pied"], (int)item["niveauPied"], (int)item["hauteurFut"],
                (string)item["sommet"] == "cone"));
            IEnumerable<SurveyedConstruction> ramparts = root["remparts"].Select(item => SurveyedConstruction.Rampart(
                (int)item["x0"], (int)item["x1"], (int)item["l0"], (int)item["l1"], (int)item["niveauPied"],
                (int)item["hauteur"], (int?)item["pied"] != null));
            IEnumerable<SurveyedConstruction> canopies = (root["auvents"] ?? new JArray()).Select(item =>
                SurveyedConstruction.Canopy(
                    (int)item["x0"], (int)item["x1"], (int)item["pied"], (int)item["niveauPied"],
                    (int)item["hauteur"], (string)item["toit"] == "pan", (int)item["toitL1"]));
            return buildings.Concat(towers).Concat(ramparts).Concat(canopies).ToList();
        }

        private ReliefLayer Convert(TileLayer source)
        {
            bool above = source.Name == "deco-3" || source.Name.StartsWith("toit-", StringComparison.Ordinal);
            bool upperCatalog = above || source.Name.StartsWith("deco-", StringComparison.Ordinal);
            var layer = new ReliefLayer(source.Name, above, source.Width, source.Height);
            foreach (PlacedTile placed in source.EnumerateTiles())
            {
                TileRef tile = placed.Tile;
                var flips = TileFlips.None;
                flips |= (tile.Flip & TileFlip.Horizontal) != 0 ? TileFlips.Horizontal : 0;
                flips |= (tile.Flip & TileFlip.Vertical) != 0 ? TileFlips.Vertical : 0;
                flips |= (tile.Flip & TileFlip.Diagonal) != 0 ? TileFlips.Diagonal : 0;
                bool shadowDrawn = _shadows.IsDrawn(
                    source.Name, placed.Column, placed.Line, NameOf(tile.TilesetIndex), tile.LocalId);
                TileDefinition definition = Define(
                    tile.TilesetIndex, tile.LocalId, upperCatalog, source.Name, shadowDrawn);
                layer[placed.Column, placed.Line] = new MapTile(definition, flips);
            }

            return layer;
        }

        private string NameOf(int tileset) => Path.GetFileNameWithoutExtension(_tiled.Tilesets[tileset].Tileset.Path);

        private TileDefinition Define(int tileset, int id, bool upperCatalog, string layer, bool shadowDrawn)
        {
            if (_definitions.TryGetValue((tileset, id, upperCatalog, shadowDrawn), out TileDefinition known))
            {
                return known;
            }

            Tileset source = _tiled.Tilesets[tileset].Tileset;
            string name = NameOf(tileset);
            TileKind kind = FindKind(upperCatalog, name, id)
                ?? FindKind(!upperCatalog, name, id) ?? DefaultKind(name, layer, id);
            if (kind == TileKind.Shadow && shadowDrawn)
            {
                kind = TileKind.Overlay;
            }

            int[] frames = { id };
            float duration = 0;
            if (source.Animations.TryGetValue(id, out TileAnimation animation))
            {
                frames = animation.Frames.Select(frame => frame.LocalId).ToArray();
                duration = animation.Frames[0].DurationMs / 1000f;
            }

            Sides lowSides = kind == TileKind.Top ? LedgeTiles.LowSidesOf(name, id) : Sides.None;
            var definition = new TileDefinition(
                tileset, id, kind, OpacityOf(tileset, source.Columns, frames), lowSides, frames, duration);
            _definitions.Add((tileset, id, upperCatalog, shadowDrawn), definition);
            return definition;
        }

        private TileKind? FindKind(bool upperCatalog, string tileset, int id) =>
            (upperCatalog ? _above : _under).TryGetValue(tileset, out Dictionary<int, TileKind> byId)
            && byId.TryGetValue(id, out TileKind kind) ? kind : (TileKind?)null;

        private TileKind DefaultKind(string tileset, string layer, int id)
        {
            string key = $"{tileset} {id}";
            Unclassified.TryGetValue(key, out int count);
            Unclassified[key] = count + 1;
            return tileset == "PM_Shadows" ? TileKind.Shadow
                : layer.StartsWith("sol-", StringComparison.Ordinal) ? TileKind.Floor : TileKind.Overlay;
        }

        private TileOpacity OpacityOf(int tileset, int columns, int[] frames) =>
            TileAlpha.Classify(frames.SelectMany(id => AlphasOf(Image(tileset), columns, id)));

        private static IEnumerable<byte> AlphasOf(PngImage image, int columns, int id)
        {
            for (int i = 0; i < Pixels.TileSize * Pixels.TileSize; i++)
            {
                int x = id % columns * Pixels.TileSize + i % Pixels.TileSize;
                int y = id / columns * Pixels.TileSize + i / Pixels.TileSize;
                yield return image.Pixels[(y * image.Width + x) * 4 + 3];
            }
        }

        /// <summary>Consignes d'effacement d'une tuile qui garde d'autres pixels que son ombre, null sinon.</summary>
        private JToken ErasedPixels(string tileset, int id) => _shadows.Remains(tileset, id)
            ? _paintedShadows[tileset][id.ToString(CultureInfo.InvariantCulture)]
            : null;

        /// <summary>Image du tileset, ombres peintes effacées.</summary>
        private PngImage Image(int tileset)
        {
            if (_images[tileset] != null)
            {
                return _images[tileset];
            }

            Tileset source = _tiled.Tilesets[tileset].Tileset;
            PngImage image = _images[tileset] = PngImage.Read(source.ImagePath);
            string name = NameOf(tileset);
            if (_paintedShadows[name] is JObject tiles)
            {
                foreach (JProperty tile in tiles.Properties())
                {
                    int id = int.Parse(tile.Name, CultureInfo.InvariantCulture);
                    JToken erased = ErasedPixels(name, id);
                    FillSpans(image, source.Columns, id, erased?["pixels"], 2);
                    FillSpans(image, source.Columns, id, erased?["halo"], 3);
                }
            }

            return image;
        }

        /// <summary>Plages [début, longueur] à vider, ou [début, longueur, alpha] à peindre de la couleur du halo.</summary>
        private static void FillSpans(PngImage image, int columns, int id, JToken spans, int stride)
        {
            int[] values = spans?.ToObject<int[]>() ?? Array.Empty<int>();
            for (int span = 0; span < values.Length; span += stride)
            {
                for (int i = values[span]; i < values[span] + values[span + 1]; i++)
                {
                    int x = id % columns * Pixels.TileSize + i % Pixels.TileSize;
                    int y = id / columns * Pixels.TileSize + i / Pixels.TileSize;
                    byte[] color = { 255, 144, 0, stride == 3 ? (byte)values[span + 2] : (byte)0 };
                    Array.Copy(color, 0, image.Pixels, (y * image.Width + x) * 4, 4);
                }
            }
        }
    }
}
