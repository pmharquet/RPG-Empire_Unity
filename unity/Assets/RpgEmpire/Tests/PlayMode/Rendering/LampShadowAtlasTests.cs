using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    /// Dans la vraie scène, la nuit, URP donne à chaque ombre de lampe la résolution demandée. Quand la place manque
    /// dans son atlas, il les réduit toutes et l'écrit au journal.
    /// </summary>
    public sealed class LampShadowAtlasTests
    {
        private const int Images = 5;

        /// <summary>Vue touchée par le plus de lampes à ombre, 13, d'après unity/tools/lights/light_cost.py.</summary>
        private static readonly MapPosition BusiestView = new MapPosition(19.5f, 24.5f);

        private readonly List<string> _messages = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _messages.Clear();
            Application.logMessageReceived += OnLog;
        }

        [TearDown]
        public void TearDown() => Application.logMessageReceived -= OnLog;

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator BusiestView_FitsInTheAtlas_ButOneMoreShadowWouldNot()
        {
            var scenario = new NightScenario();
            yield return scenario.Load();
            var pool = Object.FindAnyObjectByType<PointLightPool>();
            yield return Look(scenario);

            Assert.That(CountShadows(pool), Is.EqualTo(PointLightPool.MaxShadows), "vue mal choisie : elle ne prouve rien");
            Assert.That(_messages, Is.Empty);
            Assert.That(
                pool.GetComponentsInChildren<Light>(includeInactive: true).Select(lamp => lamp.shadowNearPlane),
                Is.All.EqualTo(PointLightPool.ShadowNearPlane),
                "plan proche des ombres");

            // Témoin : une ombre de plus au même endroit, et URP doit le dire. La réserve arrêtée ne l'efface pas.
            Light? extra = FindVisibleLampWithoutShadow(pool);
            Assert.That(extra != null, Is.True, "aucune autre lampe dans l'image");
            pool.enabled = false;
            extra!.shadows = LightShadows.Hard;
            extra.shadowStrength = 1f;
            yield return Look(scenario);
            Assert.That(_messages, Is.Not.Empty, "URP se tait avec une ombre de trop : ce test ne voit pas ses messages");
        }

        private static IEnumerator Look(NightScenario scenario)
        {
            for (int i = 0; i < Images; i++)
            {
                scenario.LookAt(BusiestView);
                yield return null;
            }
        }

        private static int CountShadows(PointLightPool pool)
        {
            int count = 0;
            for (int i = 0; i < PointLightPool.MaxLights; i++)
            {
                if (pool.TryGetLamp(i, out _, out LightSlot slot, out _) && slot.Shadow > 0f)
                {
                    count++;
                }
            }

            return count;
        }

        private static Light? FindVisibleLampWithoutShadow(PointLightPool pool)
        {
            const float Width = 20f;
            const float Height = 11.25f;
            for (int i = 0; i < PointLightPool.MaxLights; i++)
            {
                if (pool.TryGetLamp(i, out PointLightDefinition? definition, out LightSlot slot, out Light? lamp)
                    && slot.Shadow <= 0f
                    && definition.GapToView(BusiestView.X, BusiestView.Row, Width, Height) < 0f)
                {
                    return lamp;
                }
            }

            return null;
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (message.Contains("shadow atlas"))
            {
                _messages.Add(message);
            }
        }
    }
}
