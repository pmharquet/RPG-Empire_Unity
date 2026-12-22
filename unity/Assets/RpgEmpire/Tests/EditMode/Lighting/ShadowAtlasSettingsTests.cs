using NUnit.Framework;
using RpgEmpire.Runtime.Lighting;
using UnityEditor;
using UnityEngine.Rendering.Universal;

namespace RpgEmpire.Tests.EditMode.Lighting
{
    public sealed class ShadowAtlasSettingsTests
    {
        private const int FacesPerLamp = 6;

        [Test]
        public void Atlas_HoldsEveryLampShadow_AtTheRequestedResolution()
        {
            var settings =
                AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/UniversalRenderPipeline.asset");

            // Une lampe créée par le code demande toujours le palier haut : URP ne laisse pas le changer.
            int perSide = settings.additionalLightsShadowmapResolution / settings.additionalLightsShadowResolutionTierHigh;

            Assert.That(perSide * perSide, Is.GreaterThanOrEqualTo(FacesPerLamp * PointLightPool.MaxShadows));
        }
    }
}
