using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Runtime.Animation;

namespace RpgEmpire.Editor.Sprites
{
    /// <summary>
    /// Contenu de Data/animations.json, produit par unity/tools/sprites/animations.py qui en décrit
    /// les conventions. Sans dépendance à Unity.
    /// </summary>
    public sealed class SpriteCatalog
    {
        public const int SupportedVersion = 2;

        public int Version { get; set; }

        public float PixelsPerUnit { get; set; }

        /// <summary>Ordre de dessin, du fond vers l'avant.</summary>
        public List<string> LayerOrder { get; set; } = new List<string>();

        public List<CharacterEntry> Characters { get; set; } = new List<CharacterEntry>();

        public static SpriteCatalog Parse(string json)
        {
            SpriteCatalog? catalog = JsonConvert.DeserializeObject<SpriteCatalog>(json, new JsonSerializerSettings
            {
                ContractResolver = new CamelCasePropertyNamesContractResolver(),
            });
            if (catalog == null)
            {
                throw new InvalidDataException("animations.json est vide.");
            }

            catalog.Validate();
            return catalog;
        }

        private void Validate()
        {
            Require(Version == SupportedVersion, $"version {Version} non prise en charge");
            Require(PixelsPerUnit > 0f, "échelle invalide");
            RequireUnique(Characters.Select(character => character.Id), "personnage");
            foreach (CharacterEntry character in Characters)
            {
                ValidateCharacter(character);
            }
        }

        private void ValidateCharacter(CharacterEntry character)
        {
            string id = character.Id;
            AtlasEntry atlas = character.Atlas;
            Require(character.Kind is "player" or "npc" or "monster" or "object",
                $"{id} : genre inconnu {character.Kind}");
            Require(character.Scale > 0f, $"{id} : échelle invalide");
            Require(character.Cell.Length == 2 && character.Pivot.Length == 2 && character.FeetOffset.Length == 2,
                $"{id} : case ou pivot invalide");
            Require(atlas.Columns > 0 && atlas.Width == atlas.Columns * character.Cell[0]
                && atlas.Height % character.Cell[1] == 0, $"{id} : atlas invalide");
            foreach (string layer in atlas.Layers.Keys)
            {
                Require(LayerOrder.Contains(layer), $"{id} : calque inconnu {layer}");
            }

            Require(!(atlas.Layers.ContainsKey(CharacterEntry.FlatLayer) && character.HasGroundLayer),
                $"{id} : deux calques à plat");
            RequireUnique(character.Clips.Select(clip => clip.Id), $"clip de {id}");
            Require(character.Clips.Any(clip => clip.Id == ClipIds.Idle), $"{id} : clip idle absent");

            int rows = atlas.Height / character.Cell[1];
            foreach (ClipEntry clip in character.Clips)
            {
                string name = $"{id}/{clip.Id}";
                Require(clip.Layers.Count > 0 && clip.Layers.All(atlas.Layers.ContainsKey),
                    $"{name} : calque sans atlas");
                Require(clip.Layers.SequenceEqual(LayerOrder.Where(clip.Layers.Contains)),
                    $"{name} : calques en désordre");
                Require(new[] { CharacterEntry.FlatLayer, CharacterEntry.GroundLayer }.All(
                    layer => clip.Layers.Contains(layer) == atlas.Layers.ContainsKey(layer)),
                    $"{name} : calque à plat présent dans une partie des clips seulement");
                Require(clip.Frames.ContainsKey("down"), $"{name} : vue de face absente");
                foreach (KeyValuePair<string, int[]> pair in clip.Frames)
                {
                    Require(Enum.TryParse<SpriteDirection>(pair.Key, true, out _),
                        $"{name} : direction inconnue {pair.Key}");
                    Require(pair.Value.Length == clip.Durations.Length,
                        $"{name}/{pair.Key} : images et durées différentes");
                    Require(pair.Value.All(frame => frame >= 0
                        && clip.Layers.All(layer => atlas.Layers[layer] + frame / atlas.Columns < rows)),
                        $"{name}/{pair.Key} : image hors de l'atlas");
                }
            }
        }

        private static void RequireUnique(IEnumerable<string> ids, string kind)
        {
            var seen = new HashSet<string>();
            foreach (string id in ids)
            {
                Require(!string.IsNullOrEmpty(id) && seen.Add(id), $"{kind} vide ou en double : {id}");
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidDataException($"animations.json : {message}.");
            }
        }
    }

    /// <summary>Personnage ou petit objet du monde.</summary>
    public sealed class CharacterEntry
    {
        /// <summary>Calque posé à plat, trié comme le reste du personnage. Toujours le premier.</summary>
        public const string FlatLayer = "flat";

        /// <summary>
        /// Calque posé à plat qui fait partie du sol : sous les personnages et leurs ombres. Toujours le premier.
        /// </summary>
        public const string GroundLayer = "ground";

        public string Id { get; set; } = "";

        /// <summary>« player », « npc », « monster » ou « object ».</summary>
        public string Kind { get; set; } = "";

        public bool RestartOnTurn { get; set; }

        /// <summary>Faux pour les repères (invite F, exclamation, barre de vie) : ni lumière ni ombre.</summary>
        public bool Lit { get; set; }

        /// <summary>Pixels écran du jeu Java par pixel d'art.</summary>
        public float Scale { get; set; }

        /// <summary>Largeur et hauteur d'une case d'atlas.</summary>
        public int[] Cell { get; set; } = Array.Empty<int>();

        public float[] Pivot { get; set; } = Array.Empty<float>();

        public float Height { get; set; }

        public float[] FeetOffset { get; set; } = Array.Empty<float>();

        public AtlasEntry Atlas { get; set; } = new AtlasEntry();

        public List<ClipEntry> Clips { get; set; } = new List<ClipEntry>();

        /// <summary>Vrai si le premier calque est à plat, qu'il fasse ou non partie du sol.</summary>
        [JsonIgnore]
        public bool HasFlatLayer => HasGroundLayer || Atlas.Layers.ContainsKey(FlatLayer);

        [JsonIgnore]
        public bool HasGroundLayer => Atlas.Layers.ContainsKey(GroundLayer);

        /// <summary>Départage à même ligne de pieds. Les objets sont au rang des monstres.</summary>
        [JsonIgnore]
        public float SortBias => Kind switch
        {
            "player" => DepthOrder.PlayerBias,
            "npc" => DepthOrder.NpcBias,
            _ => DepthOrder.MonsterBias,
        };
    }

    public sealed class AtlasEntry
    {
        public int Width { get; set; }

        public int Height { get; set; }

        public int Columns { get; set; }

        /// <summary>Première ligne du bloc de chaque calque.</summary>
        public Dictionary<string, int> Layers { get; set; } = new Dictionary<string, int>();
    }

    public sealed class ClipEntry
    {
        public string Id { get; set; } = "";

        public bool Loop { get; set; }

        public float[] Durations { get; set; } = Array.Empty<float>();

        /// <summary>Calques dessinés, du fond vers l'avant.</summary>
        public List<string> Layers { get; set; } = new List<string>();

        /// <summary>Numéros d'image de chaque direction, communs à tous les calques.</summary>
        public Dictionary<string, int[]> Frames { get; set; } = new Dictionary<string, int[]>();
    }
}
