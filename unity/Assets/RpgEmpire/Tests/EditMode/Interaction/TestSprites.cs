#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RpgEmpire.Editor.Sprites;
using RpgEmpire.Runtime.Animation;
using UnityEditor;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Interaction
{
    /// <summary>
    /// Sprites construits depuis animations.json : même découpe et mêmes pieds que l'import, sans exiger qu'il ait
    /// été lancé. Vue de face seulement, sans texture.
    /// </summary>
    internal sealed class TestSprites : IDisposable
    {
        public const string CharacterShader = "RpgEmpire/Character";

        private readonly SpriteCatalog _catalog =
            SpriteCatalog.Parse(File.ReadAllText(CharacterSpriteImporter.CatalogPath));

        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        /// <summary>Le matériau du jeu, à ne pas détruire.</summary>
        public static Material LoadShadow() =>
            AssetDatabase.LoadAssetAtPath<Material>("Assets/RpgEmpire/Content/World/ground-shadow.mat");

        /// <summary>La police du jeu, à ne pas détruire.</summary>
        public static Font LoadPromptFont() =>
            AssetDatabase.LoadAssetAtPath<Font>("Assets/RpgEmpire/Content/UI/Common/Fonts/RpgEmpireSans-Regular.ttf");

        public CharacterSpriteLibrary CreateLibrary()
        {
            var library = ScriptableObject.CreateInstance<CharacterSpriteLibrary>();
            _created.Add(library);
            library.SetData(_catalog.Characters.Select(entry => Create(entry.Id)).ToArray());
            return library;
        }

        public CharacterSpriteAsset Create(string id)
        {
            CharacterEntry entry = _catalog.Characters.Single(character => character.Id == id);
            var material = new Material(Shader.Find(CharacterShader));
            var sprite = ScriptableObject.CreateInstance<CharacterSpriteAsset>();
            _created.Add(material);
            _created.Add(sprite);

            float unitsPerPixel = entry.Scale / _catalog.PixelsPerUnit;
            sprite.SetData(
                id,
                material,
                new Vector2Int(entry.Cell[0], entry.Cell[1]),
                new Vector2((float)entry.Cell[0] / entry.Atlas.Width, (float)entry.Cell[1] / entry.Atlas.Height),
                unitsPerPixel,
                new Vector2(entry.Pivot[0], entry.Pivot[1]),
                new Vector2(entry.FeetOffset[0], entry.FeetOffset[1]),
                entry.Height * unitsPerPixel,
                entry.RestartOnTurn,
                entry.HasFlatLayer,
                entry.Lit,
                entry.Clips.Select(clip => ToClipData(entry.Atlas, clip)).ToArray());
            return sprite;
        }

        public void Dispose()
        {
            foreach (UnityEngine.Object item in _created)
            {
                UnityEngine.Object.DestroyImmediate(item);
            }

            _created.Clear();
        }

        /// <summary>Détruit aussi les maillages : OnDestroy n'est pas appelé dans l'éditeur.</summary>
        public static void DestroyViews(GameObject root)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                UnityEngine.Object.DestroyImmediate(filter.sharedMesh);
            }

            UnityEngine.Object.DestroyImmediate(root);
        }

        private static CharacterSpriteAsset.ClipData ToClipData(AtlasEntry atlas, ClipEntry clip) =>
            new CharacterSpriteAsset.ClipData
            {
                id = clip.Id,
                loop = clip.Loop,
                durations = clip.Durations,
                layerRows = clip.Layers.Select(layer => atlas.Layers[layer]).ToArray(),
                down = clip.Frames["down"]
                    .Select(frame => new Vector2Int(frame % atlas.Columns, frame / atlas.Columns)).ToArray(),
                up = Array.Empty<Vector2Int>(),
                left = Array.Empty<Vector2Int>(),
                right = Array.Empty<Vector2Int>(),
            };
    }
}
