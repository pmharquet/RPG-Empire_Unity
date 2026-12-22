using System.Collections;
using NUnit.Framework;
using RpgEmpire.Domain.Common;
using RpgEmpire.Domain.Lighting;
using UnityEngine;
using UnityEngine.TestTools;

namespace RpgEmpire.Tests.PlayMode.Performance
{
    /// <summary>Coût des lampes la nuit, voir « Charge des lampes » dans docs/rendu.md.</summary>
    public sealed class NightLightsTests
    {
        private const string Reason = "Mesure à lancer par -testCategory Performance.";

        /// <summary>Vue où un pixel parcourt le plus de lampes en moyenne, d'après unity/tools/lights/light_cost.py.</summary>
        private static readonly MapPosition BusiestView = new MapPosition(10.5f, 7.5f);

        private PerformanceMeasure _measure = null!;

        [SetUp]
        public void SetUp() => _measure = new PerformanceMeasure();

        [TearDown]
        public void TearDown() => _measure.Dispose();

        [UnityTest]
        [Explicit(Reason)]
        [Category("Performance")]
        [Timeout(900000)]
        public IEnumerator BusiestNightView_StaysWithinBudget()
        {
            var scenario = new NightScenario();
            yield return _measure.Run(scenario, _ => scenario.LookAt(BusiestView), "nuit-vue-chargee");
        }

        /// <summary>
        /// En temps réel, à la vitesse de course : des lampes entrent, sortent et se passent les ombres. Les images
        /// mesurées par défaut n'en couvrent que le début ; pour l'aller complet, augmenter <c>measuredFrames</c>.
        /// </summary>
        [UnityTest]
        [Explicit(Reason)]
        [Category("Performance")]
        [Timeout(900000)]
        public IEnumerator RunAlongLamps_StaysWithinBudget()
        {
            var scenario = new NightScenario();
            LampRoute? route = null;
            double start = 0d;
            yield return _measure.Run(
                scenario,
                part =>
                {
                    route ??= new LampRoute(scenario.Lights);
                    if (part <= 0d)
                    {
                        start = Time.unscaledTimeAsDouble;
                    }

                    var (x, row) = route.At(Time.unscaledTimeAsDouble - start);
                    scenario.LookAt(new MapPosition(x, row));
                },
                "nuit-trajet-lampadaires");
        }
    }
}
