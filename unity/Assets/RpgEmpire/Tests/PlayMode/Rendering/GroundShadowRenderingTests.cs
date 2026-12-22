using System.Collections;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Rendering
{
    /// <summary>Ombre ovale des personnages sur un sol semi-transparent.</summary>
    [Timeout(120000)]
    public sealed class GroundShadowRenderingTests : ShaderRenderingTest
    {
        // File des mélanges du bas, avant l'ombre ovale (docs/rendu.md).
        private const int LowerBlendedQueue = (int)RenderQueue.Transparent - 400;
        private const float ShadowOpacity = 0.45f;

        [UnityTest]
        public IEnumerator Shadow_DarkensTheHalfTransparentGroundToo()
        {
            // Sol clair sur fond sombre : peint après l'ombre, il l'effacerait à moitié. Un sol noir ne le verrait pas.
            AddTiles(NewMaterial("RpgEmpire/Decor", new Color(0.2f, 0.3f, 0.1f)), (0, 0f));
            Material ground = NewMaterial("RpgEmpire/Decor", new Color(0.9f, 0.8f, 0.7f, 0.5f));
            ground.SetFloat("_Cutoff", 254.5f / 255f);
            ground.SetFloat("_Blended", 1f);
            ground.SetFloat("_ZWrite", 0f);
            ground.renderQueue = LowerBlendedQueue;
            AddTiles(ground, (0, 0.25f)).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            GameObject shadow = AddMesh(
                Resources.GetBuiltinResource<Mesh>("Quad.fbx"),
                Track(new Material(Shader.Find("RpgEmpire/GroundShadow"))));
            shadow.transform.SetPositionAndRotation(
                WorldProjection.ToWorld(new MapPosition(Focus.X + 0.5f, Focus.Row + 0.5f), 0f),
                Quaternion.Euler(90f, 0f, 0f));
            shadow.transform.localScale = new Vector3(30f / Tile, 16f / Tile, 1f);
            yield return null;

            Color32[] image = RenderImage();
            Color lit = image[PixelAt(2, 2)];
            Color32 expected = (lit.linear * (1f - ShadowOpacity)).gamma;
            Color32 shaded = image[PixelAt(Tile / 2, Tile / 2)];
            for (int channel = 0; channel < 3; channel++)
            {
                Assert.That(
                    (int)shaded[channel], Is.EqualTo(expected[channel]).Within(2), $"canal {channel}, au soleil {lit}");
            }
        }
    }
}
