using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Domain.Shadows;
using RpgEmpire.Tiled;

namespace RpgEmpire.Editor.Map.Planning
{
    /// <summary>Objet peint de plusieurs tuiles et ses occurrences (objets.json).</summary>
    public sealed class ObjectPattern
    {
        private static readonly string[] Poses = { "debout", "falaise", "toit", "suspendu", "couche" };

        internal ObjectPattern(JToken source)
        {
            Id = (string)source["id"]!;

            // Sans effet sur la carte : lignePieds et absentes.
            string name = "objets.json, " + Id;
            SurveyFields.Check(source, name, "id pose largeur hauteur lignePieds piedsPx tuiles occurrences");
            Pose = (string)source["pose"]!;
            if (!Poses.Contains(Pose))
            {
                throw new InvalidDataException($"{name} : pose « {Pose} » inconnue de l'import.");
            }

            Width = (int)source["largeur"]!;
            Height = (int)source["hauteur"]!;
            FootPixels = (int)source["piedsPx"]!;
            Tiles = SurveyFields.CheckAll(source, name, "tuiles", "dx dy tuiles")
                .SelectMany(cell => cell["tuiles"]!.Select(tile =>
                {
                    string[] parts = ((string)tile!).Split(':');
                    return new PlateTile((int)cell["dx"]!, (int)cell["dy"]!, parts[0], int.Parse(parts[1]));
                })).ToArray();
            Places = SurveyFields.CheckAll(source, name, "occurrences", "x y ligne absentes miroir")
                .Select(place => new ObjectPlace(
                    (int)place["x"]!, (int)place["y"]!, (int)place["ligne"]!, (bool?)place["miroir"] ?? false))
                .ToArray();
        }

        public string Id { get; }

        /// <summary>debout, falaise, toit, suspendu ou couche.</summary>
        public string Pose { get; }

        public int Width { get; }

        public int Height { get; }

        /// <summary>Pixels vides sous les pieds, dans la rangée du bas.</summary>
        public int FootPixels { get; }

        /// <summary>Du fond vers l'avant dans une même case.</summary>
        public IReadOnlyList<PlateTile> Tiles { get; }

        public IReadOnlyList<ObjectPlace> Places { get; }

        /// <summary>Colonne d'une tuile dans le motif tel qu'il est posé.</summary>
        public int ColumnOf(PlateTile tile, bool mirrored) => mirrored ? Width - 1 - tile.Column : tile.Column;
    }

    public readonly struct ObjectPlace
    {
        public ObjectPlace(int x, int topRow, int footLine, bool mirrored)
        {
            X = x;
            TopRow = topRow;
            FootLine = footLine;
            Mirrored = mirrored;
        }

        public int X { get; }

        /// <summary>Rangée du haut, comptée depuis le haut de la carte.</summary>
        public int TopRow { get; }

        /// <summary>Ligne des pieds, comptée depuis le bas de la carte.</summary>
        public int FootLine { get; }

        public bool Mirrored { get; }
    }

    /// <summary>Relevés de Data/ que l'import ajoute à la carte Tiled.</summary>
    public sealed class MapSurveys
    {
        private static readonly Dictionary<string, ConstructionTop> Tops = new Dictionary<string, ConstructionTop>
        {
            ["deux-pans-faitage-est-ouest"] = ConstructionTop.EastWestRidge,
            ["deux-pans-faitage-nord-sud"] = ConstructionTop.NorthSouthRidge,
            ["terrasse"] = ConstructionTop.Terrace,
            ["crenele"] = ConstructionTop.Crown,
            ["aucun"] = ConstructionTop.None,
        };

        private readonly Dictionary<(string Tileset, int LocalId), TileKind> _groundKinds;
        private readonly Dictionary<(string Tileset, int LocalId), TileKind> _upperKinds;

