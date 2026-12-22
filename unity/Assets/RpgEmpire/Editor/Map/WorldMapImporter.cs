using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Editor.Map.Planning;
using RpgEmpire.Runtime.World;
using RpgEmpire.Tiled;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RpgEmpire.Editor.Map
{
    /// <summary>
    /// Prépare la carte du jeu : le fichier .worldmap désigne la carte Tiled, et Unity range le résultat dans Library.
    /// Augmenter <see cref="Version"/> quand un calcul change, y compris dans Domain ou Tiled.
    /// </summary>
    [ScriptedImporter(Version, "worldmap")]
    public sealed class WorldMapImporter : ScriptedImporter
    {
        public const string AssetPath = "Assets/RpgEmpire/Content/Map/World.worldmap";

        private const int Version = 7;
        private const string ProjectFolder = "unity/";
        private const string DataFolder = ProjectFolder + "Assets/RpgEmpire/Data";

        public override void OnImportAsset(AssetImportContext context)
        {
            var files = new SourceFiles(TiledSources.Root);
            MapImport import;
            try
            {
                JObject settings = JObject.Parse(files.ReadText(ProjectFolder + context.assetPath));
                TiledMap map = new TiledReader(files.Open).ReadMap((string)settings["map"]!);
                MapSurveys surveys = MapSurveys.Read(files, DataFolder, map, LoadImage);
                import = MapImport.Build(map, surveys, LoadImage);
            }
            finally
            {
                // Même en échec : corriger le fichier fautif relance alors l'import.
                DeclareDependencies(context, files.Paths);
            }

            Write(context, import);

            TileImage LoadImage(string path) => Decode(path, files.ReadBytes(path));
        }

        // Unity appelle cette méthode avant l'import, pour importer le shader d'abord.
        private static string[] GatherDependenciesFromSourceFile(string path) => new[] { DecorAssets.ShaderPath };

        private static void DeclareDependencies(AssetImportContext context, IEnumerable<string> paths)
        {
            // D'abord : la boucle s'arrête au premier chemin mal écrit.
            context.DependsOnCustomDependency(TiledSources.Dependency);
            context.DependsOnArtifact(DecorAssets.ShaderPath);
            foreach (string path in paths)
            {
                if (path.StartsWith(ProjectFolder, StringComparison.Ordinal))
                {
                    context.DependsOnSourceAsset(path.Substring(ProjectFolder.Length));
                }
                else if (!TiledSources.Covers(path))
                {
                    throw new InvalidDataException($"{path} : hors des dossiers de {nameof(TiledSources)}.");
                }
            }
        }

        /// <summary>Le nom de chaque objet fixe son identifiant : ne pas le changer, la scène s'y réfère.</summary>
        private static void Write(AssetImportContext context, MapImport import)
        {
            var materials = new Dictionary<DecorSurface, Material>();
            AddMaterials(import.Atlas, "", DecorSurface.Decor, DecorSurface.ShadowCaster);
            AddMaterials(import.Fitted, "blended-", DecorSurface.BlendedBelow, DecorSurface.BlendedAbove);

            var meshes = new List<WorldMesh>();
            foreach (BlockGeometry block in import.Blocks)
            {
                Mesh mesh = DecorAssets.CreateMesh(block);
                Add($"block-{block.Column:00}-{block.Line:00}-{NameOf(block.Surface)}", mesh);
                Release(mesh);
                meshes.Add(new WorldMesh(
                    block.Column * ReliefMeshBuilder.BlockSize, block.Line * ReliefMeshBuilder.BlockSize,
                    mesh, materials[block.Surface], block.Surface == DecorSurface.ShadowCaster));
            }

            var objects = new TextAsset(import.ObjectsJson);
            Add("objects", objects);
            var ground = new TextAsset(import.Ground);
            Add("ground", ground);
            Add("report", new TextAsset(import.Report.ToMarkdown()));

            var world = ScriptableObject.CreateInstance<WorldMapAsset>();
            world.Fill(objects, ground, meshes.ToArray());
            Add("world", world);
            context.SetMainObject(world);

            void AddMaterials(TileSheet sheet, string prefix, params DecorSurface[] surfaces)
            {
                DecorSurface[] used = surfaces.Intersect(import.Blocks.Select(block => block.Surface)).ToArray();
                if (used.Length == 0)
                {
                    return;
                }

                Texture2D tiles = CreateTexture(sheet, TextureFormat.RGBA32, sheet.ToImage());
                Add(prefix + "tiles", tiles);
                Texture2D emission = CreateTexture(sheet, TextureFormat.RG16, sheet.ToEmission());
                Add(prefix + "emission", emission);
                foreach (DecorSurface surface in used)
                {
                    Material material = DecorAssets.CreateMaterial(surface, tiles, emission, sheet.TileWidth);
                    materials.Add(surface, material);
                    Add(NameOf(surface), material);
                }

                Release(tiles);
                Release(emission);
            }

            void Add(string name, Object item)
            {
                item.name = name;
                context.AddObjectToAsset(name, item);
            }
        }

        private static string NameOf(DecorSurface surface) => surface.ToString().ToLowerInvariant();

        private static Texture2D CreateTexture(TileSheet sheet, TextureFormat format, byte[] pixels)
        {
            // Seules les couleurs sont en sRGB.
            bool isColor = format == TextureFormat.RGBA32;
            var texture = new Texture2D(sheet.Width, sheet.Height, format, mipChain: false, linear: !isColor)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            texture.SetPixelData(pixels, 0);
            texture.Apply(updateMipmaps: false);
            return texture;
        }

        /// <summary>
        /// Décoche « Read/Write » : le jeu charge alors l'objet en arrière-plan et n'en garde pas de copie en mémoire
        /// centrale.
        /// </summary>
        private static void Release(Object item)
        {
            var serialized = new SerializedObject(item);
            serialized.FindProperty("m_IsReadable").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static TileImage Decode(string path, byte[] file)
        {
            var texture = new Texture2D(2, 2);
            try
            {
                if (!texture.LoadImage(file))
                {
                    throw new InvalidDataException($"{path} : image illisible.");
                }

                return new TileImage(texture.width, texture.height, ToRgba(texture.GetPixels32()));
            }
            finally
            {
                DestroyImmediate(texture);
            }
        }

        private static byte[] ToRgba(Color32[] colors)
        {
            var bytes = new byte[colors.Length * 4];
            for (int i = 0; i < colors.Length; i++)
            {
                bytes[i * 4] = colors[i].r;
                bytes[i * 4 + 1] = colors[i].g;
                bytes[i * 4 + 2] = colors[i].b;
                bytes[i * 4 + 3] = colors[i].a;
            }

            return bytes;
        }
    }
}
