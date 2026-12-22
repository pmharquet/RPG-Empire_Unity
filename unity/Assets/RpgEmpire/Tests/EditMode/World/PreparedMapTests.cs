using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Editor.Map;
using RpgEmpire.Runtime.World;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RpgEmpire.Tests.EditMode.World
{
    /// <summary>
    /// Résultat de WorldMapImporter. L'import lit ses fichiers par SourceFiles et refuse ceux qu'il ne sait pas
    /// déclarer à Unity : une carte importée suit donc toutes ses sources.
    /// </summary>
    public sealed class PreparedMapTests
    {
        private const int BelowQueue = 2600;
        private const int AboveQueue = 3000;

        [Test]
        public void LaCarteEstPreteSansRienLancer()
        {
            WorldMapAsset world = Load();

            Assert.That(world, Is.Not.Null);
            Assert.That(world.Meshes.Select(part => (part.X, part.Line)).Distinct().Count(), Is.EqualTo(100));
            Assert.That(world.Meshes.Select(part => part.Mesh.vertexCount), Is.All.GreaterThan(0));
        }

        /// <summary>
        /// Sans ce niveau, écrit dans TEXCOORD2.z, les barres de vie passeraient devant les toits et les feuillages.
        /// </summary>
        [Test]
        public void ChaqueSommetPorteSonNiveauDeTri()
        {
            var frameCounts = new HashSet<float>();
            foreach (WorldMesh part in Load().Meshes.Where(part => !part.IsShadowCaster))
            {
                using (Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(part.Mesh))
                using (var positions = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp))
                using (var tiles = new NativeArray<Vector4>(data[0].vertexCount, Allocator.Temp))
                using (var lastFrames = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp))
                {
                    data[0].GetVertices(positions);
                    data[0].GetUVs(0, tiles);
                    data[0].GetUVs(2, lastFrames);
                    frameCounts.UnionWith(tiles.Select(tile => tile.z));
                    float[] levels = positions.Zip(lastFrames, (position, frames) => position.y + frames.z).ToArray();
                    Assert.That(levels.All(level => level % 1 % DepthOrder.LayerStep == 0), Is.True, part.Mesh.name);
                    Assert.That(levels.All(IsBelowCharacters) || part.Material.renderQueue != BelowQueue, Is.True);
                    Assert.That(levels.All(IsAboveCharacters) || part.Material.renderQueue != AboveQueue, Is.True);
                    Assert.That(levels.All(level => IsBelowCharacters(level) || IsAboveCharacters(level)), Is.True);
                }
            }

            Assert.That(frameCounts, Has.Member(1f).And.Some.GreaterThan(1f));
        }

        /// <summary>
        /// L'exécutable, mais pas l'éditeur, passe en demi-précision les canaux cochés dans Player Settings, Vertex
        /// Compression. Les numéros de tuile y deviendraient infinis, et le niveau de tri confondrait des calques.
        /// </summary>
        [Test]
        public void LaCompressionDesSommetsNAltereAucuneTuile()
        {
            Object settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").Single();
            var compressed = (VertexChannelCompressionFlags)new SerializedObject(settings)
                .FindProperty("VertexChannelCompressionMask").intValue;
            var channels = new[]
            {
                VertexChannelCompressionFlags.TexCoord0, VertexChannelCompressionFlags.TexCoord1,
                VertexChannelCompressionFlags.TexCoord2,
            };
            foreach (WorldMesh part in Load().Meshes)
            {
                using (Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(part.Mesh))
                using (var values = new NativeArray<Vector4>(data[0].vertexCount, Allocator.Temp))
                {
                    for (int channel = 0; channel < channels.Length; channel++)
                    {
                        data[0].GetUVs(channel, values);
                        Assert.That(
                            (compressed & channels[channel]) == 0 || values.All(FitsInHalfPrecision), Is.True,
                            $"{part.Mesh.name} : {channels[channel]} est compressé.");
                    }
                }
            }
        }

        [Test]
        public void SeulsLesVolumesProjettentUneOmbre()
        {
            Transform parent = new GameObject("Decor").transform;
            try
            {
                WorldMapAsset world = Load();
                ImportedWorldMap.LoadAsync(world).GetAwaiter().GetResult().CreateDecor(parent, null);

                ILookup<ShadowCastingMode, string> modes = parent.GetComponentsInChildren<MeshRenderer>()
                    .ToLookup(part => part.shadowCastingMode, part => part.sharedMaterial.name);
                Assert.That(modes[ShadowCastingMode.ShadowsOnly].Distinct(), Is.EqualTo(new[] { "shadowcaster" }));
                Assert.That(
                    modes[ShadowCastingMode.Off].Distinct(),
                    Is.EquivalentTo(new[] { "decor", "blendedbelow", "blendedabove" }));
                Assert.That(modes.Sum(mode => mode.Count()), Is.EqualTo(world.Meshes.Count));
            }
            finally
            {
                Object.DestroyImmediate(parent.gameObject);
            }
        }

        /// <summary>Fenêtres et lampadaires, la nuit.</summary>
        [Test]
        public void ChaqueMateriauASonMasqueDEmission()
        {
            foreach (Material material in Load().Meshes.Select(part => part.Material).Distinct())
            {
                var tiles = (Texture2D)material.GetTexture("_BaseMap");
                var emission = (Texture2D)material.GetTexture("_EmissionMap");
                Assert.That(material.shader.isSupported, Is.True, material.name);
                Assert.That(emission.name, Is.EqualTo(tiles.name.Replace("tiles", "emission")));
                Assert.That((emission.width, emission.height), Is.EqualTo((tiles.width, tiles.height)));
                Assert.That((tiles.isDataSRGB, emission.isDataSRGB), Is.EqualTo((true, false)));
            }
        }

        [Test]
        public void LOmbreDesPersonnagesPasseEntreLesDeuxMelanges()
        {
            Dictionary<string, Material> materials = Load().Meshes.Select(part => part.Material).Distinct()
                .ToDictionary(material => material.name);

            Assert.That(
                new[]
                {
                    materials["decor"].renderQueue, materials["blendedbelow"].renderQueue,
                    Shader.Find("RpgEmpire/GroundShadow").renderQueue, materials["blendedabove"].renderQueue,
                },
                Is.Ordered.Ascending.And.Unique);
            Assert.That(materials["blendedbelow"].renderQueue, Is.EqualTo(BelowQueue));
            Assert.That(materials["blendedabove"].renderQueue, Is.EqualTo(AboveQueue));
        }

        /// <summary>La scène désigne la carte et ses objets par ces identifiants.</summary>
        [Test]
        public void ChaqueObjetAUnNomPropre()
        {
            string[] names = AssetDatabase.LoadAllAssetsAtPath(WorldMapImporter.AssetPath)
                .Select(item => $"{item.GetType().Name} {item.name}").ToArray();

            Assert.That(names, Is.Unique);
        }

        private static WorldMapAsset Load() =>
            AssetDatabase.LoadAssetAtPath<WorldMapAsset>(WorldMapImporter.AssetPath);

        private static bool FitsInHalfPrecision(Vector4 value) =>
            Mathf.HalfToFloat(Mathf.FloatToHalf(value.x)) == value.x
            && Mathf.HalfToFloat(Mathf.FloatToHalf(value.y)) == value.y
            && Mathf.HalfToFloat(Mathf.FloatToHalf(value.z)) == value.z
            && Mathf.HalfToFloat(Mathf.FloatToHalf(value.w)) == value.w;

        private static bool IsBelowCharacters(float level) => level >= 0 && level < 1;

        private static bool IsAboveCharacters(float level) =>
            level >= DepthOrder.AboveCharactersLevel && level < DepthOrder.AboveCharactersLevel + 1;
    }
}
