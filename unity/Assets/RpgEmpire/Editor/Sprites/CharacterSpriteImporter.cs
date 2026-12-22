using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using RpgEmpire.Runtime.Animation;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RpgEmpire.Editor.Sprites
{
    /// <summary>
    /// Fabrique la bibliothèque des personnages et petits objets : le fichier .spritelibrary désigne le JSON produit
    /// par unity/tools/sprites/animations.py, et Unity range le résultat dans Library.
    /// Augmenter <see cref="Version"/> quand un calcul change, y compris dans Domain.
    /// </summary>
    [ScriptedImporter(Version, "spritelibrary")]
    public sealed class CharacterSpriteImporter : ScriptedImporter
    {
        /// <summary>Asset à référencer dans la composition du jeu.</summary>
        public const string LibraryPath = "Assets/RpgEmpire/Content/Sprites/Characters/CharacterSprites.spritelibrary";

        public const string CatalogPath = "Assets/RpgEmpire/Data/animations.json";
        public const string TextureFolder = "Assets/RpgEmpire/Content/Sprites/Characters/Textures";

        private const int Version = 2;

        /// <summary>Seul shader à appliquer l'avance de profondeur des personnages.</summary>
        private const string CharacterShader = "Assets/RpgEmpire/Runtime/Rendering/Shaders/RpgCharacter.shader";

        /// <summary>Repères : sans avance ni éclairage, leur hauteur dans le monde donne leur ordre.</summary>
        private const string MarkerShader = "Packages/com.unity.render-pipelines.universal/Shaders/Unlit.shader";

        private const float AlphaCutoff = 0.5f;

        /// <summary>La bibliothèque importée, ou une erreur explicite si son import a échoué.</summary>
        public static CharacterSpriteLibrary LoadLibrary() => Load<CharacterSpriteLibrary>(LibraryPath);

        /// <summary>Le nom donné à un objet fixe son identifiant : ne pas le changer, la scène s'y réfère.</summary>
        public override void OnImportAsset(AssetImportContext context)
        {
            string catalogPath = ReadCatalogPath(context.assetPath);
            SpriteCatalog catalog = SpriteCatalog.Parse(File.ReadAllText(catalogPath));
            context.DependsOnSourceAsset(catalogPath);
            foreach (string path in ArtifactPaths(catalog))
            {
                context.DependsOnArtifact(path);
            }

            var characters = new List<CharacterSpriteAsset>();
            foreach (CharacterEntry entry in catalog.Characters)
            {
                Material material = CreateMaterial(entry);
                material.name = entry.Id;
                context.AddObjectToAsset($"material-{entry.Id}", material);
                CharacterSpriteAsset character = CreateCharacter(catalog, entry, material);
                character.name = entry.Id;
                context.AddObjectToAsset($"character-{entry.Id}", character);
                characters.Add(character);
            }

            var library = ScriptableObject.CreateInstance<CharacterSpriteLibrary>();
            library.name = Path.GetFileNameWithoutExtension(context.assetPath);
            library.SetData(characters.ToArray());
            context.AddObjectToAsset("library", library);
            context.SetMainObject(library);
        }

        // Unity appelle cette méthode avant l'import, pour importer les atlas et les shaders d'abord.
        private static string[] GatherDependenciesFromSourceFile(string path) =>
            ArtifactPaths(SpriteCatalog.Parse(File.ReadAllText(ReadCatalogPath(path)))).ToArray();

        private static string ReadCatalogPath(string path) =>
            JObject.Parse(File.ReadAllText(path)).Value<string>("catalog")!;

        private static IEnumerable<string> ArtifactPaths(SpriteCatalog catalog) =>
            catalog.Characters.Select(character => TexturePath(character.Id))
                .Append(CharacterShader)
                .Append(MarkerShader);

        private static string TexturePath(string id) => $"{TextureFolder}/{id}.png";

        private static T Load<T>(string path)
            where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null
                ? asset
                : throw new FileNotFoundException($"{path} : absent ou import en échec, voir la console.");
        }

        private static Material CreateMaterial(CharacterEntry character)
        {
            string path = TexturePath(character.Id);
            Texture2D texture = Load<Texture2D>(path);
            if (texture.width != character.Atlas.Width || texture.height != character.Atlas.Height)
            {
                throw new InvalidDataException($"{path} ne correspond pas à animations.json.");
            }

            var material = new Material(Load<Shader>(character.Lit ? CharacterShader : MarkerShader));
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Cutoff", AlphaCutoff);
            if (character.Lit)
            {
                material.SetFloat("_SortBias", character.SortBias);
            }
            else
            {
                material.SetFloat("_AlphaClip", 1f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }

            return material;
        }

        private static CharacterSpriteAsset CreateCharacter(
            SpriteCatalog catalog, CharacterEntry character, Material material)
        {
            var asset = ScriptableObject.CreateInstance<CharacterSpriteAsset>();

            // Jeu Java : 48 px écran par tuile, art agrandi par Scale.
            float unitsPerPixel = character.Scale / catalog.PixelsPerUnit;
            var cell = new Vector2Int(character.Cell[0], character.Cell[1]);
            asset.SetData(
                character.Id,
                material,
                cell,
                new Vector2((float)cell.x / character.Atlas.Width, (float)cell.y / character.Atlas.Height),
                unitsPerPixel,
                new Vector2(character.Pivot[0], character.Pivot[1]),
                new Vector2(character.FeetOffset[0], character.FeetOffset[1]),
                character.Height * unitsPerPixel,
                character.RestartOnTurn,
                character.HasFlatLayer,
                character.Lit,
                character.Clips.Select(clip => ToClipData(character.Atlas, clip)).ToArray(),
                character.HasGroundLayer);
            return asset;
        }

        private static CharacterSpriteAsset.ClipData ToClipData(AtlasEntry atlas, ClipEntry clip) =>
            new CharacterSpriteAsset.ClipData
            {
                id = clip.Id,
                loop = clip.Loop,
                durations = clip.Durations,
                layerRows = clip.Layers.Select(layer => atlas.Layers[layer]).ToArray(),
                down = ToCells(atlas, clip, "down"),
                up = ToCells(atlas, clip, "up"),
                left = ToCells(atlas, clip, "left"),
                right = ToCells(atlas, clip, "right"),
            };

        private static Vector2Int[] ToCells(AtlasEntry atlas, ClipEntry clip, string direction) =>
            clip.Frames.TryGetValue(direction, out int[] frames)
                ? frames.Select(frame => new Vector2Int(frame % atlas.Columns, frame / atlas.Columns)).ToArray()
                : Array.Empty<Vector2Int>();
    }
}
