using System.Collections;
using NUnit.Framework;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Rendering
{
    /// <summary>Avec le plan proche de la réserve, l'objet qui porte la lumière ne la cache pas ; les autres, si.</summary>
    [Timeout(120000)]
    public sealed class LampShadowNearPlaneTests : ShaderRenderingTest
    {
        private const float LampHeight = 2.2f;

        /// <summary>Distance entre le poteau d'un lampadaire et sa lumière : « forward » dans lights.json.</summary>
        private const float PostDistance = 0.6f;

        [UnityTest]
        public IEnumerator Object_CastsTheShadowOfALamp_OnlyBeyondTheNearPlane()
        {
            TurnOffTheSky();
            Material white = NewMaterial("RpgEmpire/Decor", Color.white);
            AddTiles(white, (0, 0f));
            Vector3 corner = WorldProjection.ToWorld(Focus, 0f);
            Light lamp = Track(new GameObject("Lamp")).AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 8f;
            lamp.intensity = 2f;
            lamp.shadows = LightShadows.Hard;
            lamp.shadowStrength = 1f;
            lamp.shadowNearPlane = PointLightPool.ShadowNearPlane;
            lamp.transform.position = corner + new Vector3(0.5f, LampHeight, 0.5f);
            yield return null;
            int alone = CenterOfTheTile();
            Assert.That(alone, Is.InRange(100, 230), "sans obstacle : ni noir, ni borné");

            Transform obstacle = AddTiles(white, (0, 0f)).transform;
            obstacle.position = corner + ((LampHeight - PostDistance) * Vector3.up);
            yield return null;
            Assert.That(CenterOfTheTile(), Is.EqualTo(alone).Within(1), "obstacle aussi près que le poteau");

            obstacle.position = corner + ((LampHeight - 1.5f) * Vector3.up);
            yield return null;
            Assert.That(CenterOfTheTile(), Is.LessThan(5), "obstacle à une case et demie");
        }

        private int CenterOfTheTile() => RenderImage()[PixelAt(Tile / 2, Tile / 2)].g;
    }
}
