using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Rendering
{
    /// <summary>Texels semi-transparents du décor, comparés au mélange sRGB du jeu d'origine.</summary>
    [Timeout(120000)]
    public sealed class TransparencyRenderingTests : ShaderRenderingTest
    {
        private const float OpaqueThreshold = 254.5f / 255f;

        [UnityTest]
        public IEnumerator FittedColor_MatchesSrgbBlending_InAnyLight([Values(1f, 0.1f)] float light)
        {
            var color = new Color(0.8f, 0.3f, 0.15f);
            var ground = new Color(0.35f, 0.55f, 0.25f);
            AddTiles(NewMaterial("RpgEmpire/Decor", ground), (0, 0f));

            // Découpe et mélange, comme sur la carte : un texel dessiné deux fois serait trop vif, un texel oublié
            // montrerait le sol.
            Material cutout = NewMaterial(
                "RpgEmpire/Decor", 1, (x, y) => new Color(color.r, color.g, color.b, AlphaAt(x)));
            cutout.SetFloat("_Cutoff", OpaqueThreshold);
            AddTiles(cutout, (0, 8f));
            AddBlendedTile(NewMaterial("RpgEmpire/Decor", 1, (x, y) => Fit(color, ground, AlphaAt(x))));
            Sun.intensity = 0f;
            RenderSettings.ambientLight = new Color(light, light, light).gamma;
            yield return null;

            Color32[] image = RenderImage();
            for (int x = 0; x < Tile; x++)
            {
                Color blended = Color.Lerp(ground, color, AlphaAt(x));
                Color32 expected = (blended.linear * light).gamma;
                for (int channel = 0; channel < 3; channel++)
                {
                    Assert.That(
                        (int)image[PixelAt(x, Tile / 2)][channel],
                        Is.EqualTo(expected[channel]).Within(2),
                        $"alpha {AlphaAt(x)}, canal {channel}");
                }
            }
        }

        private void AddBlendedTile(Material material)
        {
            material.SetFloat("_Cutoff", OpaqueThreshold);
            material.SetFloat("_Blended", 1f);
            material.SetFloat("_ZWrite", 0f);
            material.renderQueue = (int)RenderQueue.Transparent;
            AddTiles(material, (0, 8f)).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>
        /// Texel ajusté à un seul fond : l'image vaut couleur + fond × (1 − alpha), en linéaire. Vide si le texel est
        /// opaque, donc laissé à la découpe.
        /// </summary>
        private static Color32 Fit(Color color, Color ground, float alpha)
        {
            if (alpha >= 1f)
            {
                return Color.clear;
            }

            float coverage = Mathf.Min(254f, Mathf.Round((1f - Mathf.GammaToLinearSpace(1f - alpha)) * 255f)) / 255f;
            Color fitted = Color.Lerp(ground, color, alpha).linear - (ground.linear * (1f - coverage));
            fitted = fitted.gamma;
            fitted.a = coverage;
            return fitted;
        }

        /// <summary>De gauche à droite, jusqu'à l'opaque.</summary>
        private static float AlphaAt(int x) => (x + 1f) / Tile;
    }
}
