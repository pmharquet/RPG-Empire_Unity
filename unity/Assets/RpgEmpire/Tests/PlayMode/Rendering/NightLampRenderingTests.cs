using System.Collections;
using System.Linq;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Relief;
using RpgEmpire.Runtime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Rendering
{
    /// <summary>Lampes seules, ciel éteint : ce que la nuit change, et que le jour ne change pas.</summary>
    [Timeout(120000)]
    public sealed class NightLampRenderingTests : ShaderRenderingTest
    {
        private const float Day = 0f;

        private const float Night = 1f;

        /// <summary>Calques mur-3 et deco-1 de la carte.</summary>
        private const int WallLayer = 5;

        private const int PropLayer = 6;

        /// <summary>Lumière maximale des lampes, en linéaire (RPG_LAMP_LIMIT).</summary>
        private const float Limit = 0.83f;

        private static readonly int NightFactor = Shader.PropertyToID("_RpgNightFactor");

        /// <summary>Point éclairé : le milieu d'un quad d'une tuile, debout sur le point visé.</summary>
        private static Vector3 Middle => WorldProjection.ToWorld(Focus, 0f) + (0.5f * Vector3.up);

        [TearDown]
        public void ResetNight() => Shader.SetGlobalFloat(NightFactor, Day);

        [UnityTest]
        public IEnumerator Prop_GetsPartOfALampBehindOrAbove_AtNightOnly(
            [Values(LightShadows.None, LightShadows.Hard)] LightShadows shadows)
        {
            const float Distance = 1.2f;
            TurnOffTheSky();
            AddUpright(PropLayer);
            Light lamp = AddLamp(Distance * Vector3.back, 1f, shadows);
            Shader.SetGlobalFloat(NightFactor, Night);
            yield return null;
            float facing = LightAtTheMiddle().g;
            Assert.That(facing, Is.InRange(0.4f, Limit - 0.05f), "lampe en face : ni noir, ni borné");

            var above = new Vector3(0f, 1f, 0.25f);
            foreach ((Vector3 towards, float share) in new[]
            {
                (Vector3.forward, 0.4f), (above.normalized, 0.6f * above.normalized.y),
            })
            {
                lamp.transform.position = Middle + (Distance * towards);
                Shader.SetGlobalFloat(NightFactor, Night);
                yield return null;
                Assert.That(
                    LightAtTheMiddle().g / facing, Is.EqualTo(share).Within(0.03f), $"la nuit, lampe {towards}");

                Shader.SetGlobalFloat(NightFactor, Day);
                yield return null;
                Assert.That(LightAtTheMiddle().g, Is.Zero, $"le jour, lampe {towards}");
            }
        }

        [UnityTest]
        public IEnumerator LampBehind_CrossesTheShadowPlateOfTheProp_ButNotAWall()
        {
            TurnOffTheSky();
            AddUpright(PropLayer);
            AddLamp(2.5f * Vector3.forward, 4f, LightShadows.Hard);
            Shader.SetGlobalFloat(NightFactor, Night);
            yield return null;
            float alone = LightAtTheMiddle().g;
            Assert.That(alone, Is.InRange(0.2f, Limit - 0.05f), "sans obstacle");

            Transform obstacle = AddUpright(WallLayer, 0.5f);
            yield return null;
            Assert.That(
                LightAtTheMiddle().g, Is.EqualTo(alone).Within(0.02f), "plaque d'ombre, une demi-case derrière");

            obstacle.position += Vector3.forward;
            yield return null;
            Assert.That(LightAtTheMiddle().g, Is.LessThan(0.01f), "mur, une case et demie derrière");
        }

        /// <summary>Lampe sans ombre : rien d'autre ne l'empêcherait de traverser la maison.</summary>
        [UnityTest]
        public IEnumerator Facade_GetsNothingFromALampBehindIt([Values(0.6f, 3f)] float behind)
        {
            TurnOffTheSky();
            Transform facade = AddUpright(WallLayer);
            AddLamp(behind * Vector3.forward, 3f, LightShadows.None);
            Shader.SetGlobalFloat(NightFactor, Night);
            yield return null;
            Assert.That(LightAtTheMiddle().g, Is.Zero, "façade");

            facade.gameObject.SetActive(false);
            AddUpright(PropLayer);
            yield return null;
            Assert.That(LightAtTheMiddle().g, Is.GreaterThan(0.05f), "objet dressé au même endroit");
        }

        [UnityTest]
        public IEnumerator StrongLamp_KeepsItsHueUnderTheLimit_AtNightOnly([Values] bool character)
        {
            TurnOffTheSky();
            if (character)
            {
                AddCharacter(Focus);
            }
            else
            {
                AddUpright(WallLayer);
            }

            // Couleur linéaire (1 ; 0,5 ; 0,25), environ quatre fois trop forte.
            Light lamp = AddLamp(1.2f * Vector3.back, 6f, LightShadows.None);
            lamp.color = new Color(1f, 0.5f, 0.25f).gamma;
            Shader.SetGlobalFloat(NightFactor, Night);
            yield return null;
            Color night = LightAtTheMiddle();
            Assert.That(night.r, Is.EqualTo(Limit).Within(0.02f), "la nuit, canal le plus fort");
            Assert.That(night.g / night.r, Is.EqualTo(0.5f).Within(0.03f), "la nuit, vert sur rouge");
            Assert.That(night.b / night.r, Is.EqualTo(0.25f).Within(0.03f), "la nuit, bleu sur rouge");

            Shader.SetGlobalFloat(NightFactor, Day);
            yield return null;
            Color day = LightAtTheMiddle();
            Assert.That(new[] { day.r, day.g, day.b }, Is.All.EqualTo(1f), "le jour, chaque canal borné à 1");
        }

        /// <summary>Lampe derrière le personnage et sous la borne : la nuit ne change ni lui, ni le sol.</summary>
        [UnityTest]
        public IEnumerator Night_LeavesTheFloorAndCharactersAlone()
        {
            TurnOffTheSky();
            Material floor = NewMaterial("RpgEmpire/Decor", Color.white);
            foreach (int row in new[] { -1, 0, 1 })
            {
                AddTiles(floor, (0, 0f)).transform.position =
                    WorldProjection.ToWorld(new MapPosition(Focus.X - 0.5f, Focus.Row + row), 0f);
            }

            AddCharacter(Focus);
            AddLamp(new Vector3(0f, 0.5f, 0.7f), 0.6f, LightShadows.None);
            yield return null;
            Color32[] day = RenderImage();
            Assert.That((int)day[PixelAt(0, Tile / 2)].g, Is.InRange(60, 235), "personnage : ni noir, ni borné");

            Shader.SetGlobalFloat(NightFactor, Night);
            yield return null;
            Color32[] night = RenderImage();
            int changed = Enumerable.Range(0, day.Length)
                .Count(i => day[i].r != night[i].r || day[i].g != night[i].g || day[i].b != night[i].b);
            Assert.That(changed, Is.Zero, "pixels changés par la nuit");
        }

        private Color LightAtTheMiddle() => ((Color)RenderImage()[PixelAt(0, Tile / 2)]).linear;

        /// <summary>Tuile blanche dressée face à la caméra, à cette distance derrière le point visé.</summary>
        private Transform AddUpright(int layer, float behind = 0f)
        {
            Material material = NewMaterial("RpgEmpire/Decor", Color.white);
            Transform tile = AddTiles(material, (0, DepthOrder.Lift(layer))).transform;
            tile.position = WorldProjection.ToWorld(Focus, 0f) + new Vector3(-0.5f, 0f, behind);
            tile.rotation = Quaternion.Euler(-90f, 0f, 0f);
            return tile;
        }

        private Light AddLamp(Vector3 fromMiddle, float intensity, LightShadows shadows)
        {
            Light lamp = Track(new GameObject("Lamp")).AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 8f;
            lamp.intensity = intensity;
            lamp.shadows = shadows;
            lamp.shadowStrength = 1f;
            lamp.transform.position = Middle + fromMiddle;
            return lamp;
        }
    }
}
