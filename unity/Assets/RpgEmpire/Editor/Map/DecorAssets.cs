using System.Collections.Generic;
using System.IO;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Editor.Map.Planning;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RpgEmpire.Editor.Map
{
    /// <summary>Seul endroit qui connaît les shaders du décor et leur format de vertex (docs/rendu.md).</summary>
    internal static class DecorAssets
    {
        public const string ShaderPath = "Assets/RpgEmpire/Runtime/Rendering/Shaders/RpgDecor.shader";

        private const float ShadowAlpha = 0.5f;

        /// <summary>Avant l'ombre ovale des personnages (2900) ; les calques du haut passent après elle.</summary>
        private const int BelowCharactersQueue = 2600;

        public static Mesh CreateMesh(BlockGeometry block)
        {
            var positions = new List<Vector3>(block.Vertices.Count);
            var normals = new List<Vector3>(block.Vertices.Count);
            var tiles = new List<Vector4>(block.Vertices.Count);
            var firstFrames = new List<Vector4>(block.Vertices.Count);
            var lastFrames = new List<Vector3>(block.Vertices.Count);
            foreach (DecorVertex vertex in block.Vertices)
            {
                IReadOnlyList<int> frames = vertex.Tile.Frames;
                positions.Add(new Vector3(vertex.Position.X, vertex.Position.Y, vertex.Position.Z));
                normals.Add(new Vector3(vertex.Normal.X, vertex.Normal.Y, vertex.Normal.Z));
                tiles.Add(new Vector4(
                    vertex.TilePosition.X, vertex.TilePosition.Y, frames.Count, vertex.Tile.FrameDurationMs / 1000f));
                firstFrames.Add(new Vector4(Pair(frames, 0), Pair(frames, 2), Pair(frames, 4), Pair(frames, 6)));
                lastFrames.Add(new Vector3(Pair(frames, 8), Pair(frames, 10), vertex.DepthOffset));
            }

            var mesh = new Mesh
            {
                indexFormat = positions.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16,
            };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, tiles);
            mesh.SetUVs(1, firstFrames);
            mesh.SetUVs(2, lastFrames);
            mesh.SetTriangles(new List<int>(block.Triangles), 0);
            return mesh;
        }

        public static Material CreateMaterial(
            DecorSurface surface, Texture2D atlas, Texture2D emission, int tileSize)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null)
            {
                throw new FileNotFoundException($"{ShaderPath} absent du projet ou pas encore importé.");
            }

            var material = new Material(shader);
            material.SetTexture("_BaseMap", atlas);
            material.SetTexture("_EmissionMap", emission);
            material.SetFloat("_TileSize", tileSize);
            material.SetFloat(
                "_Cutoff", surface == DecorSurface.ShadowCaster ? ShadowAlpha : TileAlpha.OpaqueThreshold);
            if (surface == DecorSurface.BlendedBelow || surface == DecorSurface.BlendedAbove)
            {
                material.SetFloat("_Blended", 1f);
                material.SetFloat("_ZWrite", 0f);
                material.renderQueue = surface == DecorSurface.BlendedBelow
                    ? BelowCharactersQueue : (int)RenderQueue.Transparent;
            }

            return material;
        }

        /// <summary>Deux numéros de tuile sur 12 bits dans un flottant : a + 4096 * b.</summary>
        private static float Pair(IReadOnlyList<int> frames, int index)
        {
            int first = index < frames.Count ? frames[index] : 0;
            int second = index + 1 < frames.Count ? frames[index + 1] : 0;
            return first + TileAtlas.MaxTiles * second;
        }
    }
}
