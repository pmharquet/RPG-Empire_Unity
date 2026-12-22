using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Rendering
{
    /// <summary>En pleine lumière, l'image doit redonner la texture, à l'arrondi près.</summary>
    [Timeout(120000)]
    public sealed class ColorRenderingTests : ShaderRenderingTest
    {
        private static readonly int NightFactor = Shader.PropertyToID("_RpgNightFactor");

        private static readonly Color32[] Texels = NewTexels();

        [TearDown]
        public void ResetNight() => Shader.SetGlobalFloat(NightFactor, 0f);

        [UnityTest]
        public IEnumerator Floor_ShowsTheTexture()
        {
            AddTiles(NewMaterial("RpgEmpire/Decor", 1, TexelAt), (0, 0f));
            yield return null;

            AssertTile((_, value) => value);
        }

        [UnityTest]
        public IEnumerator Lamp_NeverMakesTheFloorBrighterThanTheTexture()
        {
            AddTiles(NewMaterial("RpgEmpire/Decor", 1, TexelAt), (0, 0f));
            Light lamp = Track(new GameObject("Lamp")).AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.intensity = 10f;
            lamp.range = 5f;
            lamp.transform.position =
                WorldProjection.ToWorld(new MapPosition(Focus.X + 0.5f, Focus.Row + 0.5f), 0f) + Vector3.up;
            yield return null;

            AssertTile((_, value) => value);
        }

        [UnityTest]
        public IEnumerator EmissiveTexels_ShowTheTextureInTheDark([Values(0f, 1f)] float night)
        {
            // Un tiers toujours allumé, un tiers allumé la nuit, un tiers sans émission.
            Material material = NewMaterial("RpgEmpire/Decor", 1, TexelAt);
            Material mask = NewMaterial("RpgEmpire/Decor", 1, (x, y) =>
                new Color32((byte)(x < Tile / 3 ? 255 : 0), (byte)(x / (Tile / 3) == 1 ? 255 : 0), 0, 255));
            material.SetTexture("_EmissionMap", mask.mainTexture);
            AddTiles(material, (0, 0f));
            TurnOffTheSky(night);
            yield return null;

            AssertTile((x, value) => x < Tile / 3 || (x < 2 * Tile / 3 && night > 0f) ? value : 0);
        }

        [UnityTest]
        public IEnumerator MissingEmissionMap_LeavesTheFloorDark()
        {
            AddTiles(NewMaterial("RpgEmpire/Decor", 1, TexelAt), (0, 0f));
            TurnOffTheSky(night: 1f);
            yield return null;

            AssertTile((_, _) => 0);
        }

        [UnityTest]
        public IEnumerator Character_ShowsTheTexture_ThreeTimesBrighterWhenHit([Values] bool hit)
        {
            Material material = NewMaterial("RpgEmpire/Character", 1, TexelAt);
            material.SetFloat("_HitFlash", hit ? 1f : 0f);
            GameObject sprite = AddMesh(Resources.GetBuiltinResource<Mesh>("Quad.fbx"), material);
            sprite.transform.position =
                WorldProjection.ToWorld(new MapPosition(Focus.X + 0.5f, Focus.Row + 0.5f), 0f);
            yield return null;

            AssertTile((_, value) => hit ? Math.Min(3 * value, 255) : value);
        }

        private void TurnOffTheSky(float night)
        {
            Sun.intensity = 0f;
            RenderSettings.ambientLight = Color.black;
            Shader.SetGlobalFloat(NightFactor, night);
        }

        /// <param name="expected">Valeur attendue selon la colonne et la valeur de la texture.</param>
        private void AssertTile(Func<int, int, int> expected)
        {
            Color32[] image = RenderImage();
            for (int y = 0; y < Tile; y++)
            {
                for (int x = 0; x < Tile; x++)
                {
                    for (int channel = 0; channel < 3; channel++)
                    {
                        int value = TexelAt(x, y)[channel];
                        Assert.That(
                            (int)image[PixelAt(x, y)][channel],
                            Is.EqualTo(expected(x, value)).Within(1),
                            $"texel ({x}, {y}), canal {channel}, texture {value}");
                    }
                }
            }
        }

        private static Color32 TexelAt(int x, int y) => Texels[(y * Tile) + x];

        private static Color32[] NewTexels()
        {
            var random = new System.Random(1);
            return Enumerable.Range(0, Tile * Tile)
                .Select(_ => new Color32(
                    (byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256), 255))
                .ToArray();
        }
    }
}
