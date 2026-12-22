using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Lighting;
using RpgEmpire.Runtime.Lighting;
using RpgEmpire.Tests.PlayMode.Performance;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RpgEmpire.Tests.PlayMode.Rendering
{
    /// <summary>
    /// Dans la vraie scène, une partie de nuit chargée là où il faisait jour montre ses lampes dès la première image,
    /// et non après un fondu dans le noir.
    /// </summary>
    public sealed class LampTimeJumpTests
    {
        private const int Images = 3;

        /// <summary>Vue touchée par le plus de lampes, 35, d'après unity/tools/lights/light_cost.py.</summary>
        private static readonly MapPosition BusiestView = new MapPosition(19.5f, 17.5f);

        // Bien moins que la durée du fondu, même sur une machine lente.
        [SetUp]
        public void SetUp() => Time.captureDeltaTime = 1f / 60f;

        [TearDown]
        public void TearDown() => Time.captureDeltaTime = 0f;

        [UnityTearDown]
        public IEnumerator CloseGame() => EmptyScene.Open();

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator NightLoadedOverTheDay_ShowsItsLamps_FromTheFirstImage()
        {
            var game = new BootstrapScenario();
            yield return game.Load();
            var pool = Object.FindAnyObjectByType<PointLightPool>();
            for (int i = 0; i < Images; i++)
            {
                game.LookAt(BusiestView);
                yield return null;
            }

            Assert.That(NightLampsInView(pool), Is.Empty, "à 9 h, aucune lampe de nuit ne doit être allumée");

            Object.FindAnyObjectByType<SunController>().Bind(new GameClock(startHour: 0f));
            game.LookAt(BusiestView);
            yield return null;
            List<float> fades = NightLampsInView(pool);
            Assert.That(fades, Is.Not.Empty, "vue mal choisie : elle ne prouve rien");
            Assert.That(fades, Is.All.EqualTo(1f));
        }

        /// <summary>Fondu de chaque lampe de nuit dont le halo touche l'image.</summary>
        private static List<float> NightLampsInView(PointLightPool pool)
        {
            const float Width = 20f;
            const float Height = 11.25f;
            var fades = new List<float>();
            for (int i = 0; i < PointLightPool.MaxLights; i++)
            {
                if (pool.TryGetLamp(i, out PointLightDefinition? definition, out LightSlot slot, out _)
                    && definition.Kind.Activation == LightActivation.Night
                    && definition.GapToView(BusiestView.X, BusiestView.Row, Width, Height) < 0f)
                {
                    fades.Add(slot.Fade);
                }
            }

            return fades;
        }
    }
}
