using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Rendering
{
    /// <summary>Tuiles animées : les frames voyagent par deux dans un flottant (docs/rendu.md).</summary>
    [Timeout(120000)]
    public sealed class AnimationRenderingTests : ShaderRenderingTest
    {
        private const int Columns = 64;
        private const int Rows = 33;

        // Impair et suivi d'un numéro d'au moins 2048 : la paire dépasse 2^23, où ajouter 0,5 change de tuile.
        private const int FirstTile = 2083;

        private static readonly Color32[] Frames =
        {
            new Color32(255, 0, 0, 255), new Color32(0, 255, 0, 255), new Color32(0, 0, 255, 255),
        };

        [UnityTest]
        public IEnumerator HighTileNumbers_ShowTheRightFrame([Values(0, 1, 2)] int frame)
        {
            Material material = NewMaterial("RpgEmpire/Decor", Color.black);
            material.mainTexture = NewAtlas();
            material.SetFloat("_TileSize", 1f);
            Mesh mesh = AddTiles(material, (0, 0f)).GetComponent<MeshFilter>().sharedMesh;
            var pairs = new Vector4(FirstTile + (4096f * (FirstTile + 1)), FirstTile + 2, 0f, 0f);
            mesh.SetUVs(1, Enumerable.Repeat(pairs, mesh.vertexCount).ToList());
            yield return null;

            // Durée choisie pour que le rendu tombe au milieu de la frame voulue.
            float duration = Time.time / (frame + 0.5f);
            var positions = new List<Vector4>();
            mesh.GetUVs(0, positions);
            mesh.SetUVs(0, positions.Select(p => new Vector4(p.x, p.y, Frames.Length, duration)).ToList());

            Assert.That(RenderImage()[PixelAt(Tile / 2, Tile / 2)], Is.EqualTo(Frames[frame]));
        }

        /// <summary>Atlas d'un pixel par tuile, gris sauf les trois frames. Numéros de haut en bas.</summary>
        private Texture2D NewAtlas()
        {
            Texture2D atlas = Track(new Texture2D(Columns, Rows, TextureFormat.RGBA32, false));
            atlas.SetPixels32(Enumerable.Repeat(new Color32(90, 90, 90, 255), Columns * Rows).ToArray());
            for (int i = 0; i < Frames.Length; i++)
            {
                int tile = FirstTile + i;
                atlas.SetPixel(tile % Columns, Rows - 1 - (tile / Columns), Frames[i]);
            }

            atlas.Apply();
            return atlas;
        }
    }
}