        /// <param name="groundTiles">Classement des calques sol et mur.</param>
        /// <param name="upperTiles">Classement des calques deco et toit.</param>
        /// <param name="shadowVolumes">Texte de Data/ombres/volumes.txt.</param>
        public MapSurveys(
            IEnumerable<JObject> groundTiles, IEnumerable<JObject> upperTiles, JObject relief,
            JObject constructions, JObject objects, JObject ambientShadows, JObject paintedShadows,
            EmissiveMasks emission, TextReader shadowVolumes)
        {
            _groundKinds = ReadKinds(groundTiles);
            _upperKinds = ReadKinds(upperTiles);

            // Le reste du relevé décrit les niveaux pour le lecteur.
            SurveyFields.Check(
                relief, "relief.json",
                "version carte legende niveaux enfoncementEaux paliers raccords escaliers ponts falaises flancs");
            SurveyFields.Check(relief["enfoncementEaux"]!, "relief.json, enfoncementEaux", "riviere mer lave canal");
            Levels = new ReliefSurvey(
                relief["niveaux"]!.Select(line => (string)line!).ToArray(),
                (float)relief["enfoncementEaux"]!["riviere"]!);
            Constructions = ReadConstructions(constructions);

            // Le reste explique le relevé ; constructions.json donne les hauteurs des bâtiments et des tours.
            SurveyFields.Check(
                objects, "objets.json",
                "conventions poses objets batiments tours reglesContexte casDouteux tuilesHorsMotif");
            Objects = objects["objets"]!.Select(item => new ObjectPattern(item)).ToArray();
            PaintedShadows = new PaintedShadows(paintedShadows, ambientShadows);
            Emission = emission;
            ShadowVolumes = ShadowVolumeText.Read(shadowVolumes);
        }

        public ReliefSurvey Levels { get; }

        /// <summary>Hauteurs relevées des toits, des tours et des remparts.</summary>
        public IReadOnlyList<SurveyedConstruction> Constructions { get; }

        public IReadOnlyList<ObjectPattern> Objects { get; }

        public PaintedShadows PaintedShadows { get; }

        public EmissiveMasks Emission { get; }

        public IReadOnlyList<ShadowBlock> ShadowVolumes { get; }

        /// <param name="folder">Dossier Data du projet.</param>
        /// <param name="loadImage">Décode l'image du masque d'émission.</param>
        public static MapSurveys Read(
            SourceFiles files, string folder, TiledMap map, Func<string, TileImage> loadImage)
        {
            var emission = new EmissiveMasks(
                Parse("tiles/emissif/emissif.json"), loadImage(folder + "/tiles/emissif/emissif.png"));
            using var volumes = new StreamReader(files.Open(folder + "/ombres/volumes.txt"));
            return new MapSurveys(
                ParseTiles("sols-murs"), ParseTiles("toits-decors"), Parse("relief/relief.json"),
                Parse("relief/constructions.json"), Parse("tiles/toits-decors/objets.json"),
                Parse("tiles/ombres-ambiantes.json"), Parse("tiles/ombres-peintes.json"), emission, volumes);

            JObject Parse(string file) => JObject.Parse(files.ReadText(folder + "/" + file));

            // Un tileset sans classement est signalé dans le rapport, par ses tuiles sans nature connue.
            JObject[] ParseTiles(string kind) => map.Tilesets
                .Select(tileset => $"tiles/{kind}/{tileset.Tileset.Name}.json")
                .Where(file => files.Exists(folder + "/" + file))
                .Select(Parse)
                .ToArray();
        }

        /// <summary>
        /// Nature d'une tuile. Certaines sont classées dans les deux dossiers : celui du calque prime.
        /// </summary>
        public bool TryGetKind(string layer, string tileset, int localId, out TileKind kind)
        {
            bool upper = layer.StartsWith("deco", StringComparison.Ordinal) || IsRoof(layer);
            return (upper ? _upperKinds : _groundKinds).TryGetValue((tileset, localId), out kind)
                || (upper ? _groundKinds : _upperKinds).TryGetValue((tileset, localId), out kind);
        }

