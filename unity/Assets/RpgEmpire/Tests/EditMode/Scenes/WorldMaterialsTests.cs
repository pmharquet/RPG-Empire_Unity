using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace RpgEmpire.Tests.EditMode.Scenes
{
    /// <summary>Matériaux de Content/World, écrits à la main : Unity les relit-il comme prévu ?</summary>
    public sealed class WorldMaterialsTests
    {
        private const string Unlit = "Universal Render Pipeline/Unlit";
        private const float Tolerance = 1e-5f;

        [Test]
        public void OmbreAuSol_ShaderEtTaille()
        {
            Material shadow = Load("ground-shadow");
            Assert.That(shadow.shader.name, Is.EqualTo("RpgEmpire/GroundShadow"));
            Assert.That((Vector2)shadow.GetVector("_PixelSize"), Is.EqualTo(new Vector2(30f, 16f)));
            Assert.That(shadow.GetColor("_BaseColor").a, Is.EqualTo(0.45f).Within(Tolerance));
        }

        [Test]
        public void FondDeLaBarreDeVie_NonEclaireEtDecoupe()
        {
            Material frame = Load("monster-health-frame");
            Assert.That(frame.shader.name, Is.EqualTo(Unlit));
            Assert.That(frame.IsKeywordEnabled("_ALPHATEST_ON"), Is.True);
            Assert.That(frame.mainTexture.name, Is.EqualTo("health-bar"));
        }

        [Test]
        public void JaugeDeLaBarreDeVie_SansLaMargeDeLImage()
        {
            Material gauge = Load("monster-health-gauge");
            Assert.That(gauge.shader.name, Is.EqualTo(Unlit));
            Assert.That(gauge.mainTexture.name, Is.EqualTo("health-bar-fill"));

            // Image de 23×6 px dont un pixel de marge transparente ; le jeu en affiche les 21×4 du milieu.
            Vector2 first = gauge.mainTextureOffset;
            Vector2 last = first + gauge.mainTextureScale;
            Assert.That(first.x * 23f, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(first.y * 6f, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(last.x * 23f, Is.EqualTo(22f).Within(Tolerance));
            Assert.That(last.y * 6f, Is.EqualTo(5f).Within(Tolerance));
        }

        private static Material Load(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/RpgEmpire/Content/World/{name}.mat");
            Assert.That(material != null, Is.True, name);
            return material;
        }
    }
}
