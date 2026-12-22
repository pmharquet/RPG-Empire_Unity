using System.Collections;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Rendering
{
    /// <summary>Soleil et ciel éteints : tout ce que le décor montre vient de la lampe.</summary>
    [Timeout(120000)]
    public sealed class LampRenderingTests : ShaderRenderingTest
    {
        private const float LampHeight = 1f;

        [UnityTest]
        public IEnumerator Lamp_LightsTheDarkFloor_OnlyWithinItsRange()
        {
            AddTiles(NewMaterial("RpgEmpire/Decor", Color.white), (0, 0f));
            Sun.intensity = 0f;
            RenderSettings.ambientLight = Color.black;
            Light lamp = Track(new GameObject("Lamp")).AddComponent<Light>();
            lamp.enabled = false;
            lamp.type = LightType.Point;
            lamp.intensity = 0.5f;
            lamp.range = 5f;
            lamp.transform.position =
                WorldProjection.ToWorld(new MapPosition(Focus.X + 0.5f, Focus.Row + 0.5f)) + (LampHeight * Vector3.up);
            yield return null;
            Assert.That(CenterOfTheTile(), Is.Zero, "sans lampe, le sol doit être noir");

            lamp.enabled = true;
            yield return null;
            Assert.That(CenterOfTheTile(), Is.GreaterThan(128), "la lampe n'éclaire pas le sol");

            lamp.range = 0.9f * LampHeight;
            yield return null;
            Assert.That(CenterOfTheTile(), Is.Zero, "hors de portée, le sol doit redevenir noir");
        }

        private int CenterOfTheTile() => RenderImage()[PixelAt(Tile / 2, Tile / 2)].g;
    }
}