        /// <summary>Calque peint après les personnages dans le jeu d'origine.</summary>
        public static bool IsAboveCharacters(string layer) => layer == "deco-3" || IsRoof(layer);

        private static bool IsRoof(string layer) => layer.StartsWith("toit", StringComparison.Ordinal);

        private static SurveyedConstruction[] ReadConstructions(JObject source)
        {
            // Sans effet sur la carte : id, note, axe des remparts, profondeurEstimee, canalCouvert.
            const string file = "constructions.json";
            SurveyFields.Check(source, file, "version batiments tours remparts auvents canalCouvert");
            IEnumerable<SurveyedConstruction> buildings = SurveyFields.CheckAll(
                source, file, "batiments",
                "id x0 x1 pied niveauPied hauteurFacade toit toitL1 lignesToit hauteurPignon profondeurEstimee note")
                .Select(item => SurveyedConstruction.Building(
                    Tops[(string)item["toit"]!], (int)item["x0"]!, (int)item["x1"]!, (int)item["pied"]!,
                    (int)item["niveauPied"]!, (int?)item["hauteurFacade"], (int?)item["toitL1"],
                    (int?)item["lignesToit"], (int?)item["hauteurPignon"]));
            IEnumerable<SurveyedConstruction> towers = SurveyFields.CheckAll(
                source, file, "tours", "id x0 x1 pied niveauPied hauteurFut sommet note")
                .Select(item => SurveyedConstruction.Tower(
                    (int)item["x0"]!, (int)item["x1"]!, (int)item["pied"]!, (int)item["niveauPied"]!,
                    (int)item["hauteurFut"]!, SurveyFields.Choose(item, "sommet", "cone", "couronne")));
            IEnumerable<SurveyedConstruction> ramparts = SurveyFields.CheckAll(
                source, file, "remparts", "id axe x0 l0 x1 l1 niveauPied hauteur pied note")
                .Select(item => SurveyedConstruction.Rampart(
                    (int)item["x0"]!, (int)item["x1"]!, (int)item["l0"]!, (int)item["l1"]!,
                    (int)item["niveauPied"]!, (int)item["hauteur"]!, (int?)item["pied"] != null));
            IEnumerable<SurveyedConstruction> canopies = SurveyFields.CheckAll(
                source, file, "auvents", "id x0 x1 pied niveauPied hauteur toit toitL1 note")
                .Select(item => SurveyedConstruction.Canopy(
                    (int)item["x0"]!, (int)item["x1"]!, (int)item["pied"]!, (int)item["niveauPied"]!,
                    (int)item["hauteur"]!, SurveyFields.Choose(item, "toit", "pan", "plat"), (int)item["toitL1"]!));
            return buildings.Concat(towers).Concat(ramparts).Concat(canopies).ToArray();
        }

        private static Dictionary<(string, int), TileKind> ReadKinds(IEnumerable<JObject> files)
        {
            var kinds = new Dictionary<(string, int), TileKind>();
            foreach (JObject file in files)
            {
                string tileset = (string)file["tileset"]!;
                SurveyFields.Check(file, "Classement de " + tileset, "tileset tiles");
                foreach (JProperty tile in ((JObject)file["tiles"]!).Properties())
                {
                    SurveyFields.Check(tile.Value, $"{tileset}, tuile {tile.Name}", "kind surface note");
                    string kind = (string)tile.Value["kind"]!;
                    if (!Enum.TryParse(kind, ignoreCase: true, out TileKind parsed))
                    {
                        throw new InvalidDataException($"{tileset}, tuile {tile.Name} : nature « {kind} » inconnue.");
                    }

                    kinds.Add((tileset, int.Parse(tile.Name)), parsed);
                }
            }

            return kinds;
        }
    }
}
